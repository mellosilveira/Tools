using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Finance.Services;
using MelloSilveiraTools.Legal.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using System.Reflection;

namespace UnitTests.Legal;

public sealed class LegalFinanceAndSecurityTests
{
    private static LegalFinanceService CreateFinanceService(
        Mock<IRepository>? repoMock = null,
        long? companyId = 10,
        long? userId = 1,
        FakeTimeProvider? timeProvider = null)
    {
        Mock<IRepository> repository = repoMock ?? new Mock<IRepository>();
        Mock<ICurrentUserProvider> currentUser = new();
        currentUser.Setup(u => u.GetCurrentCompanyId()).Returns(companyId);
        currentUser.Setup(u => u.GetCurrentUserId()).Returns(userId);
        FakeTimeProvider clock = timeProvider ?? new FakeTimeProvider(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        return new LegalFinanceService(NullLogger<LegalFinanceService>.Instance, repository.Object, currentUser.Object, clock);
    }

    private static List<(decimal Amount, DateOnly DueDate, string Label)> InvokeBuildInstallmentSchedule(
        string billingModel,
        decimal totalValue,
        int count,
        DateOnly firstDueDate)
    {
        MethodInfo? method = typeof(LegalFinanceService).GetMethod(
            "BuildInstallmentSchedule",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        object? raw = method.Invoke(null, [billingModel, totalValue, count, firstDueDate]);
        Assert.NotNull(raw);
        return (List<(decimal Amount, DateOnly DueDate, string Label)>)raw;
    }

    private static decimal InvokeRoundMoney(decimal value)
    {
        MethodInfo? method = typeof(LegalFinanceService).GetMethod(
            "RoundMoney",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return (decimal)method.Invoke(null, [value])!;
    }

    private static decimal InvokeCalculateEntryAmount(
        long id,
        long companyId,
        long? clientId,
        long caseId,
        int durationMinutes,
        decimal hours,
        decimal? hourlyRate,
        decimal? calculatedAmount)
    {
        Type? rowType = typeof(LegalFinanceService).GetNestedType("BillableTimeEntryRow", BindingFlags.NonPublic);
        Assert.NotNull(rowType);
        object row = Activator.CreateInstance(
            rowType,
            id,
            companyId,
            clientId,
            "Cliente",
            caseId,
            "Caso",
            durationMinutes,
            hours,
            hourlyRate,
            calculatedAmount,
            true,
            "nao_faturado",
            null,
            false)!;

        MethodInfo? method = typeof(LegalFinanceService).GetMethod(
            "CalculateEntryAmount",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return (decimal)method.Invoke(null, [row])!;
    }

    private static string InvokeEscapeCsv(string value)
    {
        MethodInfo? method = typeof(LegalFinanceService).GetMethod(
            "EscapeCsv",
            BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        return (string)method.Invoke(null, [value])!;
    }

    // ==================== BillTimeEntriesAsync Validations & Rounding ====================

    [Fact]
    public async Task BillTimeEntriesAsync_EmptyOrInvalidIdsOrInvalidPaymentMethod_ReturnsBadRequestWithoutTransaction()
    {
        // Arrange
        Mock<IRepository> repoMock = new();
        LegalFinanceService service = CreateFinanceService(repoMock);

        // Act
        Result<BillTimeEntriesResponse> empty = await service.BillTimeEntriesAsync(new BillTimeEntriesRequest { TimeEntryIds = [] });
        Result<BillTimeEntriesResponse> nonPositive = await service.BillTimeEntriesAsync(new BillTimeEntriesRequest { TimeEntryIds = [0, -5] });
        Result<BillTimeEntriesResponse> badMethod = await service.BillTimeEntriesAsync(new BillTimeEntriesRequest { TimeEntryIds = [1], PaymentMethod = "crypto" });

        // Assert
        Assert.Equal(StatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(StatusCode.BadRequest, nonPositive.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badMethod.StatusCode);
        repoMock.Verify(
            r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<Result<BillTimeEntriesResponse>>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(1.005, 1.01)]
    [InlineData(1.015, 1.02)]
    [InlineData(2.345, 2.35)]
    [InlineData(10.004, 10.00)]
    [InlineData(-1.005, -1.01)]
    public void LegalFinanceService_RoundMoney_UsesAwayFromZero(decimal input, decimal expected)
    {
        // Act
        decimal rounded = InvokeRoundMoney(input);

        // Assert
        Assert.Equal(expected, rounded);
    }

    [Fact]
    public void LegalFinanceService_CalculateEntryAmount_UsesExplicitAmountOrHoursOrDurationWithExactRounding()
    {
        // Act
        decimal explicitAmount = InvokeCalculateEntryAmount(1, 10, 100, 1, 60, 1m, 300m, 450.555m);
        decimal fromHours = InvokeCalculateEntryAmount(2, 10, 100, 1, 0, 1.5m, 333.33m, null);
        decimal fromMinutes = InvokeCalculateEntryAmount(3, 10, 100, 1, 45, 0m, 200.01m, null);

        // Assert
        Assert.Equal(450.56m, explicitAmount);
        Assert.Equal(500.00m, fromHours);   // 1.5 * 333.33 = 499.995 => 500.00 (AwayFromZero)
        Assert.Equal(150.01m, fromMinutes); // 0.75 * 200.01 = 150.0075 => 150.01
    }

    // ==================== CreateAgreementWithInstallmentsAsync ====================

    [Fact]
    public async Task CreateAgreementWithInstallmentsAsync_ValidatesRequiredFieldsBeforeTransaction()
    {
        // Arrange
        Mock<IRepository> repoMock = new();
        LegalFinanceService noCompany = CreateFinanceService(repoMock, companyId: null);
        LegalFinanceService service = CreateFinanceService(repoMock, companyId: 10);

        // Act
        Result<CreateAgreementWithInstallmentsResponse> missingCompany = await noCompany.CreateAgreementWithInstallmentsAsync(
            new CreateAgreementWithInstallmentsRequest { ClientId = 1, Title = "Contrato", TotalValue = 100m });
        Result<CreateAgreementWithInstallmentsResponse> badClient = await service.CreateAgreementWithInstallmentsAsync(
            new CreateAgreementWithInstallmentsRequest { ClientId = 0, Title = "Contrato", TotalValue = 100m });
        Result<CreateAgreementWithInstallmentsResponse> blankTitle = await service.CreateAgreementWithInstallmentsAsync(
            new CreateAgreementWithInstallmentsRequest { ClientId = 1, Title = "   ", TotalValue = 100m });
        Result<CreateAgreementWithInstallmentsResponse> negativeValue = await service.CreateAgreementWithInstallmentsAsync(
            new CreateAgreementWithInstallmentsRequest { ClientId = 1, Title = "Contrato", TotalValue = -0.01m });
        Result<CreateAgreementWithInstallmentsResponse> badModel = await service.CreateAgreementWithInstallmentsAsync(
            new CreateAgreementWithInstallmentsRequest { ClientId = 1, Title = "Contrato", TotalValue = 100m, BillingModel = "invalido" });

        // Assert
        Assert.Equal(StatusCode.BadRequest, missingCompany.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badClient.StatusCode);
        Assert.Equal(StatusCode.BadRequest, blankTitle.StatusCode);
        Assert.Equal(StatusCode.BadRequest, negativeValue.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badModel.StatusCode);
        repoMock.Verify(
            r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<CreateAgreementWithInstallmentsResponse>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(100.00, 3, 33.33, 33.34)]
    [InlineData(1000.00, 3, 333.33, 333.34)]
    [InlineData(1000.00, 6, 166.67, 166.65)]
    [InlineData(500.00, 1, 500.00, 500.00)]
    public void BuildInstallmentSchedule_FixoParcelado_SumEqualsExactContractTotalOnTheCent(
        decimal totalValue,
        int count,
        decimal expectedRegular,
        decimal expectedLast)
    {
        // Arrange
        DateOnly firstDue = new(2026, 1, 15);

        // Act
        List<(decimal Amount, DateOnly DueDate, string Label)> schedule = InvokeBuildInstallmentSchedule(
            "fixo_parcelado",
            totalValue,
            count,
            firstDue);

        // Assert
        Assert.Equal(count, schedule.Count);
        Assert.Equal(totalValue, schedule.Sum(static s => s.Amount));
        if (count > 1)
        {
            Assert.Equal(expectedRegular, schedule[0].Amount);
            Assert.Equal(expectedLast, schedule[^1].Amount);
            Assert.Equal(firstDue.AddMonths(count - 1), schedule[^1].DueDate);
            Assert.Equal($"{count}/{count}", schedule[^1].Label);
        }
        else
        {
            Assert.Equal(expectedLast, schedule[0].Amount);
            Assert.Equal("parcela única", schedule[0].Label);
        }
    }

    [Fact]
    public void BuildInstallmentSchedule_PartidoMensal_RepeatsMonthlyRetainerAndSumsExactly()
    {
        // Arrange
        DateOnly firstDue = new(2026, 2, 10);

        // Act
        List<(decimal Amount, DateOnly DueDate, string Label)> schedule = InvokeBuildInstallmentSchedule(
            "partido_mensal",
            2500.00m,
            12,
            firstDue);

        // Assert
        Assert.Equal(12, schedule.Count);
        Assert.All(schedule, static item => Assert.Equal(2500.00m, item.Amount));
        Assert.Equal(30000.00m, schedule.Sum(static s => s.Amount));
        Assert.Equal(new DateOnly(2027, 1, 10), schedule[^1].DueDate);
    }

    // ==================== SettleTransactionAsync Validations ====================

    [Fact]
    public async Task SettleTransactionAsync_ValidatesIdPaidAmountAndPaymentMethodBeforeTransaction()
    {
        // Arrange
        Mock<IRepository> repoMock = new();
        LegalFinanceService service = CreateFinanceService(repoMock);

        // Act
        Result<SettleTransactionResponse> badId = await service.SettleTransactionAsync(0, new SettleTransactionRequest());
        Result<SettleTransactionResponse> badAmount = await service.SettleTransactionAsync(10, new SettleTransactionRequest { PaidAmount = 0m });
        Result<SettleTransactionResponse> negativeAmount = await service.SettleTransactionAsync(10, new SettleTransactionRequest { PaidAmount = -15m });
        Result<SettleTransactionResponse> badMethod = await service.SettleTransactionAsync(10, new SettleTransactionRequest { PaymentMethod = "cheque" });

        // Assert
        Assert.Equal(StatusCode.BadRequest, badId.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badAmount.StatusCode);
        Assert.Equal(StatusCode.BadRequest, negativeAmount.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badMethod.StatusCode);
        repoMock.Verify(
            r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<Result<SettleTransactionResponse>>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ==================== DocumentDownloadTokenService ====================

    [Fact]
    public void DocumentDownloadTokenService_ValidToken_VerifiesExactPayload()
    {
        // Arrange
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        DocumentDownloadTokenService service = new(clock, "signing-key-unit-test", tokenTtlSeconds: 120);

        // Act
        (string token, DateTimeOffset expiresAt) = service.CreateToken(companyId: 10, documentId: 55, userId: 7);
        bool valid = service.TryValidateToken(token, out DocumentDownloadTokenPayload payload);

        // Assert
        Assert.True(valid);
        Assert.Equal(10L, payload.CompanyId);
        Assert.Equal(55L, payload.DocumentId);
        Assert.Equal(7L, payload.UserId);
        Assert.Equal(expiresAt.ToUnixTimeSeconds(), payload.ExpiresAtUtc.ToUnixTimeSeconds());
    }

    [Fact]
    public void DocumentDownloadTokenService_TamperedSignatureOrPayloadOrWrongKey_IsRejected()
    {
        // Arrange
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        DocumentDownloadTokenService service = new(clock, "signing-key-alpha", tokenTtlSeconds: 300);
        DocumentDownloadTokenService otherKeyService = new(clock, "signing-key-beta", tokenTtlSeconds: 300);
        (string token, _) = service.CreateToken(companyId: 10, documentId: 55, userId: 7);

        string[] parts = token.Split('.');
        string tamperedSignature = $"{parts[0]}.{parts[1][..^1]}{(parts[1][^1] == 'A' ? 'B' : 'A')}";

        // Forge payload changing companyId=99 and documentId=88 while keeping original signature
        string forgedRaw = $"99.88.7.{clock.GetUtcNow().AddMinutes(5).ToUnixTimeSeconds()}";
        string forgedBase64Url = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(forgedRaw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        string tamperedPayload = $"{forgedBase64Url}.{parts[1]}";

        // Act & Assert
        Assert.False(service.TryValidateToken(tamperedSignature, out _));
        Assert.False(service.TryValidateToken(tamperedPayload, out _));
        Assert.False(otherKeyService.TryValidateToken(token, out _));
        Assert.False(service.TryValidateToken(null, out _));
        Assert.False(service.TryValidateToken("malformed-token", out _));
    }

    [Fact]
    public void DocumentDownloadTokenService_ExpiredToken_IsRejectedUsingTimeProvider()
    {
        // Arrange
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        DocumentDownloadTokenService service = new(clock, "expiry-signing-key", tokenTtlSeconds: 60);
        (string token, _) = service.CreateToken(companyId: 10, documentId: 55, userId: 7);

        // Act
        clock.Advance(TimeSpan.FromSeconds(61));
        bool valid = service.TryValidateToken(token, out _);

        // Assert
        Assert.False(valid);
    }

    [Fact]
    public void DocumentDownloadTokenService_ScopeMismatch_DoesNotMatchDifferentCompanyOrDocument()
    {
        // Arrange
        FakeTimeProvider clock = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        DocumentDownloadTokenService service = new(clock, "scope-signing-key", tokenTtlSeconds: 300);
        (string token, _) = service.CreateToken(companyId: 10, documentId: 55, userId: 7);

        // Act
        bool valid = service.TryValidateToken(token, out DocumentDownloadTokenPayload payload);

        // Assert
        Assert.True(valid);
        Assert.NotEqual(11L, payload.CompanyId);
        Assert.NotEqual(56L, payload.DocumentId);
    }

    // ==================== CSV Export Escaping ====================

    [Fact]
    public void LegalFinanceService_EscapeCsv_EscapesQuotesCommasAndSemicolons()
    {
        // Act
        string quoted = InvokeEscapeCsv("Honorários \"VIP\", parcela; 1/3");

        // Assert
        Assert.Equal("\"Honorários \"\"VIP\"\", parcela; 1/3\"", quoted);
    }

    [Theory]
    [InlineData("=CMD|' /C calc'!A0")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1:A2)")]
    public void LegalFinanceService_EscapeCsv_NeutralizesFormulaInjection(string dangerousValue)
    {
        // Act
        string escaped = InvokeEscapeCsv(dangerousValue);

        // Assert
        // RFC-4180 quotes alone do NOT stop Excel/LibreOffice from executing leading =, +, -, @ formulas.
        Assert.False(
            escaped.Length > 1 && escaped[0] == '"' && dangerousValue[0] == escaped[1],
            $"CSV cell value '{escaped}' is vulnerable to spreadsheet formula injection.");
    }

    private sealed class FakeTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
