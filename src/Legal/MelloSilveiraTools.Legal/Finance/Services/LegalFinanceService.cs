using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.Repositories;
using Microsoft.Extensions.Logging;
using Npgsql;
using NpgsqlTypes;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Finance.Services;

/// <summary>
/// Thread-safe, Native AOT-compatible transactional legal finance engine implementing
/// <see cref="ILegalFinanceService"/> over pure Npgsql SQL and <see cref="IRepository.ExecuteInTransactionAsync{T}"/>.
/// </summary>
/// <param name="logger">Structured logger.</param>
/// <param name="repository">Repository providing RLS-scoped ACID transactions.</param>
/// <param name="currentUserProvider">Provider resolving the authenticated user and active company tenant.</param>
/// <param name="timeProvider">Mandatory clock abstraction for timestamps and overdue calculations.</param>
public sealed class LegalFinanceService(
    ILogger<LegalFinanceService> logger,
    IRepository repository,
    ICurrentUserProvider currentUserProvider,
    TimeProvider timeProvider) : ILegalFinanceService
{
    private static readonly string[] ValidBillingModels =
    [
        "fixo_parcelado",
        "partido_mensal",
        "exito_quota_litis",
        "hora_timesheet",
        "hibrido"
    ];

    private static readonly string[] ValidAgreementStatuses =
    [
        "ativo",
        "quitado",
        "inadimplente",
        "encerrado"
    ];

    private static readonly string[] ValidPaymentMethods =
    [
        "pix",
        "boleto",
        "transferencia",
        "cartao",
        "dinheiro",
        "outro"
    ];

    /// <inheritdoc/>
    public async Task<Result<CreateAgreementWithInstallmentsResponse>> CreateAgreementWithInstallmentsAsync(
        CreateAgreementWithInstallmentsRequest request,
        CancellationToken cancellationToken = default)
    {
        long? companyId = currentUserProvider.GetCurrentCompanyId();
        if (!companyId.HasValue || companyId.Value <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (request.ClientId <= 0)
            return Result.CreateBadRequest("client_id é obrigatório.");

        if (string.IsNullOrWhiteSpace(request.Title))
            return Result.CreateBadRequest("O título do contrato de honorários é obrigatório.");

        if (request.TotalValue < 0m)
            return Result.CreateBadRequest("O valor total não pode ser negativo.");

        if (!ValidBillingModels.Contains(request.BillingModel, StringComparer.Ordinal))
            return Result.CreateBadRequest("Modelo de cobrança inválido.");

        if (!ValidAgreementStatuses.Contains(request.Status, StringComparer.Ordinal))
            return Result.CreateBadRequest("Status do contrato de honorários inválido.");

        if (request.PaymentMethod is not null && !ValidPaymentMethods.Contains(request.PaymentMethod, StringComparer.Ordinal))
            return Result.CreateBadRequest("Método de pagamento inválido.");

        bool generatesInstallments = request.BillingModel is "fixo_parcelado" or "partido_mensal";
        int defaultCount = string.Equals(request.BillingModel, "partido_mensal", StringComparison.Ordinal) ? 12 : 1;
        int resolvedCount = Math.Max(1, request.InstallmentsCount ?? defaultCount);
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly firstDueDate = request.FirstDueDate ?? new DateOnly(now.UtcDateTime.Year, now.UtcDateTime.Month, 1);
        long? actorUserId = currentUserProvider.GetCurrentUserId();
        string trimmedTitle = request.Title.Trim();
        string resolvedCategory = !string.IsNullOrWhiteSpace(request.Category)
            ? request.Category.Trim()
            : string.Equals(request.BillingModel, "partido_mensal", StringComparison.Ordinal)
                ? "Partido Mensal"
                : "Honorários Iniciais";

        List<(decimal Amount, DateOnly DueDate, string Label)> schedule = generatesInstallments
            ? BuildInstallmentSchedule(request.BillingModel, request.TotalValue, resolvedCount, firstDueDate)
            : [];

        CreateAgreementWithInstallmentsResponse response = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string insertAgreementSql = """
                    INSERT INTO fee_agreements (
                        creation_timestamp, company_id, client_id, case_id, title, billing_model,
                        total_value, success_fee_percent, hourly_rate, installments_count,
                        first_due_date, status, contract_document_id, notes, is_deleted
                    )
                    VALUES (
                        @CreationTimestamp, @CompanyId, @ClientId, @CaseId, @Title, @BillingModel,
                        @TotalValue, @SuccessFeePercent, @HourlyRate, @InstallmentsCount,
                        @FirstDueDate, @Status, @ContractDocumentId, @Notes, FALSE
                    )
                    RETURNING id;
                    """;

                long agreementId;
                await using (NpgsqlCommand command = new(insertAgreementSql, connection, transaction))
                {
                    command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
                    command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId.Value });
                    command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = request.ClientId });
                    command.Parameters.Add(new NpgsqlParameter("CaseId", NpgsqlDbType.Bigint) { Value = (object?)request.CaseId ?? DBNull.Value });
                    command.Parameters.Add(new NpgsqlParameter("Title", NpgsqlDbType.Text) { Value = trimmedTitle });
                    command.Parameters.Add(new NpgsqlParameter("BillingModel", NpgsqlDbType.Text) { Value = request.BillingModel });
                    command.Parameters.Add(new NpgsqlParameter("TotalValue", NpgsqlDbType.Numeric) { Value = RoundMoney(request.TotalValue) });
                    command.Parameters.Add(new NpgsqlParameter("SuccessFeePercent", NpgsqlDbType.Numeric) { Value = request.SuccessFeePercent.HasValue ? RoundMoney(request.SuccessFeePercent.Value) : DBNull.Value });
                    command.Parameters.Add(new NpgsqlParameter("HourlyRate", NpgsqlDbType.Numeric) { Value = request.HourlyRate.HasValue ? RoundMoney(request.HourlyRate.Value) : DBNull.Value });
                    command.Parameters.Add(new NpgsqlParameter("InstallmentsCount", NpgsqlDbType.Integer) { Value = resolvedCount });
                    command.Parameters.Add(new NpgsqlParameter("FirstDueDate", NpgsqlDbType.Date) { Value = request.FirstDueDate.HasValue ? request.FirstDueDate.Value : DBNull.Value });
                    command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = request.Status });
                    command.Parameters.Add(new NpgsqlParameter("ContractDocumentId", NpgsqlDbType.Bigint) { Value = (object?)request.ContractDocumentId ?? DBNull.Value });
                    command.Parameters.Add(new NpgsqlParameter("Notes", NpgsqlDbType.Text) { Value = (object?)request.Notes ?? DBNull.Value });

                    object? scalar = await command.ExecuteScalarAsync(ct).ConfigureAwait(false);
                    agreementId = Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
                }

                List<long> installmentIds = [];
                decimal totalScheduled = 0m;
                foreach ((decimal amount, DateOnly dueDate, string label) in schedule)
                {
                    string description = $"{trimmedTitle} ({label})";
                    long txId = await InsertTransactionAsync(
                        connection,
                        transaction,
                        now,
                        companyId.Value,
                        request.ClientId,
                        request.CaseId,
                        agreementId,
                        "receita_honorario",
                        resolvedCategory,
                        description,
                        amount,
                        dueDate,
                        null,
                        request.PaymentMethod,
                        "pendente",
                        false,
                        null,
                        null,
                        actorUserId,
                        ct).ConfigureAwait(false);

                    installmentIds.Add(txId);
                    totalScheduled += amount;
                }

                string auditDetails = BuildJsonObject(writer =>
                {
                    writer.WriteNumber("agreement_id", agreementId);
                    writer.WriteString("title", trimmedTitle);
                    writer.WriteString("billing_model", request.BillingModel);
                    writer.WriteNumber("installments_count", installmentIds.Count);
                    writer.WriteNumber("total_scheduled", totalScheduled);
                });

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    now,
                    companyId.Value,
                    actorUserId,
                    "create_fee_agreement_with_installments",
                    "fee_agreements",
                    agreementId.ToString(CultureInfo.InvariantCulture),
                    auditDetails,
                    ct).ConfigureAwait(false);

                return new CreateAgreementWithInstallmentsResponse(
                    agreementId,
                    installmentIds,
                    installmentIds.Count,
                    RoundMoney(totalScheduled));
            },
            cancellationToken).ConfigureAwait(false);

        logger.LogInformation(
            "Created fee agreement {AgreementId} with {InstallmentCount} installments totaling {TotalScheduledAmount}",
            response.AgreementId,
            response.InstallmentCount,
            response.TotalScheduledAmount);

        return Result.CreateSuccessCreated(response);
    }

    /// <inheritdoc/>
    public async Task<Result<SettleTransactionResponse>> SettleTransactionAsync(
        long transactionId,
        SettleTransactionRequest request,
        CancellationToken cancellationToken = default)
    {
        long? companyId = currentUserProvider.GetCurrentCompanyId();
        if (!companyId.HasValue || companyId.Value <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (transactionId <= 0)
            return Result.CreateBadRequest("Identificador de lançamento inválido.");

        if (request.PaidAmount.HasValue && request.PaidAmount.Value <= 0m)
            return Result.CreateBadRequest("O valor pago deve ser maior que zero.");

        if (request.PaymentMethod is not null && !ValidPaymentMethods.Contains(request.PaymentMethod, StringComparer.Ordinal))
            return Result.CreateBadRequest("Método de pagamento inválido.");

        long? actorUserId = currentUserProvider.GetCurrentUserId();
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateTimeOffset paidAt = request.PaidAt ?? now;
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        Result<SettleTransactionResponse> outcome = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string selectSql = """
                    SELECT company_id, client_id, case_id, fee_agreement_id, transaction_type,
                           category, description, amount, due_date, status, is_reimbursable,
                           is_deleted, payment_method
                    FROM financial_transactions
                    WHERE id = @Id
                    FOR UPDATE;
                    """;

                long txCompanyId;
                long? txClientId;
                long? txCaseId;
                long? txAgreementId;
                string txType;
                string? txCategory;
                string txDescription;
                decimal txAmount;
                DateOnly? txDueDate;
                string txStatus;
                bool txIsReimbursable;
                bool txIsDeleted;
                string? existingPaymentMethod;

                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    selectCommand.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = transactionId });
                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    bool found = await reader.ReadAsync(ct).ConfigureAwait(false);
                    if (!found)
                        return Result.CreateNotFound($"Lançamento financeiro '{transactionId}' não encontrado.");

                    txCompanyId = reader.GetInt64(0);
                    txClientId = reader.IsDBNull(1) ? null : reader.GetInt64(1);
                    txCaseId = reader.IsDBNull(2) ? null : reader.GetInt64(2);
                    txAgreementId = reader.IsDBNull(3) ? null : reader.GetInt64(3);
                    txType = reader.GetString(4);
                    txCategory = reader.IsDBNull(5) ? null : reader.GetString(5);
                    txDescription = reader.GetString(6);
                    txAmount = reader.GetDecimal(7);
                    txDueDate = reader.IsDBNull(8) ? null : reader.GetFieldValue<DateOnly>(8);
                    txStatus = reader.GetString(9);
                    txIsReimbursable = reader.GetBoolean(10);
                    txIsDeleted = reader.GetBoolean(11);
                    existingPaymentMethod = reader.IsDBNull(12) ? null : reader.GetString(12);
                }

                if (txIsDeleted)
                    return Result.CreateBadRequest("Não é possível baixar um lançamento excluído.");

                if (string.Equals(txStatus, "pago", StringComparison.Ordinal))
                    return Result.CreateBadRequest("Este lançamento já está liquidado.");

                if (string.Equals(txStatus, "cancelado", StringComparison.Ordinal))
                    return Result.CreateBadRequest("Não é possível baixar um lançamento cancelado.");

                decimal settledAmount = request.PaidAmount.HasValue
                    ? RoundMoney(request.PaidAmount.Value)
                    : RoundMoney(txAmount);

                if (settledAmount > txAmount)
                    return Result.CreateBadRequest("O valor pago não pode exceder o valor do lançamento.");

                bool isPartial = settledAmount < txAmount;
                string? resolvedPaymentMethod = request.PaymentMethod ?? existingPaymentMethod;

                const string updateSql = """
                    UPDATE financial_transactions
                    SET status = 'pago',
                        amount = @SettledAmount,
                        paid_at = @PaidAt,
                        payment_method = @PaymentMethod,
                        receipt_storage_entry_id = COALESCE(@ReceiptStorageEntryId, receipt_storage_entry_id),
                        receipt_document_id = COALESCE(@ReceiptDocumentId, receipt_document_id)
                    WHERE id = @Id;
                    """;

                await using (NpgsqlCommand updateCommand = new(updateSql, connection, transaction))
                {
                    updateCommand.Parameters.Add(new NpgsqlParameter("Id", NpgsqlDbType.Bigint) { Value = transactionId });
                    updateCommand.Parameters.Add(new NpgsqlParameter("SettledAmount", NpgsqlDbType.Numeric) { Value = settledAmount });
                    updateCommand.Parameters.Add(new NpgsqlParameter("PaidAt", NpgsqlDbType.TimestampTz) { Value = paidAt });
                    updateCommand.Parameters.Add(new NpgsqlParameter("PaymentMethod", NpgsqlDbType.Text) { Value = (object?)resolvedPaymentMethod ?? DBNull.Value });
                    updateCommand.Parameters.Add(new NpgsqlParameter("ReceiptStorageEntryId", NpgsqlDbType.Bigint) { Value = (object?)request.ReceiptStorageEntryId ?? DBNull.Value });
                    updateCommand.Parameters.Add(new NpgsqlParameter("ReceiptDocumentId", NpgsqlDbType.Bigint) { Value = (object?)request.ReceiptDocumentId ?? DBNull.Value });
                    await updateCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                }

                long? remainingTransactionId = null;
                if (isPartial)
                {
                    decimal remainingAmount = RoundMoney(txAmount - settledAmount);
                    remainingTransactionId = await InsertTransactionAsync(
                        connection,
                        transaction,
                        now,
                        txCompanyId,
                        txClientId,
                        txCaseId,
                        txAgreementId,
                        txType,
                        txCategory,
                        $"Saldo remanescente — {txDescription}",
                        remainingAmount,
                        txDueDate,
                        null,
                        null,
                        "pendente",
                        false,
                        null,
                        null,
                        actorUserId,
                        ct).ConfigureAwait(false);
                }

                long? reimbursementTransactionId = null;
                if (txIsReimbursable)
                {
                    DateOnly reimbursementDueDate = today.AddDays(30);
                    reimbursementTransactionId = await InsertTransactionAsync(
                        connection,
                        transaction,
                        now,
                        txCompanyId,
                        txClientId,
                        txCaseId,
                        null,
                        "reembolso_custa",
                        "Custas Judiciais",
                        $"Reembolso de custa — {txDescription}",
                        settledAmount,
                        reimbursementDueDate,
                        null,
                        null,
                        "pendente",
                        false,
                        null,
                        null,
                        actorUserId,
                        ct).ConfigureAwait(false);
                }

                long resolvedCompanyId = companyId ?? txCompanyId;
                string auditDetails = BuildJsonObject(writer =>
                {
                    writer.WriteNumber("transaction_id", transactionId);
                    writer.WriteNumber("settled_amount", settledAmount);
                    writer.WriteBoolean("is_partial", isPartial);
                    if (resolvedPaymentMethod is not null)
                        writer.WriteString("payment_method", resolvedPaymentMethod);
                    if (reimbursementTransactionId.HasValue)
                        writer.WriteNumber("reimbursement_transaction_id", reimbursementTransactionId.Value);
                    if (remainingTransactionId.HasValue)
                        writer.WriteNumber("remaining_transaction_id", remainingTransactionId.Value);
                });

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    now,
                    resolvedCompanyId,
                    actorUserId,
                    "settle_financial_transaction",
                    "financial_transactions",
                    transactionId.ToString(CultureInfo.InvariantCulture),
                    auditDetails,
                    ct).ConfigureAwait(false);

                return Result.CreateSuccessOk(new SettleTransactionResponse(
                    transactionId,
                    "pago",
                    paidAt,
                    settledAmount,
                    reimbursementTransactionId,
                    remainingTransactionId));
            },
            cancellationToken).ConfigureAwait(false);

        return outcome;
    }

    /// <inheritdoc/>
    public async Task<Result<BillTimeEntriesResponse>> BillTimeEntriesAsync(
        BillTimeEntriesRequest request,
        CancellationToken cancellationToken = default)
    {
        long? companyId = currentUserProvider.GetCurrentCompanyId();
        if (!companyId.HasValue || companyId.Value <= 0)
            return Result.CreateBadRequest("Empresa ativa não identificada.");

        if (request.TimeEntryIds is null || request.TimeEntryIds.Count == 0)
            return Result.CreateBadRequest("Selecione ao menos um apontamento de horas para faturar.");

        long[] distinctIds = request.TimeEntryIds.Where(static id => id > 0).Distinct().ToArray();
        if (distinctIds.Length == 0)
            return Result.CreateBadRequest("Os identificadores de apontamentos informados são inválidos.");

        if (request.PaymentMethod is not null && !ValidPaymentMethods.Contains(request.PaymentMethod, StringComparer.Ordinal))
            return Result.CreateBadRequest("Método de pagamento inválido.");

        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
        DateOnly dueDate = request.DueDate ?? today.AddDays(15);
        long? actorUserId = currentUserProvider.GetCurrentUserId();

        Result<BillTimeEntriesResponse> outcome = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string selectSql = """
                    SELECT te.id,
                           te.company_id,
                           COALESCE(te.client_id, lc.client_id) AS resolved_client_id,
                           c.name AS client_name,
                           te.case_id,
                           lc.title AS case_title,
                           te.duration_minutes,
                           te.hours,
                           te.hourly_rate,
                           te.calculated_amount,
                           te.is_billable,
                           te.billing_status,
                           te.financial_transaction_id,
                           te.is_deleted
                    FROM time_entries te
                    INNER JOIN legal_cases lc ON lc.id = te.case_id
                    LEFT JOIN clients c ON c.id = COALESCE(te.client_id, lc.client_id)
                    WHERE te.id = ANY(@Ids)
                    ORDER BY te.id
                    FOR UPDATE OF te;
                    """;

                List<BillableTimeEntryRow> rows = [];
                await using (NpgsqlCommand selectCommand = new(selectSql, connection, transaction))
                {
                    selectCommand.Parameters.Add(new NpgsqlParameter("Ids", NpgsqlDbType.Array | NpgsqlDbType.Bigint) { Value = distinctIds });
                    await using NpgsqlDataReader reader = await selectCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        long? resolvedClientId = reader.IsDBNull(2) ? null : reader.GetInt64(2);
                        rows.Add(new BillableTimeEntryRow(
                            reader.GetInt64(0),
                            reader.GetInt64(1),
                            resolvedClientId,
                            reader.IsDBNull(3) ? null : reader.GetString(3),
                            reader.GetInt64(4),
                            reader.IsDBNull(5) ? null : reader.GetString(5),
                            reader.GetInt32(6),
                            reader.GetDecimal(7),
                            reader.IsDBNull(8) ? null : reader.GetDecimal(8),
                            reader.IsDBNull(9) ? null : reader.GetDecimal(9),
                            reader.GetBoolean(10),
                            reader.GetString(11),
                            reader.IsDBNull(12) ? null : reader.GetInt64(12),
                            reader.GetBoolean(13)));
                    }
                }

                if (rows.Count != distinctIds.Length)
                    return Result.CreateNotFound("Um ou mais apontamentos de horas não foram encontrados ou não pertencem à empresa ativa.");

                foreach (BillableTimeEntryRow row in rows)
                {
                    if (row.IsDeleted)
                        return Result.CreateBadRequest($"O apontamento '{row.Id}' está excluído e não pode ser faturado.");

                    bool alreadyBilled = string.Equals(row.BillingStatus, "faturado", StringComparison.Ordinal)
                        || row.FinancialTransactionId.HasValue;
                    if (alreadyBilled)
                        return Result.CreateBadRequest($"O apontamento '{row.Id}' já foi faturado.");

                    if (!row.IsBillable || string.Equals(row.BillingStatus, "nao_cobravel", StringComparison.Ordinal))
                        return Result.CreateBadRequest($"O apontamento '{row.Id}' está marcado como não cobrável.");

                    if (!row.ClientId.HasValue || row.ClientId.Value <= 0)
                        return Result.CreateBadRequest($"O apontamento '{row.Id}' não possui cliente associado.");
                }

                // Partition strictly so different clients are NEVER mixed into the same financial transaction.
                IEnumerable<IGrouping<(long ClientId, long CaseKey), BillableTimeEntryRow>> groups = request.GroupByCase
                    ? rows.GroupBy(static r => (r.ClientId!.Value, r.CaseId))
                    : rows.GroupBy(static r => (r.ClientId!.Value, 0L));

                List<BilledTransactionSummary> createdSummaries = [];
                decimal grandTotal = 0m;

                foreach (IGrouping<(long ClientId, long CaseKey), BillableTimeEntryRow> group in groups)
                {
                    List<BillableTimeEntryRow> partitionEntries = [.. group];
                    long partitionCompanyId = partitionEntries[0].CompanyId;
                    long partitionClientId = group.Key.ClientId;
                    string? clientName = partitionEntries[0].ClientName;

                    long[] distinctCases = partitionEntries.Select(static e => e.CaseId).Distinct().ToArray();
                    long? transactionCaseId = distinctCases.Length == 1 ? distinctCases[0] : null;
                    string? caseTitle = distinctCases.Length == 1 ? partitionEntries[0].CaseTitle : null;

                    decimal partitionAmount = 0m;
                    foreach (BillableTimeEntryRow entry in partitionEntries)
                    {
                        partitionAmount += CalculateEntryAmount(entry);
                    }

                    partitionAmount = RoundMoney(partitionAmount);
                    string description = BuildBillingDescription(
                        request.DescriptionTemplate,
                        partitionEntries.Count,
                        caseTitle,
                        clientName);

                    long createdTxId = await InsertTransactionAsync(
                        connection,
                        transaction,
                        now,
                        partitionCompanyId,
                        partitionClientId,
                        transactionCaseId,
                        null,
                        "receita_honorario",
                        "Honorários Iniciais",
                        description,
                        partitionAmount,
                        dueDate,
                        null,
                        request.PaymentMethod,
                        "pendente",
                        false,
                        null,
                        null,
                        actorUserId,
                        ct).ConfigureAwait(false);

                    long[] entryIds = partitionEntries.Select(static e => e.Id).ToArray();
                    const string updateEntriesSql = """
                        UPDATE time_entries
                        SET billing_status = 'faturado',
                            financial_transaction_id = @TransactionId
                        WHERE id = ANY(@EntryIds);
                        """;

                    await using (NpgsqlCommand updateCommand = new(updateEntriesSql, connection, transaction))
                    {
                        updateCommand.Parameters.Add(new NpgsqlParameter("TransactionId", NpgsqlDbType.Bigint) { Value = createdTxId });
                        updateCommand.Parameters.Add(new NpgsqlParameter("EntryIds", NpgsqlDbType.Array | NpgsqlDbType.Bigint) { Value = entryIds });
                        await updateCommand.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
                    }

                    string auditDetails = BuildJsonObject(writer =>
                    {
                        writer.WriteNumber("transaction_id", createdTxId);
                        writer.WriteNumber("client_id", partitionClientId);
                        if (transactionCaseId.HasValue)
                            writer.WriteNumber("case_id", transactionCaseId.Value);
                        writer.WriteNumber("amount", partitionAmount);
                        writer.WriteNumber("entries_count", entryIds.Length);
                        writer.WriteBoolean("grouped_by_case", request.GroupByCase);
                    });

                    await InsertAuditLogAsync(
                        connection,
                        transaction,
                        now,
                        partitionCompanyId,
                        actorUserId,
                        "bill_time_entries",
                        "financial_transactions",
                        createdTxId.ToString(CultureInfo.InvariantCulture),
                        auditDetails,
                        ct).ConfigureAwait(false);

                    createdSummaries.Add(new BilledTransactionSummary(
                        createdTxId,
                        partitionClientId,
                        transactionCaseId,
                        partitionAmount,
                        entryIds.Length,
                        entryIds));

                    grandTotal += partitionAmount;
                }

                return Result.CreateSuccessOk(new BillTimeEntriesResponse(
                    createdSummaries,
                    RoundMoney(grandTotal),
                    rows.Count));
            },
            cancellationToken).ConfigureAwait(false);

        if (outcome.Success && outcome.Data is not null)
        {
            logger.LogInformation(
                "Billed {EntriesCount} time entries into {TransactionsCount} client-safe transactions totaling {TotalAmount}",
                outcome.Data.TotalEntriesBilled,
                outcome.Data.Transactions.Count,
                outcome.Data.TotalAmount);
        }

        return outcome;
    }

    /// <inheritdoc/>
    public async Task<Result<FinanceSummaryResponse>> GetFinanceSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);
        DateOnly firstMonthStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        DateOnly lastMonthEnd = new DateOnly(today.Year, today.Month, 1).AddMonths(1);

        FinanceSummaryResponse summary = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string txAggregateSql = """
                    SELECT
                        COALESCE(SUM(CASE WHEN transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa') AND status IN ('pendente', 'atrasado') THEN amount ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa') AND status = 'pago' THEN amount ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN transaction_type IN ('despesa_custa_processual', 'despesa_operacional') AND status IN ('pendente', 'atrasado') THEN amount ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN transaction_type IN ('despesa_custa_processual', 'despesa_operacional') AND status = 'pago' THEN amount ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN status IN ('pendente', 'atrasado') AND (status = 'atrasado' OR (due_date IS NOT NULL AND due_date < @Today)) THEN amount ELSE 0 END), 0),
                        COUNT(*) FILTER (WHERE status IN ('pendente', 'atrasado') AND (status = 'atrasado' OR (due_date IS NOT NULL AND due_date < @Today)))
                    FROM financial_transactions
                    WHERE is_deleted = FALSE;
                    """;

                decimal totalReceivable = 0m;
                decimal totalReceived = 0m;
                decimal totalPayable = 0m;
                decimal totalPaid = 0m;
                decimal totalOverdue = 0m;
                int overdueCount = 0;

                await using (NpgsqlCommand txCommand = new(txAggregateSql, connection, transaction))
                {
                    txCommand.Parameters.Add(new NpgsqlParameter("Today", NpgsqlDbType.Date) { Value = today });
                    await using NpgsqlDataReader reader = await txCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    bool hasRow = await reader.ReadAsync(ct).ConfigureAwait(false);
                    if (hasRow)
                    {
                        totalReceivable = RoundMoney(reader.GetDecimal(0));
                        totalReceived = RoundMoney(reader.GetDecimal(1));
                        totalPayable = RoundMoney(reader.GetDecimal(2));
                        totalPaid = RoundMoney(reader.GetDecimal(3));
                        totalOverdue = RoundMoney(reader.GetDecimal(4));
                        overdueCount = Convert.ToInt32(reader.GetInt64(5), CultureInfo.InvariantCulture);
                    }
                }

                const string unbilledSql = """
                    SELECT
                        COALESCE(SUM(CASE WHEN hours > 0 THEN hours ELSE duration_minutes / 60.0 END), 0),
                        COALESCE(SUM(COALESCE(calculated_amount, (CASE WHEN hours > 0 THEN hours ELSE duration_minutes / 60.0 END) * COALESCE(hourly_rate, 0))), 0)
                    FROM time_entries
                    WHERE is_deleted = FALSE
                      AND is_billable = TRUE
                      AND billing_status = 'nao_faturado'
                      AND financial_transaction_id IS NULL;
                    """;

                decimal unbilledHours = 0m;
                decimal unbilledAmount = 0m;
                await using (NpgsqlCommand unbilledCommand = new(unbilledSql, connection, transaction))
                {
                    await using NpgsqlDataReader reader = await unbilledCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    bool hasRow = await reader.ReadAsync(ct).ConfigureAwait(false);
                    if (hasRow)
                    {
                        unbilledHours = RoundMoney(reader.GetDecimal(0));
                        unbilledAmount = RoundMoney(reader.GetDecimal(1));
                    }
                }

                const string cashflowSql = """
                    SELECT
                        TO_CHAR(COALESCE(due_date, creation_timestamp::date), 'YYYY-MM') AS month_key,
                        COALESCE(SUM(CASE WHEN transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa') THEN amount ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN transaction_type IN ('despesa_custa_processual', 'despesa_operacional') THEN amount ELSE 0 END), 0)
                    FROM financial_transactions
                    WHERE is_deleted = FALSE
                      AND status <> 'cancelado'
                      AND COALESCE(due_date, creation_timestamp::date) >= @StartDate
                      AND COALESCE(due_date, creation_timestamp::date) < @EndDate
                    GROUP BY month_key
                    ORDER BY month_key;
                    """;

                Dictionary<string, (decimal Revenue, decimal Expense)> buckets = new(StringComparer.Ordinal);
                await using (NpgsqlCommand cfCommand = new(cashflowSql, connection, transaction))
                {
                    cfCommand.Parameters.Add(new NpgsqlParameter("StartDate", NpgsqlDbType.Date) { Value = firstMonthStart });
                    cfCommand.Parameters.Add(new NpgsqlParameter("EndDate", NpgsqlDbType.Date) { Value = lastMonthEnd });
                    await using NpgsqlDataReader reader = await cfCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        string key = reader.GetString(0);
                        buckets[key] = (RoundMoney(reader.GetDecimal(1)), RoundMoney(reader.GetDecimal(2)));
                    }
                }

                List<MonthlyCashflowPoint> series = new(6);
                for (int i = 0; i < 6; i++)
                {
                    DateOnly month = firstMonthStart.AddMonths(i);
                    string key = month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
                    (decimal revenue, decimal expense) = buckets.TryGetValue(key, out (decimal Revenue, decimal Expense) found)
                        ? found
                        : (0m, 0m);
                    series.Add(new MonthlyCashflowPoint(key, revenue, expense, RoundMoney(revenue - expense)));
                }

                return new FinanceSummaryResponse(
                    totalReceivable,
                    totalReceived,
                    totalPayable,
                    totalPaid,
                    totalOverdue,
                    unbilledHours,
                    unbilledAmount,
                    overdueCount,
                    series);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(summary);
    }

    /// <inheritdoc/>
    public async Task ExportTransactionsCsvAsync(
        Stream destination,
        string? status = null,
        string? transactionType = null,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                const string sql = """
                    SELECT
                        ft.id,
                        ft.transaction_type,
                        ft.category,
                        ft.description,
                        c.name AS client_name,
                        lc.title AS case_title,
                        ft.amount,
                        ft.due_date,
                        ft.paid_at,
                        ft.payment_method,
                        CASE
                            WHEN ft.status = 'pendente' AND ft.due_date IS NOT NULL AND ft.due_date < @Today THEN 'atrasado'
                            ELSE ft.status
                        END AS effective_status,
                        ft.is_reimbursable
                    FROM financial_transactions ft
                    LEFT JOIN clients c ON c.id = ft.client_id
                    LEFT JOIN legal_cases lc ON lc.id = ft.case_id
                    WHERE ft.is_deleted = FALSE
                      AND (
                          @Status IS NULL
                          OR (@Status = 'atrasado' AND (ft.status = 'atrasado' OR (ft.status IN ('pendente', 'parcial') AND ft.due_date < @Today)))
                          OR (@Status <> 'atrasado' AND ft.status = @Status)
                      )
                      AND (@TransactionType IS NULL OR ft.transaction_type = @TransactionType)
                    ORDER BY COALESCE(ft.due_date, ft.creation_timestamp::date) DESC, ft.id DESC;
                    """;

                await using StreamWriter writer = new(destination, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), bufferSize: 16384, leaveOpen: true);
                await writer.WriteLineAsync("\"id\";\"tipo\";\"categoria\";\"descricao\";\"cliente\";\"caso\";\"valor\";\"vencimento\";\"pago_em\";\"metodo_pagamento\";\"status\";\"reembolsavel\"").ConfigureAwait(false);

                await using NpgsqlCommand command = new(sql, connection, transaction);
                command.Parameters.Add(new NpgsqlParameter("Today", NpgsqlDbType.Date) { Value = today });
                command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = string.IsNullOrWhiteSpace(status) ? DBNull.Value : status.Trim() });
                command.Parameters.Add(new NpgsqlParameter("TransactionType", NpgsqlDbType.Text) { Value = string.IsNullOrWhiteSpace(transactionType) ? DBNull.Value : transactionType.Trim() });

                await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
                while (await reader.ReadAsync(ct).ConfigureAwait(false))
                {
                    string[] fields =
                    [
                        reader.GetInt64(0).ToString(CultureInfo.InvariantCulture),
                        reader.GetString(1),
                        reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                        reader.GetString(3),
                        reader.IsDBNull(4) ? string.Empty : reader.GetString(4),
                        reader.IsDBNull(5) ? string.Empty : reader.GetString(5),
                        reader.GetDecimal(6).ToString("F2", CultureInfo.InvariantCulture),
                        reader.IsDBNull(7) ? string.Empty : reader.GetFieldValue<DateOnly>(7).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        reader.IsDBNull(8) ? string.Empty : reader.GetFieldValue<DateTimeOffset>(8).ToString("O", CultureInfo.InvariantCulture),
                        reader.IsDBNull(9) ? string.Empty : reader.GetString(9),
                        reader.GetString(10),
                        reader.GetBoolean(11) ? "sim" : "nao"
                    ];

                    await writer.WriteLineAsync(string.Join(';', fields.Select(EscapeCsv))).ConfigureAwait(false);
                }

                await writer.FlushAsync(ct).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<Result<ReportsSummaryResponse>> GetReportsSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        ReportsSummaryResponse report = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                List<CategoryAmountStat> byArea = [];
                const string byAreaSql = """
                    SELECT practice_area, COUNT(*), COALESCE(SUM(case_value), 0)
                    FROM legal_cases
                    WHERE is_deleted = FALSE
                    GROUP BY practice_area
                    ORDER BY COUNT(*) DESC, practice_area;
                    """;
                await using (NpgsqlCommand areaCommand = new(byAreaSql, connection, transaction))
                {
                    await using NpgsqlDataReader reader = await areaCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        byArea.Add(new CategoryAmountStat(
                            reader.GetString(0),
                            Convert.ToInt32(reader.GetInt64(1), CultureInfo.InvariantCulture),
                            RoundMoney(reader.GetDecimal(2))));
                    }
                }

                List<CategoryAmountStat> byStatus = [];
                const string byStatusSql = """
                    SELECT status, COUNT(*), COALESCE(SUM(case_value), 0)
                    FROM legal_cases
                    WHERE is_deleted = FALSE
                    GROUP BY status
                    ORDER BY COUNT(*) DESC, status;
                    """;
                await using (NpgsqlCommand statusCommand = new(byStatusSql, connection, transaction))
                {
                    await using NpgsqlDataReader reader = await statusCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        byStatus.Add(new CategoryAmountStat(
                            reader.GetString(0),
                            Convert.ToInt32(reader.GetInt64(1), CultureInfo.InvariantCulture),
                            RoundMoney(reader.GetDecimal(2))));
                    }
                }

                List<UserProductivityStat> productivity = [];
                const string productivitySql = """
                    SELECT
                        te.user_id,
                        COALESCE(NULLIF(u.name, ''), u.username, '') AS user_name,
                        COALESCE(SUM(CASE WHEN te.hours > 0 THEN te.hours ELSE te.duration_minutes / 60.0 END), 0),
                        COALESCE(SUM(CASE WHEN te.is_billable THEN (CASE WHEN te.hours > 0 THEN te.hours ELSE te.duration_minutes / 60.0 END) ELSE 0 END), 0),
                        COALESCE(SUM(CASE WHEN te.billing_status = 'faturado' THEN COALESCE(te.calculated_amount, (CASE WHEN te.hours > 0 THEN te.hours ELSE te.duration_minutes / 60.0 END) * COALESCE(te.hourly_rate, 0)) ELSE 0 END), 0)
                    FROM time_entries te
                    INNER JOIN users u ON u.id = te.user_id
                    WHERE te.is_deleted = FALSE
                    GROUP BY te.user_id, u.name, u.username
                    ORDER BY 3 DESC;
                    """;
                await using (NpgsqlCommand prodCommand = new(productivitySql, connection, transaction))
                {
                    await using NpgsqlDataReader reader = await prodCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        productivity.Add(new UserProductivityStat(
                            reader.GetInt64(0),
                            reader.GetString(1),
                            RoundMoney(reader.GetDecimal(2)),
                            RoundMoney(reader.GetDecimal(3)),
                            RoundMoney(reader.GetDecimal(4))));
                    }
                }

                List<ClientProfitabilityStat> profitability = [];
                const string profitabilitySql = """
                    WITH tx_agg AS (
                        SELECT
                            client_id,
                            COALESCE(SUM(CASE WHEN transaction_type IN ('receita_honorario', 'receita_exito', 'receita_sucumbencia', 'reembolso_custa') AND status <> 'cancelado' THEN amount ELSE 0 END), 0) AS revenue,
                            COALESCE(SUM(CASE WHEN transaction_type IN ('despesa_custa_processual', 'despesa_operacional') AND status <> 'cancelado' THEN amount ELSE 0 END), 0) AS expenses
                        FROM financial_transactions
                        WHERE is_deleted = FALSE AND client_id IS NOT NULL
                        GROUP BY client_id
                    ),
                    hr_agg AS (
                        SELECT
                            COALESCE(te.client_id, lc.client_id) AS client_id,
                            COALESCE(SUM(CASE WHEN te.hours > 0 THEN te.hours ELSE te.duration_minutes / 60.0 END), 0) AS logged_hours
                        FROM time_entries te
                        INNER JOIN legal_cases lc ON lc.id = te.case_id
                        WHERE te.is_deleted = FALSE
                        GROUP BY COALESCE(te.client_id, lc.client_id)
                    )
                    SELECT
                        c.id,
                        c.name,
                        COALESCE(t.revenue, 0),
                        COALESCE(t.expenses, 0),
                        COALESCE(h.logged_hours, 0)
                    FROM clients c
                    LEFT JOIN tx_agg t ON t.client_id = c.id
                    LEFT JOIN hr_agg h ON h.client_id = c.id
                    WHERE c.is_deleted = FALSE
                      AND (COALESCE(t.revenue, 0) > 0 OR COALESCE(t.expenses, 0) > 0 OR COALESCE(h.logged_hours, 0) > 0)
                    ORDER BY (COALESCE(t.revenue, 0) - COALESCE(t.expenses, 0)) DESC, c.name;
                    """;
                await using (NpgsqlCommand profCommand = new(profitabilitySql, connection, transaction))
                {
                    await using NpgsqlDataReader reader = await profCommand.ExecuteReaderAsync(ct).ConfigureAwait(false);
                    while (await reader.ReadAsync(ct).ConfigureAwait(false))
                    {
                        decimal revenue = RoundMoney(reader.GetDecimal(2));
                        decimal expenses = RoundMoney(reader.GetDecimal(3));
                        decimal loggedHours = RoundMoney(reader.GetDecimal(4));
                        profitability.Add(new ClientProfitabilityStat(
                            reader.GetInt64(0),
                            reader.GetString(1),
                            revenue,
                            expenses,
                            RoundMoney(revenue - expenses),
                            loggedHours));
                    }
                }

                return new ReportsSummaryResponse(byArea, byStatus, productivity, profitability);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(report);
    }

    private static List<(decimal Amount, DateOnly DueDate, string Label)> BuildInstallmentSchedule(
        string billingModel,
        decimal totalValue,
        int count,
        DateOnly firstDueDate)
    {
        List<(decimal Amount, DateOnly DueDate, string Label)> items = new(count);
        decimal normalizedTotal = RoundMoney(totalValue);
        bool isMonthlyRetainer = string.Equals(billingModel, "partido_mensal", StringComparison.Ordinal);
        decimal perInstallment = isMonthlyRetainer
            ? normalizedTotal
            : RoundMoney(normalizedTotal / count);

        for (int index = 0; index < count; index++)
        {
            bool isLast = index == count - 1;
            decimal amount = isMonthlyRetainer
                ? perInstallment
                : isLast
                    ? RoundMoney(normalizedTotal - (perInstallment * (count - 1)))
                    : perInstallment;
            string label = count > 1 ? $"{index + 1}/{count}" : "parcela única";
            items.Add((amount, firstDueDate.AddMonths(index), label));
        }

        return items;
    }

    private static decimal CalculateEntryAmount(BillableTimeEntryRow entry)
    {
        if (entry.CalculatedAmount.HasValue)
            return RoundMoney(entry.CalculatedAmount.Value);

        decimal effectiveHours = entry.Hours > 0m ? entry.Hours : entry.DurationMinutes / 60m;
        decimal rate = entry.HourlyRate ?? 0m;
        return RoundMoney(effectiveHours * rate);
    }

    private static string BuildBillingDescription(
        string? template,
        int count,
        string? caseTitle,
        string? clientName)
    {
        if (!string.IsNullOrWhiteSpace(template))
        {
            return template
                .Replace("{count}", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{case}", caseTitle ?? string.Empty, StringComparison.Ordinal)
                .Replace("{client}", clientName ?? string.Empty, StringComparison.Ordinal)
                .Trim();
        }

        string plural = count != 1 ? "s" : string.Empty;
        string suffix = !string.IsNullOrWhiteSpace(caseTitle)
            ? $" · {caseTitle}"
            : !string.IsNullOrWhiteSpace(clientName)
                ? $" · {clientName}"
                : string.Empty;

        return $"Horas faturadas — {count} apontamento{plural}{suffix}";
    }

    private static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string EscapeCsv(string value)
    {
        string sanitized = value;
        if (sanitized.Length > 0)
        {
            char firstChar = sanitized[0];
            string trimmedStart = sanitized.TrimStart();
            char firstNonWhitespace = trimmedStart.Length > 0 ? trimmedStart[0] : firstChar;
            bool isFormula = firstChar is '=' or '+' or '-' or '@' or '\t' or '\r'
                || firstNonWhitespace is '=' or '+' or '-' or '@';
            if (isFormula)
                sanitized = $"'{sanitized}";
        }

        return $"\"{sanitized.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string BuildJsonObject(Action<Utf8JsonWriter> writeProperties)
    {
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream))
        {
            writer.WriteStartObject();
            writeProperties(writer);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static async Task<long> InsertTransactionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DateTimeOffset now,
        long companyId,
        long? clientId,
        long? caseId,
        long? feeAgreementId,
        string transactionType,
        string? category,
        string description,
        decimal amount,
        DateOnly? dueDate,
        DateTimeOffset? paidAt,
        string? paymentMethod,
        string status,
        bool isReimbursable,
        long? receiptDocumentId,
        long? receiptStorageEntryId,
        long? createdByUserId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO financial_transactions (
                creation_timestamp, company_id, client_id, case_id, fee_agreement_id,
                transaction_type, category, description, amount, due_date, paid_at,
                payment_method, status, is_reimbursable, receipt_document_id,
                receipt_storage_entry_id, created_by_user_id, is_deleted
            )
            VALUES (
                @CreationTimestamp, @CompanyId, @ClientId, @CaseId, @FeeAgreementId,
                @TransactionType, @Category, @Description, @Amount, @DueDate, @PaidAt,
                @PaymentMethod, @Status, @IsReimbursable, @ReceiptDocumentId,
                @ReceiptStorageEntryId, @CreatedByUserId, FALSE
            )
            RETURNING id;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = (object?)clientId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("CaseId", NpgsqlDbType.Bigint) { Value = (object?)caseId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("FeeAgreementId", NpgsqlDbType.Bigint) { Value = (object?)feeAgreementId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("TransactionType", NpgsqlDbType.Text) { Value = transactionType });
        command.Parameters.Add(new NpgsqlParameter("Category", NpgsqlDbType.Text) { Value = (object?)category ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Description", NpgsqlDbType.Text) { Value = description });
        command.Parameters.Add(new NpgsqlParameter("Amount", NpgsqlDbType.Numeric) { Value = RoundMoney(amount) });
        command.Parameters.Add(new NpgsqlParameter("DueDate", NpgsqlDbType.Date) { Value = dueDate.HasValue ? dueDate.Value : DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("PaidAt", NpgsqlDbType.TimestampTz) { Value = paidAt.HasValue ? paidAt.Value : DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("PaymentMethod", NpgsqlDbType.Text) { Value = (object?)paymentMethod ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = status });
        command.Parameters.Add(new NpgsqlParameter("IsReimbursable", NpgsqlDbType.Boolean) { Value = isReimbursable });
        command.Parameters.Add(new NpgsqlParameter("ReceiptDocumentId", NpgsqlDbType.Bigint) { Value = (object?)receiptDocumentId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("ReceiptStorageEntryId", NpgsqlDbType.Bigint) { Value = (object?)receiptStorageEntryId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("CreatedByUserId", NpgsqlDbType.Bigint) { Value = (object?)createdByUserId ?? DBNull.Value });

        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task InsertAuditLogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        DateTimeOffset now,
        long companyId,
        long? actorUserId,
        string action,
        string entityName,
        string entityId,
        string detailsJson,
        CancellationToken cancellationToken)
    {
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

    private sealed record BillableTimeEntryRow(
        long Id,
        long CompanyId,
        long? ClientId,
        string? ClientName,
        long CaseId,
        string? CaseTitle,
        int DurationMinutes,
        decimal Hours,
        decimal? HourlyRate,
        decimal? CalculatedAmount,
        bool IsBillable,
        string BillingStatus,
        long? FinancialTransactionId,
        bool IsDeleted);
}
