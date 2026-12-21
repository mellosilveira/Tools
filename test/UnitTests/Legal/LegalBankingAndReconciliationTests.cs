using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Finance.Constants;
using MelloSilveiraTools.Legal.Integrations;
using MelloSilveiraTools.Legal.Integrations.Banking;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Polly;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace UnitTests.Legal;

/// <summary>
/// Fast DB-free unit tests covering Fase 6 OFX 1.x/2.x parsing, Pagar.me V5 mock provider,
/// HMAC-SHA256 webhook verification, 202/200 status override, read-only Stone provider,
/// and pure reconciliation scoring/allocation math.
/// </summary>
public sealed class LegalBankingAndReconciliationTests
{
    private const string SampleOfxSgml = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        ENCODING:USASCII
        <OFX>
          <BANKMSGSRSV1>
            <STMTTRNRS>
              <STMTRS>
                <CURDEF>BRL
                <BANKACCTFROM>
                  <BANKID>0197
                  <ACCTID>123456-7
                </BANKACCTFROM>
                <BANKTRANLIST>
                  <STMTTRN>
                    <TRNTYPE>CREDIT
                    <DTPOSTED>20261215120000[-3:BRT]
                    <TRNAMT>1.234,56
                    <FITID>FIT-PIX-001
                    <NAME>Cliente Alfa Ltda
                    <MEMO>PIX RECEBIDO CNPJ 12.345.678/0001-95
                  </STMTTRN>
                  <STMTTRN>
                    <TRNTYPE>DEBIT
                    <DTPOSTED>20261216
                    <TRNAMT>-45.90
                    <FITID>FIT-FEE-002
                    <NAME>Tarifa Bancaria
                    <MEMO>TARIFA MENSAL
                  </STMTTRN>
                </BANKTRANLIST>
                <LEDGERBAL>
                  <BALAMT>14.850,75
                  <DTASOF>20261216180000[-3:BRT]
                </LEDGERBAL>
              </STMTRS>
            </STMTTRNRS>
          </BANKMSGSRSV1>
        </OFX>
        """;

    private const string SampleOfxXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <OFX>
          <BANKMSGSRSV1>
            <STMTTRNRS>
              <STMTRS>
                <CURDEF>BRL</CURDEF>
                <BANKACCTFROM>
                  <BANKID>0197</BANKID>
                  <ACCTID>123456-7</ACCTID>
                </BANKACCTFROM>
                <BANKTRANLIST>
                  <STMTTRN>
                    <TRNTYPE>CREDIT</TRNTYPE>
                    <DTPOSTED>20261215120000[-3:BRT]</DTPOSTED>
                    <TRNAMT>1234.56</TRNAMT>
                    <FITID>FIT-PIX-001</FITID>
                    <NAME>Cliente Alfa Ltda</NAME>
                    <MEMO>PIX RECEBIDO CNPJ 12.345.678/0001-95</MEMO>
                  </STMTTRN>
                  <STMTTRN>
                    <TRNTYPE>DEBIT</TRNTYPE>
                    <DTPOSTED>20261216</DTPOSTED>
                    <TRNAMT>-45,90</TRNAMT>
                    <FITID>FIT-FEE-002</FITID>
                    <NAME>Tarifa Bancaria</NAME>
                    <MEMO>TARIFA MENSAL</MEMO>
                  </STMTTRN>
                </BANKTRANLIST>
                <LEDGERBAL>
                  <BALAMT>14850.75</BALAMT>
                  <DTASOF>20261216180000[-3:BRT]</DTASOF>
                </LEDGERBAL>
              </STMTRS>
            </STMTTRNRS>
          </BANKMSGSRSV1>
        </OFX>
        """;

    private static readonly DateTimeOffset FixedUtcNow = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

    private static LegalHttpResiliencePipeline CreateNoRetryPipeline()
    {
        ResiliencePipelineSettings settings = new()
        {
            BackoffType = DelayBackoffType.Constant,
            MaxRetryAttempts = 1,
            DelayInMilliseconds = 1,
            UseJitter = false
        };
        return new LegalHttpResiliencePipeline(NullLogger<LegalHttpResiliencePipeline>.Instance, settings);
    }

    private static IHttpClientFactory CreateFailIfCalledHttpFactory()
    {
        Mock<IHttpClientFactory> factoryMock = new();
        factoryMock
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Throws(new InvalidOperationException("HTTP client must not be used in mock mode."));
        return factoryMock.Object;
    }

    private static string ComputeHmacSha256Hex(string secret, string payload)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
        byte[] hash = HMACSHA256.HashData(keyBytes, payloadBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static PagarMePaymentProvider CreatePagarMeMock(
        string? webhookSecret = "whsec_test_secret_2026",
        bool return200Ok = false,
        FakeTimeProvider? timeProvider = null)
    {
        LegalIntegrationsSettings settings = new()
        {
            Banking = new BankingSettings
            {
                UseMockBanking = true,
                PagarMe = new PagarMeSettings
                {
                    WebhookSecret = webhookSecret,
                    Return200OkOnWebhook = return200Ok
                }
            }
        };

        return new PagarMePaymentProvider(
            NullLogger<PagarMePaymentProvider>.Instance,
            CreateFailIfCalledHttpFactory(),
            timeProvider ?? new FakeTimeProvider(FixedUtcNow),
            CreateNoRetryPipeline(),
            settings);
    }

    private static StoneBankProvider CreateStoneMock(FakeTimeProvider? timeProvider = null)
    {
        LegalIntegrationsSettings settings = new()
        {
            Banking = new BankingSettings
            {
                UseMockBanking = true
            }
        };

        return new StoneBankProvider(
            NullLogger<StoneBankProvider>.Instance,
            CreateFailIfCalledHttpFactory(),
            timeProvider ?? new FakeTimeProvider(FixedUtcNow),
            CreateNoRetryPipeline(),
            settings);
    }

    // ==================== OfxStatementParser ====================

    [Fact]
    public void OfxStatementParser_ParseSgmlBrazilianStatement_ExtractsTransactionsBalanceAndDocument()
    {
        // Act
        OfxParsedStatement statement = OfxStatementParser.Parse(SampleOfxSgml);

        // Assert
        Assert.Equal("sgml-1.x", statement.Format);
        Assert.Equal("0197", statement.BankId);
        Assert.Equal("123456-7", statement.AccountId);
        Assert.Equal("BRL", statement.Currency);
        Assert.Equal(14850.75m, statement.LedgerBalance);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 21, 0, 0, TimeSpan.Zero), statement.LedgerBalanceDate);
        Assert.Equal(2, statement.Transactions.Count);

        BankStatementEntry credit = statement.Transactions[0];
        Assert.Equal("FIT-PIX-001", credit.ExternalTransactionId);
        Assert.Equal(1234.56m, credit.Amount);
        Assert.Equal(BankTransactionDirections.Credit, credit.Direction);
        Assert.Equal(PaymentRails.Pix, credit.PaymentRail);
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 15, 0, 0, TimeSpan.Zero), credit.OccurredAt);
        Assert.Equal("Cliente Alfa Ltda", credit.CounterpartyName);
        Assert.Equal("12345678000195", credit.CounterpartyDocument);
        Assert.Equal("Cliente Alfa Ltda - PIX RECEBIDO CNPJ 12.345.678/0001-95", credit.Description);

        BankStatementEntry debit = statement.Transactions[1];
        Assert.Equal("FIT-FEE-002", debit.ExternalTransactionId);
        Assert.Equal(45.90m, debit.Amount);
        Assert.Equal(BankTransactionDirections.Debit, debit.Direction);
        Assert.Equal(PaymentRails.Ofx, debit.PaymentRail);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.Zero), debit.OccurredAt);
    }

    [Fact]
    public void OfxStatementParser_ParseXml2x_MatchesSgmlParity()
    {
        // Act
        OfxParsedStatement sgml = OfxStatementParser.Parse(SampleOfxSgml);
        OfxParsedStatement xml = OfxStatementParser.Parse(SampleOfxXml);

        // Assert
        Assert.Equal("xml-2.x", xml.Format);
        Assert.Equal(sgml.BankId, xml.BankId);
        Assert.Equal(sgml.AccountId, xml.AccountId);
        Assert.Equal(sgml.Currency, xml.Currency);
        Assert.Equal(sgml.LedgerBalance, xml.LedgerBalance);
        Assert.Equal(sgml.LedgerBalanceDate, xml.LedgerBalanceDate);
        Assert.Equal(sgml.Transactions.Count, xml.Transactions.Count);

        for (int i = 0; i < sgml.Transactions.Count; i++)
        {
            BankStatementEntry s = sgml.Transactions[i];
            BankStatementEntry x = xml.Transactions[i];
            Assert.Equal(s.ExternalTransactionId, x.ExternalTransactionId);
            Assert.Equal(s.OccurredAt, x.OccurredAt);
            Assert.Equal(s.Amount, x.Amount);
            Assert.Equal(s.Direction, x.Direction);
            Assert.Equal(s.PaymentRail, x.PaymentRail);
            Assert.Equal(s.CounterpartyName, x.CounterpartyName);
            Assert.Equal(s.CounterpartyDocument, x.CounterpartyDocument);
            Assert.Equal(s.Description, x.Description);
        }
    }

    [Fact]
    public async Task OfxStatementParser_ParseAsync_DecodesLatin1BrazilianCharacters()
    {
        // Arrange
        string latin1Ofx = """
            <OFX>
              <BANKTRANLIST>
                <STMTTRN>
                  <TRNTYPE>CREDIT
                  <DTPOSTED>20261215
                  <TRNAMT>500,00
                  <FITID>FIT-LATIN-1
                  <NAME>José Conceição
                  <MEMO>Honorários Advocatícios
                </STMTTRN>
              </BANKTRANLIST>
            </OFX>
            """;
        byte[] latin1Bytes = Encoding.Latin1.GetBytes(latin1Ofx);
        using MemoryStream stream = new(latin1Bytes);

        // Act
        OfxParsedStatement statement = await OfxStatementParser.ParseAsync(stream);

        // Assert
        Assert.Single(statement.Transactions);
        Assert.Equal("José Conceição", statement.Transactions[0].CounterpartyName);
        Assert.Equal(500.00m, statement.Transactions[0].Amount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not an ofx file at all")]
    [InlineData("<?xml version=\"1.0\"?><OFX><BROKEN")]
    [InlineData("<OFX><STMTTRN><FITID>BAD<TRNAMT>abc<DTPOSTED>invalid</STMTTRN></OFX>")]
    public void OfxStatementParser_MalformedOrEmptyInput_ReturnsEmptyWithoutThrowing(string raw)
    {
        // Act
        OfxParsedStatement statement = OfxStatementParser.Parse(raw);

        // Assert
        Assert.NotNull(statement);
        Assert.Empty(statement.Transactions);
    }

    [Theory]
    [InlineData("1.234,56", true, 1234.56)]
    [InlineData("1,234.56", true, 1234.56)]
    [InlineData("987,65", true, 987.65)]
    [InlineData("-120,50", true, -120.50)]
    [InlineData("-45.90", true, -45.90)]
    [InlineData("invalid", false, 0)]
    [InlineData("", false, 0)]
    public void OfxStatementParser_TryParseOfxAmount_HandlesBrazilianAndInvariantFormats(string raw, bool expectedSuccess, decimal expectedAmount)
    {
        // Act
        bool success = OfxStatementParser.TryParseOfxAmount(raw, out decimal amount);

        // Assert
        Assert.Equal(expectedSuccess, success);
        Assert.Equal(expectedAmount, amount);
    }

    // ==================== PagarMePaymentProvider (mock mode) ====================

    [Fact]
    public async Task PagarMePaymentProvider_CreateChargeAsync_Pix_EmitsChargeIdQrAndCopyPaste()
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock();
        CreatePaymentChargeProviderRequest request = new(
            CompanyId: 10,
            FinancialTransactionId: 55,
            Amount: 1500.50m,
            PaymentMethod: "pix",
            Description: "Honorarios Parcela 1",
            DueDate: new DateOnly(2026, 12, 30),
            CustomerName: "Maria Silva",
            CustomerDocument: "123.456.789-01",
            CustomerEmail: "maria@teste.local");

        // Act
        Result<PaymentChargeResult> result = await provider.CreateChargeAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.StartsWith("ch_mock_10_55", result.Data.ExternalChargeId, StringComparison.Ordinal);
        Assert.Equal("pagarme", result.Data.Provider);
        Assert.Equal("pending", result.Data.Status);
        Assert.Equal(1500.50m, result.Data.Amount);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.PixQrCode));
        Assert.False(string.IsNullOrWhiteSpace(result.Data.PixCopyPaste));
        Assert.Null(result.Data.BoletoBarcode);
        Assert.Null(result.Data.BoletoUrl);
    }

    [Fact]
    public async Task PagarMePaymentProvider_CreateChargeAsync_Boleto_EmitsBarcodeAndUrl()
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock();
        CreatePaymentChargeProviderRequest request = new(
            CompanyId: 10,
            FinancialTransactionId: 56,
            Amount: 2000.00m,
            PaymentMethod: "boleto",
            Description: "Honorarios Boleto",
            DueDate: new DateOnly(2026, 12, 30),
            CustomerName: "Empresa Beta LTDA",
            CustomerDocument: "12.345.678/0001-95",
            CustomerEmail: "financeiro@beta.local");

        // Act
        Result<PaymentChargeResult> result = await provider.CreateChargeAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.StartsWith("ch_mock_10_56", result.Data.ExternalChargeId, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.BoletoBarcode));
        Assert.False(string.IsNullOrWhiteSpace(result.Data.BoletoUrl));
        Assert.Null(result.Data.PixQrCode);
        Assert.Null(result.Data.PixCopyPaste);
    }

    [Fact]
    public async Task PagarMePaymentProvider_CreateChargeAsync_Card_EmitsChargeIdAndPaymentLink()
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock();
        CreatePaymentChargeProviderRequest request = new(
            CompanyId: 10,
            FinancialTransactionId: 57,
            Amount: 750.25m,
            PaymentMethod: "cartao",
            Description: "Consulta Juridica",
            DueDate: null,
            CustomerName: "Joao Pereira",
            CustomerDocument: "11122233344",
            CustomerEmail: "joao@teste.local");

        // Act
        Result<PaymentChargeResult> result = await provider.CreateChargeAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.StartsWith("ch_mock_10_57", result.Data.ExternalChargeId, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.PaymentLinkUrl));
        Assert.Null(result.Data.PixCopyPaste);
        Assert.Null(result.Data.BoletoBarcode);
    }

    [Fact]
    public async Task PagarMePaymentProvider_CreateSubscriptionAsync_PartidoMensal_ReturnsActiveMetadata()
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock();
        CreatePaymentSubscriptionProviderRequest request = new(
            CompanyId: 10,
            FeeAgreementId: 88,
            Amount: 3500.00m,
            PaymentMethod: "pix",
            Description: "Partido Mensal Empresarial",
            FirstDueDate: new DateOnly(2027, 1, 10),
            BillingCycles: 12,
            CustomerName: "Empresa Gama SA",
            CustomerDocument: "98765432000100",
            CustomerEmail: "ap@gama.local");

        // Act
        Result<PaymentSubscriptionResult> result = await provider.CreateSubscriptionAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("sub_mock_10_88_20270110", result.Data.ExternalSubscriptionId);
        Assert.Equal("pagarme", result.Data.Provider);
        Assert.Equal("active", result.Data.Status);
        Assert.Equal(3500.00m, result.Data.Amount);
        Assert.Equal(new DateOnly(2027, 1, 10), result.Data.NextBillingDate);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.PaymentLinkUrl));
    }

    [Fact]
    public void PagarMePaymentProvider_VerifyWebhookSignature_ValidatesHmacSha256ConstantTime()
    {
        // Arrange
        const string secret = "whsec_pagarme_test_99";
        const string payload = "{\"id\":\"hook_1\",\"type\":\"charge.paid\",\"data\":{\"id\":\"ch_1\",\"amount\":150000}}";
        string validHex = ComputeHmacSha256Hex(secret, payload);
        PagarMePaymentProvider provider = CreatePagarMeMock(webhookSecret: secret);
        PagarMePaymentProvider wrongSecretProvider = CreatePagarMeMock(webhookSecret: "whsec_other");
        PagarMePaymentProvider missingSecretProvider = CreatePagarMeMock(webhookSecret: null);

        // Act & Assert
        Assert.True(provider.VerifyWebhookSignature(payload, validHex));
        Assert.True(provider.VerifyWebhookSignature(payload, $"sha256={validHex}"));
        Assert.True(provider.VerifyWebhookSignature(payload, validHex.ToUpperInvariant()));
        Assert.False(provider.VerifyWebhookSignature(payload + " ", validHex));
        Assert.False(provider.VerifyWebhookSignature(payload, string.Empty));
        Assert.False(provider.VerifyWebhookSignature(payload, null));
        Assert.False(provider.VerifyWebhookSignature(payload, "not-valid-hex!!!"));
        Assert.False(wrongSecretProvider.VerifyWebhookSignature(payload, validHex));
        Assert.False(missingSecretProvider.VerifyWebhookSignature(payload, validHex));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PagarMePaymentProvider_Return200OkOnWebhook_RespectsSetting(bool return200Ok)
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock(return200Ok: return200Ok);
        BankingReconciliationService service = new(
            NullLogger<BankingReconciliationService>.Instance,
            Mock.Of<IRepository>(),
            Mock.Of<ILegalSecretProtector>(),
            [],
            [provider],
            new FakeTimeProvider(FixedUtcNow));

        // Act
        bool providerFlag = provider.Return200OkOnWebhook;
        bool serviceFlag = service.ShouldReturn200OkOnWebhook("pagarme");

        // Assert
        Assert.Equal(return200Ok, providerFlag);
        Assert.Equal(return200Ok, serviceFlag);
    }

    [Fact]
    public void PagarMePaymentProvider_ParseWebhookEvent_ChargePaid_ReturnsSettlementEvent()
    {
        // Arrange
        PagarMePaymentProvider provider = CreatePagarMeMock();
        const string payload = """
            {
              "id": "hook_evt_123",
              "type": "charge.paid",
              "created_at": "2026-12-20T14:00:00Z",
              "data": {
                "id": "ch_abc_999",
                "amount": 150075,
                "payment_method": "pix",
                "description": "Parcela 1",
                "paid_at": "2026-12-20T14:05:00Z",
                "customer": {
                  "name": "Cliente Teste",
                  "document": "12345678901"
                }
              }
            }
            """;

        // Act
        Result<ParsedWebhookEvent> result = provider.ParseWebhookEvent(payload);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal("hook_evt_123", result.Data.ExternalEventId);
        Assert.Equal("charge.paid", result.Data.EventType);
        Assert.Equal("ch_abc_999", result.Data.ExternalChargeId);
        Assert.Equal(1500.75m, result.Data.Amount);
        Assert.Equal(PaymentRails.Pix, result.Data.PaymentRail);
        Assert.True(result.Data.IsSettlementEvent);
    }

    // ==================== StoneBankProvider (mock mode & read-only contract) ====================

    [Fact]
    public async Task StoneBankProvider_MockMode_ReturnsDeterministicReadOnlyBalanceAndStatement()
    {
        // Arrange
        FakeTimeProvider clock = new(FixedUtcNow);
        StoneBankProvider provider = CreateStoneMock(clock);
        BankProviderRequestContext context = new(CompanyId: 1, BankAccountId: 7, ExternalAccountId: "stone-acc-1", null, null);
        BankStatementRequest request = new(context, FixedUtcNow.AddDays(-7), FixedUtcNow, null);

        // Act
        Result<BankBalanceSnapshot> balanceResult = await provider.GetBalanceAsync(context);
        Result<BankStatementPage> statementResult = await provider.GetStatementAsync(request);

        // Assert
        Assert.Equal(BankProviders.Stone, provider.ProviderName);
        Assert.True(balanceResult.Success);
        Assert.Equal(14850.75m, balanceResult.Data.Balance);
        Assert.Equal("BRL", balanceResult.Data.Currency);
        Assert.Equal(FixedUtcNow, balanceResult.Data.AsOf);

        Assert.True(statementResult.Success);
        Assert.NotNull(statementResult.Data);
        Assert.Equal(2, statementResult.Data.Entries.Count);
        Assert.Equal(BankTransactionDirections.Credit, statementResult.Data.Entries[0].Direction);
        Assert.Equal(2500.00m, statementResult.Data.Entries[0].Amount);
        Assert.Equal(BankTransactionDirections.Debit, statementResult.Data.Entries[1].Direction);
        Assert.Equal(12.50m, statementResult.Data.Entries[1].Amount);
        Assert.Equal(14850.75m, statementResult.Data.Balance?.Balance);
    }

    [Fact]
    public void IBankProvider_ExposesOnlyReadOnlyOperations_NoOutboundTransferOrPayout()
    {
        // Arrange
        Type interfaceType = typeof(IBankProvider);
        string[] forbiddenTerms = ["transfer", "payout", "send", "withdraw", "debit", "pay", "refund"];

        // Act
        MethodInfo[] methods = interfaceType.GetMethods(BindingFlags.Public | BindingFlags.Instance);
        string[] methodNames = methods.Select(static m => m.Name).ToArray();

        // Assert
        Assert.Contains("GetBalanceAsync", methodNames);
        Assert.Contains("GetStatementAsync", methodNames);
        Assert.DoesNotContain(methodNames, name => forbiddenTerms.Any(term => name.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }

    // ==================== BankingReconciliationService pure helpers ====================

    [Fact]
    public void ScoreCandidate_ExactExternalChargeId_Returns100()
    {
        // Arrange
        ReconciliationScoreInput input = new(
            BankAmount: 999.00m,
            BankOccurredAt: FixedUtcNow,
            BankExternalChargeId: "ch_exact_001",
            BankCounterpartyDocument: null,
            FinancialAmount: 1500.00m,
            FinancialDueDate: new DateOnly(2026, 1, 1),
            FinancialExternalChargeId: " ch_exact_001 ",
            ClientDocument: null);

        // Act
        ReconciliationScoreResult result = BankingReconciliationService.ScoreCandidate(input);

        // Assert
        Assert.Equal(100, result.Score);
        Assert.Equal("exact_external_charge_id", result.Reason);
    }

    [Fact]
    public void ScoreCandidate_ExactAmountWithin3DaysAndMatchingDocument_Returns90()
    {
        // Arrange
        ReconciliationScoreInput input = new(
            BankAmount: 1500.00m,
            BankOccurredAt: FixedUtcNow,
            BankExternalChargeId: null,
            BankCounterpartyDocument: "12.345.678/0001-95",
            FinancialAmount: 1500.00m,
            FinancialDueDate: new DateOnly(2026, 12, 23),
            FinancialExternalChargeId: null,
            ClientDocument: "12345678000195");

        // Act
        ReconciliationScoreResult result = BankingReconciliationService.ScoreCandidate(input);

        // Assert
        Assert.Equal(90, result.Score);
        Assert.Equal("exact_amount_window_document", result.Reason);
    }

    [Fact]
    public void ScoreCandidate_ExactAmountWithin3DaysWithoutDocument_Returns75()
    {
        // Arrange
        ReconciliationScoreInput input = new(
            BankAmount: 1500.00m,
            BankOccurredAt: FixedUtcNow,
            BankExternalChargeId: null,
            BankCounterpartyDocument: null,
            FinancialAmount: 1500.00m,
            FinancialDueDate: new DateOnly(2026, 12, 17),
            FinancialExternalChargeId: null,
            ClientDocument: null);

        // Act
        ReconciliationScoreResult result = BankingReconciliationService.ScoreCandidate(input);

        // Assert
        Assert.Equal(75, result.Score);
        Assert.Equal("exact_amount_window", result.Reason);
    }

    [Theory]
    [InlineData(1450.00, 1500.00, 30)] // within 5% close amount
    [InlineData(800.00, 1500.00, 1)]   // partial payment within ±3d
    [InlineData(1500.00, 1500.00, 10)] // exact amount outside ±3d window
    public void ScoreCandidate_PartialOrCloseAmount_Returns50(decimal bankAmount, decimal financialAmount, int dayOffset)
    {
        // Arrange
        ReconciliationScoreInput input = new(
            BankAmount: bankAmount,
            BankOccurredAt: FixedUtcNow,
            BankExternalChargeId: null,
            BankCounterpartyDocument: null,
            FinancialAmount: financialAmount,
            FinancialDueDate: DateOnly.FromDateTime(FixedUtcNow.UtcDateTime).AddDays(dayOffset),
            FinancialExternalChargeId: null,
            ClientDocument: null);

        // Act
        ReconciliationScoreResult result = BankingReconciliationService.ScoreCandidate(input);

        // Assert
        Assert.Equal(50, result.Score);
        Assert.Equal("partial_or_close_amount", result.Reason);
    }

    [Fact]
    public void ScoreCandidate_UnrelatedTransaction_Returns0()
    {
        // Arrange
        ReconciliationScoreInput input = new(
            BankAmount: 200.00m,
            BankOccurredAt: FixedUtcNow,
            BankExternalChargeId: "ch_other",
            BankCounterpartyDocument: "11122233344",
            FinancialAmount: 1500.00m,
            FinancialDueDate: new DateOnly(2026, 11, 1),
            FinancialExternalChargeId: "ch_expected",
            ClientDocument: "99988877766");

        // Act
        ReconciliationScoreResult result = BankingReconciliationService.ScoreCandidate(input);

        // Assert
        Assert.Equal(0, result.Score);
        Assert.Equal("no_match", result.Reason);
    }

    [Fact]
    public void ValidateAllocationTotals_CentExactMatch_Passes()
    {
        // Arrange
        List<ReconciliationAllocationInput> allocations =
        [
            new() { BankTransactionId = 1, FinancialTransactionId = 10, AllocatedAmount = 1000.00m },
            new() { BankTransactionId = 1, FinancialTransactionId = 11, AllocatedAmount = 495.50m, AdjustmentAmount = 4.50m, AdjustmentReason = AdjustmentReasons.TarifaBancaria }
        ];
        Dictionary<long, decimal> bankAmounts = new() { [1] = 1495.50m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 1000.00m, [11] = 500.00m };

        // Act
        ReconciliationAllocationValidationResult result = BankingReconciliationService.ValidateAllocationTotals(
            allocations,
            bankAmounts,
            financialAmounts);

        // Assert
        Assert.True(result.IsValid);
        Assert.False(result.IsPartial);
        Assert.Equal(1495.50m, result.TotalAllocated);
        Assert.Equal(4.50m, result.TotalAdjustment);
        Assert.Equal(1500.00m, result.EffectiveTotal);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void ValidateAllocationTotals_MismatchWithoutPagamentoParcial_IsRejected()
    {
        // Arrange
        List<ReconciliationAllocationInput> allocations =
        [
            new() { BankTransactionId = 1, FinancialTransactionId = 10, AllocatedAmount = 999.99m }
        ];
        Dictionary<long, decimal> bankAmounts = new() { [1] = 1000.00m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 1000.00m };

        // Act
        ReconciliationAllocationValidationResult result = BankingReconciliationService.ValidateAllocationTotals(
            allocations,
            bankAmounts,
            financialAmounts);

        // Assert
        Assert.False(result.IsValid);
        Assert.False(result.IsPartial);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public void ValidateAllocationTotals_PartialWithPagamentoParcial_Passes()
    {
        // Arrange
        List<ReconciliationAllocationInput> allocations =
        [
            new()
            {
                BankTransactionId = 1,
                FinancialTransactionId = 10,
                AllocatedAmount = 600.00m,
                AdjustmentReason = AdjustmentReasons.PagamentoParcial
            }
        ];
        Dictionary<long, decimal> bankAmounts = new() { [1] = 600.00m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 1000.00m };

        // Act
        ReconciliationAllocationValidationResult result = BankingReconciliationService.ValidateAllocationTotals(
            allocations,
            bankAmounts,
            financialAmounts);

        // Assert
        Assert.True(result.IsValid);
        Assert.True(result.IsPartial);
        Assert.Equal(600.00m, result.TotalAllocated);
        Assert.Null(result.ErrorMessage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10.50)]
    public void ValidateAllocationTotals_ZeroOrNegativeAllocatedAmount_IsRejected(decimal allocatedAmount)
    {
        // Arrange
        List<ReconciliationAllocationInput> allocations =
        [
            new() { BankTransactionId = 1, FinancialTransactionId = 10, AllocatedAmount = allocatedAmount }
        ];
        Dictionary<long, decimal> bankAmounts = new() { [1] = 100.00m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 100.00m };

        // Act
        ReconciliationAllocationValidationResult result = BankingReconciliationService.ValidateAllocationTotals(
            allocations,
            bankAmounts,
            financialAmounts);

        // Assert
        Assert.False(result.IsValid);
        Assert.Equal("allocated_amount deve ser maior que zero.", result.ErrorMessage);
    }

    [Fact]
    public void ValidateAllocationTotals_EmptyOrInvalidReason_IsRejected()
    {
        // Arrange
        Dictionary<long, decimal> bankAmounts = new() { [1] = 100.00m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 100.00m };
        List<ReconciliationAllocationInput> invalidReason =
        [
            new() { BankTransactionId = 1, FinancialTransactionId = 10, AllocatedAmount = 100.00m, AdjustmentReason = "motivo_inexistente" }
        ];

        // Act
        ReconciliationAllocationValidationResult emptyResult = BankingReconciliationService.ValidateAllocationTotals([], bankAmounts, financialAmounts);
        ReconciliationAllocationValidationResult reasonResult = BankingReconciliationService.ValidateAllocationTotals(invalidReason, bankAmounts, financialAmounts);

        // Assert
        Assert.False(emptyResult.IsValid);
        Assert.False(reasonResult.IsValid);
        Assert.Equal("adjustment_reason inválido.", reasonResult.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateAllocationTotals_NonZeroAdjustmentWithoutReason_IsRejected(string? adjustmentReason)
    {
        // Arrange
        Dictionary<long, decimal> bankAmounts = new() { [1] = 95.00m };
        Dictionary<long, decimal> financialAmounts = new() { [10] = 100.00m };
        List<ReconciliationAllocationInput> allocations =
        [
            new()
            {
                BankTransactionId = 1,
                FinancialTransactionId = 10,
                AllocatedAmount = 95.00m,
                AdjustmentAmount = 5.00m,
                AdjustmentReason = adjustmentReason
            }
        ];

        // Act
        ReconciliationAllocationValidationResult result = BankingReconciliationService.ValidateAllocationTotals(
            allocations,
            bankAmounts,
            financialAmounts);

        // Assert
        Assert.False(result.IsValid);
        Assert.Equal("adjustment_reason é obrigatório quando adjustment_amount for diferente de zero.", result.ErrorMessage);
    }

    private sealed class FakeTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
