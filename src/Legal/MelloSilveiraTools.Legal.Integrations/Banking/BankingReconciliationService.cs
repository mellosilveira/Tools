using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Finance.Filters;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Banking;

/// <summary>
/// Thread-safe, Native AOT-compatible banking and financial reconciliation engine orchestrating
/// OFX imports, read-only Stone statement sync, Pagar.me V5 charges/subscriptions, idempotent
/// webhook inbox ingestion/draining, and cent-exact N:M reconciliation over pure Npgsql transactions.
/// </summary>
/// <param name="logger">Structured logger.</param>
/// <param name="repository">Repository providing RLS-scoped entities and ACID transactions.</param>
/// <param name="secretProtector">AES-256-GCM protector for bank connection credentials.</param>
/// <param name="bankProviders">Registered read-only banking providers.</param>
/// <param name="paymentProviders">Registered payment charge/subscription providers.</param>
/// <param name="timeProvider">Mandatory clock abstraction.</param>
public sealed class BankingReconciliationService(
    ILogger<BankingReconciliationService> logger,
    IRepository repository,
    ILegalSecretProtector secretProtector,
    IEnumerable<IBankProvider> bankProviders,
    IEnumerable<IPaymentProvider> paymentProviders,
    TimeProvider timeProvider) : IBankingReconciliationService
{
    private const int DefaultDateWindowDays = 3;
    private const decimal CloseAmountToleranceRatio = 0.05m;

    private readonly Dictionary<string, IBankProvider> _bankProviderMap = bankProviders
        .ToDictionary(static p => p.ProviderName, StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, IPaymentProvider> _paymentProviderMap = paymentProviders
        .ToDictionary(static p => p.ProviderName, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Scores a candidate pair of bank statement line and open financial ledger entry (DB-free pure helper).
    /// Returns <c>100</c> for exact <c>external_charge_id</c>, <c>90</c> for exact amount + ±3d window + CPF/CNPJ match,
    /// <c>75</c> for exact amount + ±3d window, <c>50</c> for close/partial amount, or <c>0</c> otherwise.
    /// </summary>
    /// <param name="input">Candidate comparison values.</param>
    /// <returns>Score value and short human-readable rationale.</returns>
    public static ReconciliationScoreResult ScoreCandidate(ReconciliationScoreInput input)
    {
        if (!string.IsNullOrWhiteSpace(input.BankExternalChargeId)
            && !string.IsNullOrWhiteSpace(input.FinancialExternalChargeId)
            && string.Equals(input.BankExternalChargeId.Trim(), input.FinancialExternalChargeId.Trim(), StringComparison.Ordinal))
        {
            return new ReconciliationScoreResult(100, "exact_external_charge_id");
        }

        decimal bankAmount = Math.Round(Math.Abs(input.BankAmount), 2, MidpointRounding.AwayFromZero);
        decimal financialAmount = Math.Round(Math.Abs(input.FinancialAmount), 2, MidpointRounding.AwayFromZero);
        bool exactAmount = bankAmount == financialAmount;

        DateOnly bankDate = DateOnly.FromDateTime(input.BankOccurredAt.UtcDateTime);
        bool withinWindow = input.FinancialDueDate.HasValue
            && Math.Abs(bankDate.DayNumber - input.FinancialDueDate.Value.DayNumber) <= DefaultDateWindowDays;

        string bankDoc = ExtractDigits(input.BankCounterpartyDocument);
        string clientDoc = ExtractDigits(input.ClientDocument);
        bool documentMatch = bankDoc.Length is 11 or 14
            && clientDoc.Length is 11 or 14
            && string.Equals(bankDoc, clientDoc, StringComparison.Ordinal);

        if (exactAmount && withinWindow && documentMatch)
            return new ReconciliationScoreResult(90, "exact_amount_window_document");

        if (exactAmount && withinWindow)
            return new ReconciliationScoreResult(75, "exact_amount_window");

        if (financialAmount > 0m && bankAmount > 0m)
        {
            decimal diff = Math.Abs(financialAmount - bankAmount);
            bool isClose = diff <= Math.Round(financialAmount * CloseAmountToleranceRatio, 2, MidpointRounding.AwayFromZero);
            bool isPartial = bankAmount < financialAmount && withinWindow;
            if (isClose || isPartial || exactAmount)
                return new ReconciliationScoreResult(50, "partial_or_close_amount");
        }

        return new ReconciliationScoreResult(0, "no_match");
    }

    /// <summary>
    /// Validates cent-exact N:M reconciliation math (DB-free pure helper).
    /// Rejects allocations whose <c>sum(allocated_amount) + sum(adjustment_amount)</c> does not match
    /// bank and financial totals unless <c>adjustment_reason == 'pagamento_parcial'</c> is supplied.
    /// </summary>
    /// <param name="allocations">Submitted N:M allocation lines.</param>
    /// <param name="bankAmounts">Expected absolute amounts keyed by <c>bank_transaction_id</c>.</param>
    /// <param name="financialAmounts">Expected absolute amounts keyed by <c>financial_transaction_id</c>.</param>
    /// <returns>Validation outcome with rounded totals and partial-payment flag.</returns>
    public static ReconciliationAllocationValidationResult ValidateAllocationTotals(
        IReadOnlyList<ReconciliationAllocationInput> allocations,
        IReadOnlyDictionary<long, decimal> bankAmounts,
        IReadOnlyDictionary<long, decimal> financialAmounts)
    {
        if (allocations.Count == 0)
            return new ReconciliationAllocationValidationResult(false, false, 0m, 0m, 0m, "Informe ao menos uma alocação de conciliação.");

        bool hasPartial = false;
        decimal totalAllocated = 0m;
        decimal totalAdjustment = 0m;

        Dictionary<long, decimal> allocatedPerBank = [];
        Dictionary<long, decimal> effectivePerFinancial = [];

        foreach (ReconciliationAllocationInput allocation in allocations)
        {
            if (allocation.BankTransactionId <= 0 || allocation.FinancialTransactionId <= 0)
                return new ReconciliationAllocationValidationResult(false, false, 0m, 0m, 0m, "Identificadores de transação inválidos.");

            decimal roundedAllocated = Math.Round(allocation.AllocatedAmount, 2, MidpointRounding.AwayFromZero);
            decimal roundedAdjustment = Math.Round(allocation.AdjustmentAmount, 2, MidpointRounding.AwayFromZero);

            if (roundedAllocated <= 0m)
                return new ReconciliationAllocationValidationResult(false, false, 0m, 0m, 0m, "allocated_amount deve ser maior que zero.");

            if (roundedAdjustment != 0m && string.IsNullOrWhiteSpace(allocation.AdjustmentReason))
                return new ReconciliationAllocationValidationResult(false, false, 0m, 0m, 0m, "adjustment_reason é obrigatório quando adjustment_amount for diferente de zero.");

            if (allocation.AdjustmentReason is not null && !AdjustmentReasons.All.Contains(allocation.AdjustmentReason, StringComparer.Ordinal))
                return new ReconciliationAllocationValidationResult(false, false, 0m, 0m, 0m, "adjustment_reason inválido.");

            if (string.Equals(allocation.AdjustmentReason, AdjustmentReasons.PagamentoParcial, StringComparison.Ordinal))
                hasPartial = true;

            totalAllocated += roundedAllocated;
            totalAdjustment += roundedAdjustment;

            decimal existingBank = allocatedPerBank.GetValueOrDefault(allocation.BankTransactionId);
            allocatedPerBank[allocation.BankTransactionId] = Math.Round(existingBank + roundedAllocated, 2, MidpointRounding.AwayFromZero);

            decimal existingFin = effectivePerFinancial.GetValueOrDefault(allocation.FinancialTransactionId);
            effectivePerFinancial[allocation.FinancialTransactionId] = Math.Round(existingFin + roundedAllocated + roundedAdjustment, 2, MidpointRounding.AwayFromZero);
        }

        totalAllocated = Math.Round(totalAllocated, 2, MidpointRounding.AwayFromZero);
        totalAdjustment = Math.Round(totalAdjustment, 2, MidpointRounding.AwayFromZero);
        decimal effectiveTotal = Math.Round(totalAllocated + totalAdjustment, 2, MidpointRounding.AwayFromZero);

        foreach (KeyValuePair<long, decimal> pair in allocatedPerBank)
        {
            if (!bankAmounts.TryGetValue(pair.Key, out decimal expectedBank))
                return new ReconciliationAllocationValidationResult(false, hasPartial, totalAllocated, totalAdjustment, effectiveTotal, $"Lançamento bancário {pair.Key} não encontrado.");

            decimal roundedExpectedBank = Math.Round(Math.Abs(expectedBank), 2, MidpointRounding.AwayFromZero);
            if (!hasPartial && pair.Value != roundedExpectedBank)
            {
                return new ReconciliationAllocationValidationResult(
                    false,
                    false,
                    totalAllocated,
                    totalAdjustment,
                    effectiveTotal,
                    $"Divergência de centavos no lançamento bancário {pair.Key}: alocado {pair.Value:0.00} != banco {roundedExpectedBank:0.00}.");
            }

            if (hasPartial && pair.Value > roundedExpectedBank)
            {
                return new ReconciliationAllocationValidationResult(
                    false,
                    true,
                    totalAllocated,
                    totalAdjustment,
                    effectiveTotal,
                    $"Valor alocado ({pair.Value:0.00}) excede o lançamento bancário ({roundedExpectedBank:0.00}).");
            }
        }

        foreach (KeyValuePair<long, decimal> pair in effectivePerFinancial)
        {
            if (!financialAmounts.TryGetValue(pair.Key, out decimal expectedFin))
                return new ReconciliationAllocationValidationResult(false, hasPartial, totalAllocated, totalAdjustment, effectiveTotal, $"Lançamento financeiro {pair.Key} não encontrado.");

            decimal roundedExpectedFin = Math.Round(Math.Abs(expectedFin), 2, MidpointRounding.AwayFromZero);
            if (!hasPartial && pair.Value != roundedExpectedFin)
            {
                return new ReconciliationAllocationValidationResult(
                    false,
                    false,
                    totalAllocated,
                    totalAdjustment,
                    effectiveTotal,
                    $"Divergência de centavos no lançamento financeiro {pair.Key}: alocado+ajuste {pair.Value:0.00} != título {roundedExpectedFin:0.00}.");
            }

            if (hasPartial && pair.Value > roundedExpectedFin)
            {
                return new ReconciliationAllocationValidationResult(
                    false,
                    true,
                    totalAllocated,
                    totalAdjustment,
                    effectiveTotal,
                    $"Valor alocado+ajuste ({pair.Value:0.00}) excede o lançamento financeiro ({roundedExpectedFin:0.00}).");
            }
        }

        return new ReconciliationAllocationValidationResult(true, hasPartial, totalAllocated, totalAdjustment, effectiveTotal, null);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<BankAccountEntity>>> GetBankAccountsAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        BankAccountFilter filter = new() { CompanyId = companyId, IsDeleted = false };
        List<BankAccountEntity> accounts = await repository
            .GetAsync<BankAccountEntity, BankAccountFilter>(filter, cancellationToken: cancellationToken)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return Result.CreateSuccessOk<IReadOnlyList<BankAccountEntity>>(accounts);
    }

    /// <inheritdoc/>
    public async Task<Result<BankAccountEntity>> CreateBankAccountAsync(
        long companyId,
        long? actorUserId,
        CreateBankAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (string.IsNullOrWhiteSpace(request.InstitutionName))
            return Result.CreateBadRequest("institution_name é obrigatório.");

        if (string.IsNullOrWhiteSpace(request.AccountLabel))
            return Result.CreateBadRequest("account_label é obrigatório.");

        string provider = (request.Provider ?? string.Empty).Trim().ToLowerInvariant();
        if (!BankProviders.All.Contains(provider, StringComparer.Ordinal))
            return Result.CreateBadRequest("Provedor bancário inválido. Use: ofx, stone, open_finance ou manual.");

        DateTimeOffset now = timeProvider.GetUtcNow();
        decimal initialBalance = Math.Round(request.CurrentBalance ?? 0m, 2, MidpointRounding.AwayFromZero);

        BankAccountEntity entity = new()
        {
            CreationTimestamp = now,
            CompanyId = companyId,
            InstitutionName = request.InstitutionName.Trim(),
            Provider = provider,
            ExternalAccountId = string.IsNullOrWhiteSpace(request.ExternalAccountId) ? null : request.ExternalAccountId.Trim(),
            AccountLabel = request.AccountLabel.Trim(),
            CurrentBalance = initialBalance,
            IsActive = true,
            IsDeleted = false
        };

        long newId = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string insertSql = """
                    INSERT INTO bank_accounts (
                        creation_timestamp, company_id, institution_name, provider,
                        external_account_id, account_label, current_balance, is_active, is_deleted
                    )
                    VALUES (
                        @CreationTimestamp, @CompanyId, @InstitutionName, @Provider,
                        @ExternalAccountId, @AccountLabel, @CurrentBalance, TRUE, FALSE
                    )
                    RETURNING id;
                    """;

                await using NpgsqlCommand command = new(insertSql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                command.Parameters.Add(new NpgsqlParameter("InstitutionName", NpgsqlDbType.Text) { Value = entity.InstitutionName });
                command.Parameters.Add(new NpgsqlParameter("Provider", NpgsqlDbType.Text) { Value = entity.Provider });
                command.Parameters.Add(new NpgsqlParameter("ExternalAccountId", NpgsqlDbType.Text) { Value = (object?)entity.ExternalAccountId ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("AccountLabel", NpgsqlDbType.Text) { Value = entity.AccountLabel });
                command.Parameters.Add(new NpgsqlParameter("CurrentBalance", NpgsqlDbType.Numeric) { Value = entity.CurrentBalance });
                object? scalar = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
                long insertedId = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "create_bank_account",
                    "bank_accounts",
                    insertedId.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("create_bank_account", insertedId, null, null, entity.Provider, entity.CurrentBalance, null),
                    now,
                    ct).ConfigureAwait(false);

                return insertedId;
            },
            cancellationToken).ConfigureAwait(false);

        BankAccountEntity created = entity with { Id = newId };
        return Result.CreateSuccessCreated(created);
    }

    /// <inheritdoc/>
    public async Task<Result<bool>> SoftDeleteBankAccountAsync(
        long companyId,
        long? actorUserId,
        long bankAccountId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (bankAccountId <= 0)
            return Result.CreateBadRequest("Identificador da conta bancária inválido.");

        DateTimeOffset now = timeProvider.GetUtcNow();
        bool deleted = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string updateSql = """
                    UPDATE bank_accounts
                    SET is_deleted = TRUE, is_active = FALSE, deleted_at = @DeletedAt
                    WHERE id = @Id AND company_id = @CompanyId AND is_deleted = FALSE;
                    """;

                await using NpgsqlCommand command = new(updateSql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("DeletedAt", NpgsqlDbType.TimestampTz) { Value = now });
                command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = bankAccountId });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                int rows = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                if (rows == 0)
                    return false;

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "delete_bank_account",
                    "bank_accounts",
                    bankAccountId.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("delete_bank_account", bankAccountId, null, null, null, null, null),
                    now,
                    ct).ConfigureAwait(false);

                return true;
            },
            cancellationToken).ConfigureAwait(false);

        if (!deleted)
            return Result.CreateNotFound($"Conta bancária '{bankAccountId}' não encontrada.");

        return Result.CreateSuccessOk(true);
    }

    /// <inheritdoc/>
    public async Task<Result<BankConnectionStatusDto>> UpsertBankConnectionAsync(
        long companyId,
        long? actorUserId,
        long bankAccountId,
        UpsertBankConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (bankAccountId <= 0)
            return Result.CreateBadRequest("Identificador da conta bancária inválido.");

        if (string.IsNullOrWhiteSpace(request.Provider))
            return Result.CreateBadRequest("provider é obrigatório.");

        if (string.IsNullOrWhiteSpace(request.Credentials))
            return Result.CreateBadRequest("credentials é obrigatório.");

        BankAccountEntity? account = await repository.GetAsync<BankAccountEntity>(bankAccountId, cancellationToken).ConfigureAwait(false);
        if (account is null || account.CompanyId != companyId || account.IsDeleted)
            return Result.CreateNotFound($"Conta bancária '{bankAccountId}' não encontrada.");

        string provider = request.Provider.Trim().ToLowerInvariant();
        string encryptedCredentials = secretProtector.Encrypt(request.Credentials.Trim());
        string? encryptedCert = string.IsNullOrWhiteSpace(request.CertificateReference)
            ? null
            : secretProtector.Encrypt(request.CertificateReference.Trim());
        DateTimeOffset now = timeProvider.GetUtcNow();

        long connectionId = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string upsertSql = """
                    INSERT INTO bank_connections (
                        creation_timestamp, company_id, bank_account_id, provider,
                        credentials_encrypted, certificate_reference_encrypted, status, last_error, updated_at
                    )
                    VALUES (
                        @CreationTimestamp, @CompanyId, @BankAccountId, @Provider,
                        @CredentialsEncrypted, @CertificateReferenceEncrypted, 'active', NULL, @UpdatedAt
                    )
                    ON CONFLICT (bank_account_id) DO UPDATE SET
                        provider = EXCLUDED.provider,
                        credentials_encrypted = EXCLUDED.credentials_encrypted,
                        certificate_reference_encrypted = EXCLUDED.certificate_reference_encrypted,
                        status = 'active',
                        last_error = NULL,
                        updated_at = EXCLUDED.updated_at
                    RETURNING id;
                    """;

                await using NpgsqlCommand command = new(upsertSql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                command.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId });
                command.Parameters.Add(new NpgsqlParameter("Provider", NpgsqlDbType.Text) { Value = provider });
                command.Parameters.Add(new NpgsqlParameter("CredentialsEncrypted", NpgsqlDbType.Text) { Value = encryptedCredentials });
                command.Parameters.Add(new NpgsqlParameter("CertificateReferenceEncrypted", NpgsqlDbType.Text) { Value = (object?)encryptedCert ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("UpdatedAt", NpgsqlDbType.TimestampTz) { Value = now });
                object? scalar = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
                long id = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "upsert_bank_connection",
                    "bank_connections",
                    id.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("upsert_bank_connection", bankAccountId, null, null, provider, null, null),
                    now,
                    ct).ConfigureAwait(false);

                return id;
            },
            cancellationToken).ConfigureAwait(false);

        BankConnectionStatusDto dto = new(
            connectionId,
            bankAccountId,
            provider,
            true,
            encryptedCert is not null,
            BankConnectionStatuses.Active,
            null,
            now);

        return Result.CreateSuccessOk(dto);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<BankTransactionEntity>>> GetBankTransactionsAsync(
        long companyId,
        long? bankAccountId,
        string? reconciliationStatus,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        BankTransactionFilter filter = new()
        {
            CompanyId = companyId,
            BankAccountId = bankAccountId,
            ReconciliationStatus = string.IsNullOrWhiteSpace(reconciliationStatus) ? null : reconciliationStatus.Trim().ToLowerInvariant()
        };

        List<BankTransactionEntity> items = await repository
            .GetAsync<BankTransactionEntity, BankTransactionFilter>(filter, cancellationToken: cancellationToken)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<BankTransactionEntity> ordered = items.OrderByDescending(static t => t.OccurredAt).ToList();
        return Result.CreateSuccessOk<IReadOnlyList<BankTransactionEntity>>(ordered);
    }

    /// <inheritdoc/>
    public async Task<Result<OfxImportSummary>> ImportOfxAsync(
        long companyId,
        long bankAccountId,
        Stream stream,
        long? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (bankAccountId <= 0)
            return Result.CreateBadRequest("Identificador da conta bancária inválido.");

        BankAccountEntity? account = await repository.GetAsync<BankAccountEntity>(bankAccountId, cancellationToken).ConfigureAwait(false);
        if (account is null || account.CompanyId != companyId || account.IsDeleted)
            return Result.CreateNotFound($"Conta bancária '{bankAccountId}' não encontrada.");

        OfxParsedStatement parsed = await OfxStatementParser.ParseAsync(stream, cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();

        (int imported, int skipped) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                (int ins, int skp) = await InsertBankTransactionsIdempotentAsync(
                    connection,
                    transaction,
                    companyId,
                    bankAccountId,
                    parsed.Transactions,
                    now,
                    ct).ConfigureAwait(false);

                if (parsed.LedgerBalance.HasValue)
                {
                    await UpdateBankAccountSyncStateAsync(
                        connection,
                        transaction,
                        companyId,
                        bankAccountId,
                        parsed.LedgerBalance.Value,
                        account.SyncCursor,
                        now,
                        ct).ConfigureAwait(false);
                }

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "import_ofx",
                    "bank_accounts",
                    bankAccountId.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("import_ofx", bankAccountId, null, null, parsed.Format, parsed.LedgerBalance, $"imported={ins};skipped={skp}"),
                    now,
                    ct).ConfigureAwait(false);

                return (ins, skp);
            },
            cancellationToken).ConfigureAwait(false);

        OfxImportSummary summary = new(
            bankAccountId,
            parsed.Format,
            parsed.Transactions.Count,
            imported,
            skipped,
            parsed.LedgerBalance);

        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<Result<BankSyncSummary>> SyncBankAccountAsync(
        long companyId,
        long bankAccountId,
        long? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        BankAccountEntity? account = await repository.GetAsync<BankAccountEntity>(bankAccountId, cancellationToken).ConfigureAwait(false);
        if (account is null || account.CompanyId != companyId || account.IsDeleted)
            return Result.CreateNotFound($"Conta bancária '{bankAccountId}' não encontrada.");

        if (!_bankProviderMap.TryGetValue(account.Provider, out IBankProvider? provider))
            return Result.CreateBadRequest($"Provedor '{account.Provider}' não possui sincronização automática read-only registrada.");

        BankConnectionFilter connFilter = new() { CompanyId = companyId, BankAccountId = bankAccountId };
        BankConnectionEntity? connectionEntity = await repository
            .GetFirstOrDefaultAsync<BankConnectionEntity, BankConnectionFilter>(connFilter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        string? decryptedCredentials = null;
        string? decryptedCert = null;
        if (connectionEntity is not null)
        {
            decryptedCredentials = secretProtector.Decrypt(connectionEntity.CredentialsEncrypted);
            if (!string.IsNullOrWhiteSpace(connectionEntity.CertificateReferenceEncrypted))
                decryptedCert = secretProtector.Decrypt(connectionEntity.CertificateReferenceEncrypted);
        }

        BankProviderRequestContext context = new(
            companyId,
            bankAccountId,
            account.ExternalAccountId,
            decryptedCredentials,
            decryptedCert);

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset startDate = account.LastSyncedAt ?? now.AddDays(-30);

        Result<BankBalanceSnapshot> balanceResult = await provider.GetBalanceAsync(context, cancellationToken).ConfigureAwait(false);
        if (!balanceResult.Success)
        {
            await UpdateConnectionErrorAsync(companyId, bankAccountId, balanceResult.JoinedMessages, now, cancellationToken).ConfigureAwait(false);
            return Result.CreateError(balanceResult.StatusCode, balanceResult.JoinedMessages);
        }

        BankStatementRequest statementRequest = new(context, startDate, now, account.SyncCursor);
        Result<BankStatementPage> statementResult = await provider.GetStatementAsync(statementRequest, cancellationToken).ConfigureAwait(false);
        if (!statementResult.Success || statementResult.Data is null)
        {
            await UpdateConnectionErrorAsync(companyId, bankAccountId, statementResult.JoinedMessages, now, cancellationToken).ConfigureAwait(false);
            return Result.CreateError(statementResult.StatusCode, statementResult.JoinedMessages);
        }

        BankStatementPage page = statementResult.Data;
        decimal resolvedBalance = page.Balance?.Balance ?? balanceResult.Data.Balance;
        string? nextCursor = page.NextCursor ?? account.SyncCursor;

        (int imported, int skipped) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                (int ins, int skp) = await InsertBankTransactionsIdempotentAsync(
                    connection,
                    transaction,
                    companyId,
                    bankAccountId,
                    page.Entries,
                    now,
                    ct).ConfigureAwait(false);

                await UpdateBankAccountSyncStateAsync(
                    connection,
                    transaction,
                    companyId,
                    bankAccountId,
                    resolvedBalance,
                    nextCursor,
                    now,
                    ct).ConfigureAwait(false);

                if (connectionEntity is not null)
                {
                    const string clearErrorSql = """
                        UPDATE bank_connections
                        SET status = 'active', last_error = NULL, updated_at = @UpdatedAt
                        WHERE id = @Id AND company_id = @CompanyId;
                        """;

                    await using NpgsqlCommand clearCmd = new(clearErrorSql, connection, transaction);
                    clearCmd.Parameters.Add(new NpgsqlParameter("UpdatedAt", NpgsqlDbType.TimestampTz) { Value = now });
                    clearCmd.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = connectionEntity.Id });
                    clearCmd.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                    await clearCmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "sync_bank_account",
                    "bank_accounts",
                    bankAccountId.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("sync_bank_account", bankAccountId, null, null, provider.ProviderName, resolvedBalance, $"imported={ins};skipped={skp}"),
                    now,
                    ct).ConfigureAwait(false);

                return (ins, skp);
            },
            cancellationToken).ConfigureAwait(false);

        BankSyncSummary summary = new(
            bankAccountId,
            provider.ProviderName,
            resolvedBalance,
            page.Entries.Count,
            imported,
            skipped,
            now);

        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<int> SyncAllActiveBankAccountsAsync(CancellationToken cancellationToken = default)
    {
        BankAccountFilter filter = new() { IsActive = true, IsDeleted = false };
        List<BankAccountEntity> accounts = await repository
            .GetAsync<BankAccountEntity, BankAccountFilter>(filter, cancellationToken: cancellationToken)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int syncedCount = 0;
        foreach (BankAccountEntity account in accounts)
        {
            if (!_bankProviderMap.ContainsKey(account.Provider))
                continue;

            Result<BankSyncSummary> result = await SyncBankAccountAsync(account.CompanyId, account.Id, null, cancellationToken).ConfigureAwait(false);
            if (result.Success)
                syncedCount++;
            else
                logger.LogWarning("Fallback bank sync failed for account {BankAccountId}: {Message}", account.Id, result.JoinedMessages);
        }

        return syncedCount;
    }

    /// <inheritdoc/>
    public async Task<Result<PaymentChargeResult>> CreatePaymentChargeAsync(
        long companyId,
        long financialTransactionId,
        string? paymentMethod,
        string? providerName,
        long? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        string resolvedProviderKey = string.IsNullOrWhiteSpace(providerName)
            ? PagarMePaymentProvider.CanonicalProviderName
            : providerName.Trim().ToLowerInvariant();

        if (!_paymentProviderMap.TryGetValue(resolvedProviderKey, out IPaymentProvider? provider))
            return Result.CreateBadRequest($"Provedor de pagamento '{resolvedProviderKey}' não está registrado.");

        FinancialTransactionEntity? ft = await repository
            .GetAsync<FinancialTransactionEntity>(financialTransactionId, cancellationToken)
            .ConfigureAwait(false);

        if (ft is null || ft.CompanyId != companyId || ft.IsDeleted)
            return Result.CreateNotFound($"Lançamento financeiro '{financialTransactionId}' não encontrado.");

        if (string.Equals(ft.Status, "pago", StringComparison.Ordinal) || string.Equals(ft.Status, "cancelado", StringComparison.Ordinal))
            return Result.CreateBadRequest($"Não é possível emitir cobrança para lançamento com status '{ft.Status}'.");

        string? customerName = null;
        string? customerDocument = null;
        string? customerEmail = null;
        if (ft.ClientId.HasValue)
        {
            (customerName, customerDocument, customerEmail) = await LoadClientInfoAsync(companyId, ft.ClientId.Value, cancellationToken).ConfigureAwait(false);
        }

        string resolvedMethod = string.IsNullOrWhiteSpace(paymentMethod)
            ? (ft.PaymentMethod ?? "pix")
            : paymentMethod.Trim().ToLowerInvariant();

        CreatePaymentChargeProviderRequest providerRequest = new(
            companyId,
            ft.Id,
            ft.Amount,
            resolvedMethod,
            ft.Description,
            ft.DueDate,
            customerName,
            customerDocument,
            customerEmail);

        Result<PaymentChargeResult> chargeResult = await provider.CreateChargeAsync(providerRequest, cancellationToken).ConfigureAwait(false);
        if (!chargeResult.Success || chargeResult.Data is null)
            return chargeResult;

        PaymentChargeResult charge = chargeResult.Data;
        DateTimeOffset now = timeProvider.GetUtcNow();

        await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string updateSql = """
                    UPDATE financial_transactions
                    SET external_charge_id = @ExternalChargeId,
                        payment_provider = @PaymentProvider,
                        payment_link_url = @PaymentLinkUrl,
                        pix_qr_code = @PixQrCode,
                        pix_copy_paste = @PixCopyPaste,
                        boleto_barcode = @BoletoBarcode,
                        boleto_url = @BoletoUrl
                    WHERE id = @Id AND company_id = @CompanyId;
                    """;

                await using NpgsqlCommand command = new(updateSql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("ExternalChargeId", NpgsqlDbType.Text) { Value = charge.ExternalChargeId });
                command.Parameters.Add(new NpgsqlParameter("PaymentProvider", NpgsqlDbType.Text) { Value = charge.Provider });
                command.Parameters.Add(new NpgsqlParameter("PaymentLinkUrl", NpgsqlDbType.Text) { Value = (object?)charge.PaymentLinkUrl ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("PixQrCode", NpgsqlDbType.Text) { Value = (object?)charge.PixQrCode ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("PixCopyPaste", NpgsqlDbType.Text) { Value = (object?)charge.PixCopyPaste ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("BoletoBarcode", NpgsqlDbType.Text) { Value = (object?)charge.BoletoBarcode ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("BoletoUrl", NpgsqlDbType.Text) { Value = (object?)charge.BoletoUrl ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = ft.Id });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "create_payment_charge",
                    "financial_transactions",
                    ft.Id.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("create_payment_charge", null, null, ft.Id, charge.ExternalChargeId, ft.Amount, charge.Provider),
                    now,
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(charge);
    }

    /// <inheritdoc/>
    public async Task<Result<PaymentSubscriptionResult>> CreateAgreementSubscriptionAsync(
        long companyId,
        long feeAgreementId,
        string? paymentMethod,
        string? providerName,
        int? billingCycles,
        long? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        string resolvedProviderKey = string.IsNullOrWhiteSpace(providerName)
            ? PagarMePaymentProvider.CanonicalProviderName
            : providerName.Trim().ToLowerInvariant();

        if (!_paymentProviderMap.TryGetValue(resolvedProviderKey, out IPaymentProvider? provider))
            return Result.CreateBadRequest($"Provedor de pagamento '{resolvedProviderKey}' não está registrado.");

        FeeAgreementEntity? agreement = await repository.GetAsync<FeeAgreementEntity>(feeAgreementId, cancellationToken).ConfigureAwait(false);
        if (agreement is null || agreement.CompanyId != companyId || agreement.IsDeleted)
            return Result.CreateNotFound($"Contrato de honorários '{feeAgreementId}' não encontrado.");

        if (!string.Equals(agreement.BillingModel, "partido_mensal", StringComparison.Ordinal))
            return Result.CreateBadRequest("Assinatura recorrente é suportada apenas para contratos 'partido_mensal'.");

        (string? customerName, string? customerDocument, string? customerEmail) = await LoadClientInfoAsync(companyId, agreement.ClientId, cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly firstDueDate = agreement.FirstDueDate ?? DateOnly.FromDateTime(now.UtcDateTime);
        decimal monthlyAmount = agreement.InstallmentsCount > 0
            ? Math.Round(agreement.TotalValue / agreement.InstallmentsCount, 2, MidpointRounding.AwayFromZero)
            : Math.Round(agreement.TotalValue, 2, MidpointRounding.AwayFromZero);

        CreatePaymentSubscriptionProviderRequest providerRequest = new(
            companyId,
            agreement.Id,
            monthlyAmount,
            string.IsNullOrWhiteSpace(paymentMethod) ? "pix" : paymentMethod.Trim().ToLowerInvariant(),
            agreement.Title,
            firstDueDate,
            billingCycles ?? agreement.InstallmentsCount,
            customerName,
            customerDocument,
            customerEmail);

        Result<PaymentSubscriptionResult> subResult = await provider.CreateSubscriptionAsync(providerRequest, cancellationToken).ConfigureAwait(false);
        if (!subResult.Success || subResult.Data is null)
            return subResult;

        PaymentSubscriptionResult subscription = subResult.Data;
        await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "create_payment_subscription",
                    "fee_agreements",
                    agreement.Id.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("create_payment_subscription", null, null, null, subscription.ExternalSubscriptionId, subscription.Amount, subscription.Provider),
                    now,
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(subscription);
    }

    /// <inheritdoc/>
    public bool ShouldReturn200OkOnWebhook(string providerName)
    {
        if (!_paymentProviderMap.TryGetValue(providerName.Trim(), out IPaymentProvider? provider))
            return false;

        return provider.Return200OkOnWebhook;
    }

    /// <inheritdoc/>
    public async Task<Result<EnqueueWebhookResult>> EnqueueWebhookAsync(
        string providerName,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default)
    {
        string normalizedProvider = (providerName ?? string.Empty).Trim().ToLowerInvariant();
        if (!_paymentProviderMap.TryGetValue(normalizedProvider, out IPaymentProvider? provider))
            return Result.CreateNotFound($"Provedor de webhook '{normalizedProvider}' não registrado.");

        bool signatureValid = provider.VerifyWebhookSignature(rawPayload, signatureHeader);
        if (!signatureValid)
            return Result.CreateUnauthorized("Assinatura HMAC do webhook inválida.");

        Result<ParsedWebhookEvent> parsedResult = provider.ParseWebhookEvent(rawPayload);
        if (!parsedResult.Success || parsedResult.Data is null)
            return Result.CreateError(parsedResult.StatusCode, parsedResult.JoinedMessages);

        ParsedWebhookEvent parsed = parsedResult.Data;
        DateTimeOffset receivedAt = timeProvider.GetUtcNow();

        (long eventId, bool inserted) = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    SELECT event_id, inserted
                    FROM public.enqueue_webhook_event(
                        @Provider,
                        @ExternalEventId,
                        @EventType,
                        @SignatureHeader,
                        @PayloadJson,
                        @ReceivedAt
                    );
                    """;

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Provider", NpgsqlDbType.Text) { Value = normalizedProvider });
                command.Parameters.Add(new NpgsqlParameter("ExternalEventId", NpgsqlDbType.Text) { Value = parsed.ExternalEventId });
                command.Parameters.Add(new NpgsqlParameter("EventType", NpgsqlDbType.Text) { Value = parsed.EventType });
                command.Parameters.Add(new NpgsqlParameter("SignatureHeader", NpgsqlDbType.Text) { Value = (object?)signatureHeader ?? DBNull.Value });
                command.Parameters.Add(new NpgsqlParameter("PayloadJson", NpgsqlDbType.Text) { Value = rawPayload });
                command.Parameters.Add(new NpgsqlParameter("ReceivedAt", NpgsqlDbType.TimestampTz) { Value = receivedAt });

                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                bool hasRow = await reader.ReadAsync(ct).ConfigureAwait(false);
                if (!hasRow)
                    throw new InvalidOperationException("enqueue_webhook_event returned no rows.");

                long id = reader.GetInt64(0);
                bool wasInserted = reader.GetBoolean(1);
                return (id, wasInserted);
            },
            cancellationToken).ConfigureAwait(false);

        EnqueueWebhookResult result = new(eventId, inserted, normalizedProvider, parsed.ExternalEventId);
        return Result.CreateSuccessOk(result);
    }

    /// <inheritdoc/>
    public async Task<Result<WebhookInboxSummary>> ProcessPendingWebhooksAsync(
        int maxBatchSize = 50,
        CancellationToken cancellationToken = default)
    {
        int clampedBatch = Math.Clamp(maxBatchSize, 1, 200);
        int processedCount = 0;
        int autoReconciledCount = 0;
        int failedCount = 0;

        List<WebhookEventEntity> pendingEvents = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string claimSql = """
                    SELECT id, company_id, provider, external_event_id, event_type,
                           signature_header, payload_json, attempts, received_at
                    FROM public.claim_pending_webhook_events(@Limit);
                    """;

                List<WebhookEventEntity> rows = [];
                await using NpgsqlCommand command = new(claimSql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Limit", NpgsqlDbType.Integer) { Value = clampedBatch });
                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    rows.Add(new WebhookEventEntity
                    {
                        Id = reader.GetInt64(0),
                        CompanyId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                        Provider = reader.GetString(2),
                        ExternalEventId = reader.GetString(3),
                        EventType = reader.GetString(4),
                        SignatureHeader = reader.IsDBNull(5) ? null : reader.GetString(5),
                        PayloadJson = reader.GetString(6),
                        Status = "pending",
                        Attempts = reader.GetInt32(7),
                        LastError = null,
                        ReceivedAt = reader.GetFieldValue<DateTimeOffset>(8),
                        ProcessedAt = null
                    });
                }

                return rows;
            },
            cancellationToken).ConfigureAwait(false);

        foreach (WebhookEventEntity webhook in pendingEvents)
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            long? resolvedCompanyId = webhook.CompanyId;
            try
            {
                if (!_paymentProviderMap.TryGetValue(webhook.Provider, out IPaymentProvider? provider))
                    throw new InvalidOperationException($"Provedor de webhook '{webhook.Provider}' não registrado.");

                Result<ParsedWebhookEvent> parsedResult = provider.ParseWebhookEvent(webhook.PayloadJson);
                if (!parsedResult.Success || parsedResult.Data is null)
                    throw new InvalidOperationException(parsedResult.JoinedMessages);

                ParsedWebhookEvent parsed = parsedResult.Data;
                bool autoReconciled = await repository.ExecuteInTransactionAsync(
                    async (connection, transaction, ct) =>
                    {
                        bool didAutoReconcile = false;

                        if (parsed.IsSettlementEvent && !string.IsNullOrWhiteSpace(parsed.ExternalChargeId))
                        {
                            long? chargeCompanyId = await ResolveCompanyIdByExternalChargeAsync(
                                connection,
                                transaction,
                                parsed.ExternalChargeId,
                                ct).ConfigureAwait(false);

                            if (chargeCompanyId.HasValue)
                            {
                                resolvedCompanyId = chargeCompanyId.Value;
                                await SetTransactionCompanyScopeAsync(connection, transaction, resolvedCompanyId.Value, ct).ConfigureAwait(false);

                                (long ftId, long ftCompanyId, decimal ftAmount, string ftStatus)? match =
                                    await FindFinancialTransactionByChargeIdAsync(
                                        connection,
                                        transaction,
                                        resolvedCompanyId.Value,
                                        parsed.ExternalChargeId,
                                        ct).ConfigureAwait(false);

                                if (match.HasValue)
                                {
                                    long? bankAccountId = await FindDefaultBankAccountIdAsync(connection, transaction, match.Value.ftCompanyId, ct).ConfigureAwait(false);
                                    if (bankAccountId.HasValue)
                                    {
                                        decimal txAmount = parsed.Amount ?? match.Value.ftAmount;
                                        long bankTxId = await UpsertWebhookBankTransactionAsync(
                                            connection,
                                            transaction,
                                            match.Value.ftCompanyId,
                                            bankAccountId.Value,
                                            webhook.ExternalEventId,
                                            parsed,
                                            txAmount,
                                            webhook.PayloadJson,
                                            now,
                                            ct).ConfigureAwait(false);

                                        if (!string.Equals(match.Value.ftStatus, "pago", StringComparison.Ordinal)
                                            && !string.Equals(match.Value.ftStatus, "cancelado", StringComparison.Ordinal))
                                        {
                                            decimal roundedTxAmount = Math.Round(txAmount, 2, MidpointRounding.AwayFromZero);
                                            decimal roundedFtAmount = Math.Round(match.Value.ftAmount, 2, MidpointRounding.AwayFromZero);
                                            if (roundedTxAmount == roundedFtAmount)
                                            {
                                                await InsertReconciliationRowAsync(
                                                    connection,
                                                    transaction,
                                                    match.Value.ftCompanyId,
                                                    bankTxId,
                                                    match.Value.ftId,
                                                    roundedTxAmount,
                                                    0m,
                                                    null,
                                                    ReconciliationMatchTypes.Auto,
                                                    null,
                                                    now,
                                                    ct).ConfigureAwait(false);

                                                await UpdateBankTransactionStatusAsync(connection, transaction, match.Value.ftCompanyId, bankTxId, ReconciliationStatuses.Reconciled, ct).ConfigureAwait(false);
                                                await SettleFinancialTransactionRowAsync(connection, transaction, match.Value.ftCompanyId, match.Value.ftId, parsed.OccurredAt, parsed.PaymentRail, ct).ConfigureAwait(false);

                                                await InsertAuditLogAsync(
                                                    connection,
                                                    transaction,
                                                    match.Value.ftCompanyId,
                                                    null,
                                                    "auto_reconcile_webhook",
                                                    "financial_reconciliations",
                                                    match.Value.ftId.ToString(CultureInfo.InvariantCulture),
                                                    new BankingAuditDetails("auto_reconcile_webhook", bankAccountId.Value, bankTxId, match.Value.ftId, parsed.ExternalChargeId, roundedTxAmount, webhook.ExternalEventId),
                                                    now,
                                                    ct).ConfigureAwait(false);

                                                didAutoReconcile = true;
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        await CompleteWebhookEventAsync(
                            connection,
                            transaction,
                            webhook.Id,
                            resolvedCompanyId,
                            "processed",
                            null,
                            now,
                            ct).ConfigureAwait(false);

                        return didAutoReconcile;
                    },
                    cancellationToken).ConfigureAwait(false);

                processedCount++;
                if (autoReconciled)
                    autoReconciledCount++;
            }
            catch (Exception ex)
            {
                failedCount++;
                logger.LogError(ex, "Failed processing webhook event {WebhookId} ({Provider}/{ExternalEventId}).", webhook.Id, webhook.Provider, webhook.ExternalEventId);
                await MarkWebhookFailedAsync(webhook.Id, resolvedCompanyId, ex.Message, cancellationToken).ConfigureAwait(false);
            }
        }

        WebhookInboxSummary summary = new(processedCount, autoReconciledCount, failedCount);
        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<ReconciliationCandidateGroup>>> GetReconciliationCandidatesAsync(
        long companyId,
        long? bankAccountId = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        IReadOnlyList<ReconciliationCandidateGroup> groups = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                string bankSql = bankAccountId.HasValue
                    ? """
                        SELECT id, bank_account_id, occurred_at, amount, direction, payment_rail,
                               counterparty_name, counterparty_document, description, external_charge_id
                        FROM bank_transactions
                        WHERE company_id = @CompanyId
                          AND reconciliation_status IN ('pending', 'partial')
                          AND bank_account_id = @BankAccountId
                        ORDER BY occurred_at DESC
                        LIMIT 200;
                        """
                    : """
                        SELECT id, bank_account_id, occurred_at, amount, direction, payment_rail,
                               counterparty_name, counterparty_document, description, external_charge_id
                        FROM bank_transactions
                        WHERE company_id = @CompanyId
                          AND reconciliation_status IN ('pending', 'partial')
                        ORDER BY occurred_at DESC
                        LIMIT 200;
                        """;

                List<(long Id, long BankAccountId, DateTimeOffset OccurredAt, decimal Amount, string Direction, string? Rail, string? CounterpartyName, string? CounterpartyDoc, string? Description, string? ChargeId)> bankRows = [];
                await using (NpgsqlCommand bankCmd = new(bankSql, connection, transaction))
                {
                    bankCmd.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                    if (bankAccountId.HasValue)
                        bankCmd.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId.Value });

                    await using NpgsqlDataReader reader = await bankCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        bankRows.Add((
                            reader.GetInt64(0),
                            reader.GetInt64(1),
                            reader.GetFieldValue<DateTimeOffset>(2),
                            reader.GetDecimal(3),
                            reader.GetString(4),
                            reader.IsDBNull(5) ? null : reader.GetString(5),
                            reader.IsDBNull(6) ? null : reader.GetString(6),
                            reader.IsDBNull(7) ? null : reader.GetString(7),
                            reader.IsDBNull(8) ? null : reader.GetString(8),
                            reader.IsDBNull(9) ? null : reader.GetString(9)));
                    }
                }

                const string openFtSql = """
                    SELECT ft.id, ft.description, ft.amount, ft.due_date, ft.external_charge_id,
                           c.name, c.document_number
                    FROM financial_transactions ft
                    LEFT JOIN clients c ON c.id = ft.client_id AND c.company_id = ft.company_id
                    WHERE ft.company_id = @CompanyId
                      AND ft.is_deleted = FALSE
                      AND ft.status IN ('pendente', 'atrasado')
                    ORDER BY ft.due_date ASC NULLS LAST
                    LIMIT 500;
                    """;

                List<(long Id, string Description, decimal Amount, DateOnly? DueDate, string? ChargeId, string? ClientName, string? ClientDoc)> openRows = [];
                await using (NpgsqlCommand ftCmd = new(openFtSql, connection, transaction))
                {
                    ftCmd.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                    await using NpgsqlDataReader reader = await ftCmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        openRows.Add((
                            reader.GetInt64(0),
                            reader.GetString(1),
                            reader.GetDecimal(2),
                            reader.IsDBNull(3) ? null : reader.GetFieldValue<DateOnly>(3),
                            reader.IsDBNull(4) ? null : reader.GetString(4),
                            reader.IsDBNull(5) ? null : reader.GetString(5),
                            reader.IsDBNull(6) ? null : reader.GetString(6)));
                    }
                }

                List<ReconciliationCandidateGroup> resultGroups = [];
                foreach ((long bId, long bAccId, DateTimeOffset bOcc, decimal bAmt, string bDir, string? bRail, string? bName, string? bDoc, string? bDesc, string? bCharge) in bankRows)
                {
                    List<ReconciliationCandidateItem> scored = [];
                    foreach ((long fId, string fDesc, decimal fAmt, DateOnly? fDue, string? fCharge, string? cName, string? cDoc) in openRows)
                    {
                        ReconciliationScoreResult score = ScoreCandidate(new ReconciliationScoreInput(
                            bAmt,
                            bOcc,
                            bCharge,
                            bDoc,
                            fAmt,
                            fDue,
                            fCharge,
                            cDoc));

                        if (score.Score <= 0)
                            continue;

                        scored.Add(new ReconciliationCandidateItem(
                            fId,
                            fDesc,
                            fAmt,
                            fDue,
                            cName,
                            cDoc,
                            fCharge,
                            score.Score,
                            score.Reason));
                    }

                    List<ReconciliationCandidateItem> topCandidates = scored
                        .OrderByDescending(static s => s.Score)
                        .ThenBy(static s => s.DueDate ?? DateOnly.MaxValue)
                        .Take(10)
                        .ToList();

                    resultGroups.Add(new ReconciliationCandidateGroup(
                        bId,
                        bAccId,
                        bOcc,
                        bAmt,
                        bDir,
                        bRail,
                        bName,
                        bDoc,
                        bDesc,
                        bCharge,
                        topCandidates));
                }

                return (IReadOnlyList<ReconciliationCandidateGroup>)resultGroups;
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(groups);
    }

    /// <inheritdoc/>
    public async Task<Result<ManualReconcileResponse>> ReconcileManualAsync(
        long companyId,
        long? actorUserId,
        ManualReconcileRequest request,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (request.Allocations.Count == 0)
            return Result.CreateBadRequest("Informe ao menos uma alocação de conciliação.");

        List<long> bankIds = request.Allocations.Select(static a => a.BankTransactionId).Distinct().ToList();
        List<long> financialIds = request.Allocations.Select(static a => a.FinancialTransactionId).Distinct().ToList();
        DateTimeOffset now = timeProvider.GetUtcNow();

        Result<ManualReconcileResponse> txResult = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                Dictionary<long, decimal> bankAmounts = await LoadBankAmountsAsync(connection, transaction, companyId, bankIds, ct).ConfigureAwait(false);
                Dictionary<long, decimal> financialAmounts = await LoadFinancialAmountsAsync(connection, transaction, companyId, financialIds, ct).ConfigureAwait(false);

                ReconciliationAllocationValidationResult validation = ValidateAllocationTotals(
                    request.Allocations,
                    bankAmounts,
                    financialAmounts);

                if (!validation.IsValid)
                    return Result.CreateBadRequest(validation.ErrorMessage ?? "Alocação de conciliação inválida.");

                List<long> createdIds = [];
                string targetBankStatus = validation.IsPartial ? ReconciliationStatuses.Partial : ReconciliationStatuses.Reconciled;

                foreach (ReconciliationAllocationInput allocation in request.Allocations)
                {
                    long recId = await InsertReconciliationRowAsync(
                        connection,
                        transaction,
                        companyId,
                        allocation.BankTransactionId,
                        allocation.FinancialTransactionId,
                        Math.Round(allocation.AllocatedAmount, 2, MidpointRounding.AwayFromZero),
                        Math.Round(allocation.AdjustmentAmount, 2, MidpointRounding.AwayFromZero),
                        allocation.AdjustmentReason,
                        ReconciliationMatchTypes.Manual,
                        actorUserId,
                        now,
                        ct).ConfigureAwait(false);

                    createdIds.Add(recId);
                }

                foreach (long bId in bankIds)
                {
                    await UpdateBankTransactionStatusAsync(connection, transaction, companyId, bId, targetBankStatus, ct).ConfigureAwait(false);
                }

                if (!validation.IsPartial)
                {
                    foreach (long fId in financialIds)
                    {
                        await SettleFinancialTransactionRowAsync(connection, transaction, companyId, fId, now, null, ct).ConfigureAwait(false);
                    }
                }

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "manual_reconcile",
                    "financial_reconciliations",
                    string.Join(',', createdIds),
                    new BankingAuditDetails(
                        "manual_reconcile",
                        null,
                        bankIds[0],
                        financialIds[0],
                        validation.IsPartial ? AdjustmentReasons.PagamentoParcial : "full",
                        validation.EffectiveTotal,
                        $"count={createdIds.Count}"),
                    now,
                    ct).ConfigureAwait(false);

                ManualReconcileResponse response = new(createdIds, bankIds, financialIds, validation.IsPartial);
                return Result.CreateSuccessOk(response);
            },
            cancellationToken).ConfigureAwait(false);

        return txResult;
    }

    /// <inheritdoc/>
    public async Task<Result<bool>> IgnoreBankTransactionAsync(
        long companyId,
        long? actorUserId,
        long bankTransactionId,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (bankTransactionId <= 0)
            return Result.CreateBadRequest("Identificador do lançamento bancário inválido.");

        DateTimeOffset now = timeProvider.GetUtcNow();
        bool updated = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    UPDATE bank_transactions
                    SET reconciliation_status = 'ignored'
                    WHERE id = @Id AND company_id = @CompanyId AND reconciliation_status IN ('pending', 'partial');
                    """;

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = bankTransactionId });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                int rows = await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                if (rows == 0)
                    return false;

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    companyId,
                    actorUserId,
                    "ignore_bank_transaction",
                    "bank_transactions",
                    bankTransactionId.ToString(CultureInfo.InvariantCulture),
                    new BankingAuditDetails("ignore_bank_transaction", null, bankTransactionId, null, null, null, null),
                    now,
                    ct).ConfigureAwait(false);

                return true;
            },
            cancellationToken).ConfigureAwait(false);

        if (!updated)
            return Result.CreateNotFound($"Lançamento bancário pendente '{bankTransactionId}' não encontrado.");

        return Result.CreateSuccessOk(true);
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<WebhookEventEntity>>> GetWebhookEventsAsync(
        long companyId,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        WebhookEventFilter filter = new()
        {
            CompanyId = companyId,
            Status = string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToLowerInvariant()
        };

        List<WebhookEventEntity> events = await repository
            .GetAsync<WebhookEventEntity, WebhookEventFilter>(filter, cancellationToken: cancellationToken)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<WebhookEventEntity> ordered = events.OrderByDescending(static e => e.ReceivedAt).ToList();
        return Result.CreateSuccessOk<IReadOnlyList<WebhookEventEntity>>(ordered);
    }

    private async Task UpdateConnectionErrorAsync(
        long companyId,
        long bankAccountId,
        string errorMessage,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    UPDATE bank_connections
                    SET status = 'error', last_error = @LastError, updated_at = @UpdatedAt
                    WHERE company_id = @CompanyId AND bank_account_id = @BankAccountId;
                    """;

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("LastError", NpgsqlDbType.Text) { Value = errorMessage });
                command.Parameters.Add(new NpgsqlParameter("UpdatedAt", NpgsqlDbType.TimestampTz) { Value = now });
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                command.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId });
                await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task MarkWebhookFailedAsync(
        long webhookId,
        long? companyId,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                await CompleteWebhookEventAsync(
                    connection,
                    transaction,
                    webhookId,
                    companyId,
                    "failed",
                    errorMessage,
                    null,
                    ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<long?> ResolveCompanyIdByExternalChargeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string externalChargeId,
        CancellationToken cancellationToken)
    {
        const string sql = "SELECT public.resolve_company_id_by_external_charge(@ExternalChargeId);";
        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("ExternalChargeId", NpgsqlDbType.Text) { Value = externalChargeId });
        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (scalar is null || scalar == DBNull.Value)
            return null;

        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task SetTransactionCompanyScopeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        const string sql = "SELECT set_config('app.current_company_id', @CompanyId, true);";
        await using NpgsqlCommand command = new(sql, connection, transaction);
        string companyIdValue = companyId.ToString(CultureInfo.InvariantCulture);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Text) { Value = companyIdValue });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task CompleteWebhookEventAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long eventId,
        long? companyId,
        string status,
        string? lastError,
        DateTimeOffset? processedAt,
        CancellationToken cancellationToken)
    {
        const string sql = "SELECT public.complete_webhook_event(@EventId, @CompanyId, @Status, @LastError, @ProcessedAt);";
        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("EventId", NpgsqlDbType.Bigint) { Value = eventId });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = (object?)companyId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = status });
        command.Parameters.Add(new NpgsqlParameter("LastError", NpgsqlDbType.Text) { Value = (object?)lastError ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("ProcessedAt", NpgsqlDbType.TimestampTz) { Value = (object?)processedAt ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<(string? Name, string? Document, string? Email)> LoadClientInfoAsync(
        long companyId,
        long clientId,
        CancellationToken cancellationToken)
    {
        return await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    SELECT name, document_number, email
                    FROM clients
                    WHERE company_id = @CompanyId AND id = @ClientId AND is_deleted = FALSE
                    LIMIT 1;
                    """;

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
                command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = clientId });
                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                bool hasRow = await reader.ReadAsync(ct).ConfigureAwait(false);
                if (!hasRow)
                    return ((string?)null, (string?)null, (string?)null);

                return (
                    reader.IsDBNull(0) ? null : reader.GetString(0),
                    reader.IsDBNull(1) ? null : reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2));
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(int Imported, int Skipped)> InsertBankTransactionsIdempotentAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long bankAccountId,
        IReadOnlyList<BankStatementEntry> entries,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO bank_transactions (
                creation_timestamp, company_id, bank_account_id, external_transaction_id,
                occurred_at, amount, direction, payment_rail, counterparty_name,
                counterparty_document, description, external_charge_id, raw_payload_json, reconciliation_status
            )
            VALUES (
                @CreationTimestamp, @CompanyId, @BankAccountId, @ExternalTransactionId,
                @OccurredAt, @Amount, @Direction, @PaymentRail, @CounterpartyName,
                @CounterpartyDocument, @Description, @ExternalChargeId, @RawPayloadJson, 'pending'
            )
            ON CONFLICT (bank_account_id, external_transaction_id) DO NOTHING;
            """;

        int imported = 0;
        int skipped = 0;

        foreach (BankStatementEntry entry in entries)
        {
            await using NpgsqlCommand command = new(insertSql, connection, transaction);
            command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
            command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
            command.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId });
            command.Parameters.Add(new NpgsqlParameter("ExternalTransactionId", NpgsqlDbType.Text) { Value = entry.ExternalTransactionId });
            command.Parameters.Add(new NpgsqlParameter("OccurredAt", NpgsqlDbType.TimestampTz) { Value = entry.OccurredAt });
            command.Parameters.Add(new NpgsqlParameter("Amount", NpgsqlDbType.Numeric) { Value = Math.Round(Math.Abs(entry.Amount), 2, MidpointRounding.AwayFromZero) });
            command.Parameters.Add(new NpgsqlParameter("Direction", NpgsqlDbType.Text) { Value = entry.Direction });
            command.Parameters.Add(new NpgsqlParameter("PaymentRail", NpgsqlDbType.Text) { Value = (object?)entry.PaymentRail ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("CounterpartyName", NpgsqlDbType.Text) { Value = (object?)entry.CounterpartyName ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("CounterpartyDocument", NpgsqlDbType.Text) { Value = (object?)entry.CounterpartyDocument ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("Description", NpgsqlDbType.Text) { Value = (object?)entry.Description ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("ExternalChargeId", NpgsqlDbType.Text) { Value = (object?)entry.ExternalChargeId ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("RawPayloadJson", NpgsqlDbType.Text) { Value = (object?)entry.RawPayloadJson ?? DBNull.Value });

            int rows = await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
            if (rows > 0)
                imported++;
            else
                skipped++;
        }

        return (imported, skipped);
    }

    private static async Task UpdateBankAccountSyncStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long bankAccountId,
        decimal currentBalance,
        string? syncCursor,
        DateTimeOffset syncedAt,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE bank_accounts
            SET current_balance = @CurrentBalance,
                sync_cursor = @SyncCursor,
                last_synced_at = @LastSyncedAt
            WHERE id = @Id AND company_id = @CompanyId;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CurrentBalance", NpgsqlDbType.Numeric) { Value = Math.Round(currentBalance, 2, MidpointRounding.AwayFromZero) });
        command.Parameters.Add(new NpgsqlParameter("SyncCursor", NpgsqlDbType.Text) { Value = (object?)syncCursor ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("LastSyncedAt", NpgsqlDbType.TimestampTz) { Value = syncedAt });
        command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = bankAccountId });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(long Id, long CompanyId, decimal Amount, string Status)?> FindFinancialTransactionByChargeIdAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        string externalChargeId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, company_id, amount, status
            FROM financial_transactions
            WHERE company_id = @CompanyId AND external_charge_id = @ExternalChargeId AND is_deleted = FALSE
            LIMIT 1;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("ExternalChargeId", NpgsqlDbType.Text) { Value = externalChargeId });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        bool hasRow = await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (!hasRow)
            return null;

        return (reader.GetInt64(0), reader.GetInt64(1), reader.GetDecimal(2), reader.GetString(3));
    }

    private static async Task<long?> FindDefaultBankAccountIdAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id
            FROM bank_accounts
            WHERE company_id = @CompanyId AND is_deleted = FALSE AND is_active = TRUE
            ORDER BY id ASC
            LIMIT 1;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        if (scalar is null || scalar == DBNull.Value)
            return null;

        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task<long> UpsertWebhookBankTransactionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long bankAccountId,
        string externalEventId,
        ParsedWebhookEvent parsed,
        decimal amount,
        string rawPayloadJson,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string externalTxId = $"wh_{externalEventId}";
        const string insertSql = """
            INSERT INTO bank_transactions (
                creation_timestamp, company_id, bank_account_id, external_transaction_id,
                occurred_at, amount, direction, payment_rail, counterparty_name,
                counterparty_document, description, external_charge_id, raw_payload_json, reconciliation_status
            )
            VALUES (
                @CreationTimestamp, @CompanyId, @BankAccountId, @ExternalTransactionId,
                @OccurredAt, @Amount, @Direction, @PaymentRail, @CounterpartyName,
                @CounterpartyDocument, @Description, @ExternalChargeId, @RawPayloadJson, 'pending'
            )
            ON CONFLICT (bank_account_id, external_transaction_id) DO NOTHING
            RETURNING id;
            """;

        await using (NpgsqlCommand command = new(insertSql, connection, transaction))
        {
            command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
            command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
            command.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId });
            command.Parameters.Add(new NpgsqlParameter("ExternalTransactionId", NpgsqlDbType.Text) { Value = externalTxId });
            command.Parameters.Add(new NpgsqlParameter("OccurredAt", NpgsqlDbType.TimestampTz) { Value = parsed.OccurredAt });
            command.Parameters.Add(new NpgsqlParameter("Amount", NpgsqlDbType.Numeric) { Value = Math.Round(Math.Abs(amount), 2, MidpointRounding.AwayFromZero) });
            command.Parameters.Add(new NpgsqlParameter("Direction", NpgsqlDbType.Text) { Value = parsed.Direction });
            command.Parameters.Add(new NpgsqlParameter("PaymentRail", NpgsqlDbType.Text) { Value = (object?)parsed.PaymentRail ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("CounterpartyName", NpgsqlDbType.Text) { Value = (object?)parsed.CounterpartyName ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("CounterpartyDocument", NpgsqlDbType.Text) { Value = (object?)parsed.CounterpartyDocument ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("Description", NpgsqlDbType.Text) { Value = (object?)parsed.Description ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("ExternalChargeId", NpgsqlDbType.Text) { Value = (object?)parsed.ExternalChargeId ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter("RawPayloadJson", NpgsqlDbType.Text) { Value = rawPayloadJson });

            object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
            if (scalar is not null && scalar != DBNull.Value)
                return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
        }

        const string selectSql = """
            SELECT id
            FROM bank_transactions
            WHERE bank_account_id = @BankAccountId AND external_transaction_id = @ExternalTransactionId
            LIMIT 1;
            """;

        await using NpgsqlCommand selectCmd = new(selectSql, connection, transaction);
        selectCmd.Parameters.Add(new NpgsqlParameter("BankAccountId", NpgsqlDbType.Bigint) { Value = bankAccountId });
        selectCmd.Parameters.Add(new NpgsqlParameter("ExternalTransactionId", NpgsqlDbType.Text) { Value = externalTxId });
        object? existing = await selectCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(existing, CultureInfo.InvariantCulture);
    }

    private static async Task<Dictionary<long, decimal>> LoadBankAmountsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, amount
            FROM bank_transactions
            WHERE company_id = @CompanyId AND id = ANY(@Ids);
            """;

        Dictionary<long, decimal> map = [];
        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("Ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint) { Value = ids.ToArray() });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            map[reader.GetInt64(0)] = reader.GetDecimal(1);
        }

        return map;
    }

    private static async Task<Dictionary<long, decimal>> LoadFinancialAmountsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        IReadOnlyCollection<long> ids,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, amount
            FROM financial_transactions
            WHERE company_id = @CompanyId AND is_deleted = FALSE AND id = ANY(@Ids);
            """;

        Dictionary<long, decimal> map = [];
        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("Ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint) { Value = ids.ToArray() });
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            map[reader.GetInt64(0)] = reader.GetDecimal(1);
        }

        return map;
    }

    private static async Task<long> InsertReconciliationRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long bankTransactionId,
        long financialTransactionId,
        decimal allocatedAmount,
        decimal adjustmentAmount,
        string? adjustmentReason,
        string matchType,
        long? reconciledByUserId,
        DateTimeOffset reconciledAt,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO financial_reconciliations (
                creation_timestamp, company_id, bank_transaction_id, financial_transaction_id,
                allocated_amount, adjustment_amount, adjustment_reason, match_type,
                reconciled_by_user_id, reconciled_at
            )
            VALUES (
                @CreationTimestamp, @CompanyId, @BankTransactionId, @FinancialTransactionId,
                @AllocatedAmount, @AdjustmentAmount, @AdjustmentReason, @MatchType,
                @ReconciledByUserId, @ReconciledAt
            )
            RETURNING id;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = reconciledAt });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("BankTransactionId", NpgsqlDbType.Bigint) { Value = bankTransactionId });
        command.Parameters.Add(new NpgsqlParameter("FinancialTransactionId", NpgsqlDbType.Bigint) { Value = financialTransactionId });
        command.Parameters.Add(new NpgsqlParameter("AllocatedAmount", NpgsqlDbType.Numeric) { Value = allocatedAmount });
        command.Parameters.Add(new NpgsqlParameter("AdjustmentAmount", NpgsqlDbType.Numeric) { Value = adjustmentAmount });
        command.Parameters.Add(new NpgsqlParameter("AdjustmentReason", NpgsqlDbType.Text) { Value = (object?)adjustmentReason ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("MatchType", NpgsqlDbType.Text) { Value = matchType });
        command.Parameters.Add(new NpgsqlParameter("ReconciledByUserId", NpgsqlDbType.Bigint) { Value = (object?)reconciledByUserId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("ReconciledAt", NpgsqlDbType.TimestampTz) { Value = reconciledAt });
        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task UpdateBankTransactionStatusAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long bankTransactionId,
        string status,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE bank_transactions
            SET reconciliation_status = @Status
            WHERE id = @Id AND company_id = @CompanyId;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = status });
        command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = bankTransactionId });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task SettleFinancialTransactionRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long financialTransactionId,
        DateTimeOffset paidAt,
        string? paymentRail,
        CancellationToken cancellationToken)
    {
        string? normalizedMethod = paymentRail switch
        {
            PaymentRails.Pix => "pix",
            PaymentRails.Boleto => "boleto",
            PaymentRails.Card => "cartao",
            PaymentRails.Ted or PaymentRails.Doc => "transferencia",
            _ => null
        };

        const string sql = """
            UPDATE financial_transactions
            SET status = 'pago',
                paid_at = COALESCE(paid_at, @PaidAt),
                payment_method = COALESCE(@PaymentMethod, payment_method)
            WHERE id = @Id AND company_id = @CompanyId AND status <> 'cancelado';
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("PaidAt", NpgsqlDbType.TimestampTz) { Value = paidAt });
        command.Parameters.Add(new NpgsqlParameter("PaymentMethod", NpgsqlDbType.Text) { Value = (object?)normalizedMethod ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = financialTransactionId });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task InsertAuditLogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long? actorUserId,
        string action,
        string entityName,
        string entityId,
        BankingAuditDetails details,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string detailsJson = JsonSerializer.Serialize(details, LegalIntegrationsJsonContext.Default.BankingAuditDetails);
        const string sql = """
            INSERT INTO audit_logs (creation_timestamp, company_id, user_id, action, entity_name, entity_id, details_json)
            VALUES (@CreationTimestamp, @CompanyId, @UserId, @Action, @EntityName, @EntityId, @DetailsJson);
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = (object?)actorUserId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Action", NpgsqlDbType.Text) { Value = action });
        command.Parameters.Add(new NpgsqlParameter("EntityName", NpgsqlDbType.Text) { Value = entityName });
        command.Parameters.Add(new NpgsqlParameter("EntityId", NpgsqlDbType.Text) { Value = entityId });
        command.Parameters.Add(new NpgsqlParameter("DetailsJson", NpgsqlDbType.Text) { Value = detailsJson });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ExtractDigits(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        StringBuilder builder = new(input.Length);
        foreach (char c in input)
        {
            if (char.IsAsciiDigit(c))
                builder.Append(c);
        }

        return builder.ToString();
    }
}
