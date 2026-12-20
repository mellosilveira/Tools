using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Training.Entities;
using UnitTests.Core;

namespace UnitTests.Legal;

public sealed class LegalEntityMaterializationTests
{
    [Fact]
    public void FinancialTransactionEntity_MaterializesDecimalDateTimeOffsetDateOnlyNullableFksAndSoftDelete()
    {
        DateTimeOffset createdAt = new(2026, 12, 10, 14, 0, 0, TimeSpan.Zero);
        DateTime paidAtUtc = new(2026, 12, 12, 9, 30, 0, DateTimeKind.Utc);
        DateTime deletedAtUtc = new(2026, 12, 15, 18, 45, 0, DateTimeKind.Utc);
        DateTime dueDateFromNpgsqlLegacy = new(2026, 12, 20);

        FakeDataReader reader = new(
            ("Id", 101L),
            ("CreationTimestamp", createdAt),
            ("CompanyId", 10L),
            ("IsDeleted", true),
            ("DeletedAt", deletedAtUtc),
            ("ClientId", 25L),
            ("CaseId", DBNull.Value),
            ("FeeAgreementId", 7L),
            ("TransactionType", "receita_honorario"),
            ("Description", "Parcela 1/3"),
            ("Amount", 12345.67m),
            ("DueDate", dueDateFromNpgsqlLegacy),
            ("PaidAt", paidAtUtc),
            ("PaymentMethod", "pix"),
            ("Status", "pago"),
            ("IsReimbursable", false),
            ("ReceiptDocumentId", DBNull.Value),
            ("ReceiptStorageEntryId", 99L),
            ("CreatedByUserId", DBNull.Value));

        FinancialTransactionEntity entity = reader.ConvertTo<FinancialTransactionEntity>();

        Assert.Equal(101L, entity.Id);
        Assert.Equal(createdAt, entity.CreationTimestamp);
        Assert.Equal(10L, entity.CompanyId);
        Assert.True(entity.IsDeleted);
        Assert.Equal(new DateTimeOffset(deletedAtUtc), entity.DeletedAt);
        Assert.Equal(25L, entity.ClientId);
        Assert.Null(entity.CaseId);
        Assert.Equal(7L, entity.FeeAgreementId);
        Assert.Equal("receita_honorario", entity.TransactionType);
        Assert.Equal("Parcela 1/3", entity.Description);
        Assert.Equal(12345.67m, entity.Amount);
        Assert.Equal(new DateOnly(2026, 12, 20), entity.DueDate);
        Assert.Equal(new DateTimeOffset(paidAtUtc), entity.PaidAt);
        Assert.Equal("pix", entity.PaymentMethod);
        Assert.Equal("pago", entity.Status);
        Assert.False(entity.IsReimbursable);
        Assert.Null(entity.ReceiptDocumentId);
        Assert.Equal(99L, entity.ReceiptStorageEntryId);
        Assert.Null(entity.CreatedByUserId);
    }

    [Fact]
    public void TimeEntryEntity_MaterializesDateOnlyFromDateOnlyAndNullableDecimals()
    {
        DateTimeOffset createdAt = new(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);
        DateOnly entryDate = new(2026, 11, 1);

        FakeDataReader reader = new(
            ("Id", 202L),
            ("CreationTimestamp", createdAt),
            ("CompanyId", 10L),
            ("IsDeleted", false),
            ("DeletedAt", DBNull.Value),
            ("CaseId", 33L),
            ("ClientId", DBNull.Value),
            ("UserId", 44L),
            ("FinancialTransactionId", DBNull.Value),
            ("EntryDate", entryDate),
            ("DurationMinutes", 150),
            ("Hours", 2.50m),
            ("Description", "Audiência de instrução"),
            ("IsBillable", true),
            ("HourlyRate", 400.25m),
            ("CalculatedAmount", 1000.63m),
            ("BillingStatus", "nao_faturado"));

        TimeEntryEntity entity = reader.ConvertTo<TimeEntryEntity>();

        Assert.Equal(202L, entity.Id);
        Assert.Equal(createdAt, entity.CreationTimestamp);
        Assert.Equal(10L, entity.CompanyId);
        Assert.False(entity.IsDeleted);
        Assert.Null(entity.DeletedAt);
        Assert.Equal(33L, entity.CaseId);
        Assert.Null(entity.ClientId);
        Assert.Equal(44L, entity.UserId);
        Assert.Null(entity.FinancialTransactionId);
        Assert.Equal(entryDate, entity.EntryDate);
        Assert.Equal(150, entity.DurationMinutes);
        Assert.Equal(2.50m, entity.Hours);
        Assert.Equal("Audiência de instrução", entity.Description);
        Assert.True(entity.IsBillable);
        Assert.Equal(400.25m, entity.HourlyRate);
        Assert.Equal(1000.63m, entity.CalculatedAmount);
        Assert.Equal("nao_faturado", entity.BillingStatus);
    }

    [Fact]
    public void LegalCaseEntity_MaterializesNullableDecimalsAndSoftDeleteFlags()
    {
        DateTimeOffset deletedAt = new(2026, 12, 5, 16, 20, 0, TimeSpan.Zero);

        FakeDataReader reader = new(
            ("Id", 303L),
            ("CompanyId", 10L),
            ("IsDeleted", true),
            ("DeletedAt", deletedAt),
            ("ClientId", 15L),
            ("Title", "Ação Declaratória"),
            ("CaseType", "contencioso"),
            ("CnjNumber", "0001234-56.2026.8.19.0001"),
            ("CaseValue", 250000.99m),
            ("ProvisionedValue", DBNull.Value),
            ("ResponsibleUserId", DBNull.Value),
            ("VisibleInPortal", true));

        LegalCaseEntity entity = reader.ConvertTo<LegalCaseEntity>();

        Assert.Equal(303L, entity.Id);
        Assert.Equal(10L, entity.CompanyId);
        Assert.True(entity.IsDeleted);
        Assert.Equal(deletedAt, entity.DeletedAt);
        Assert.Equal(15L, entity.ClientId);
        Assert.Equal("Ação Declaratória", entity.Title);
        Assert.Equal(250000.99m, entity.CaseValue);
        Assert.Null(entity.ProvisionedValue);
        Assert.Null(entity.ResponsibleUserId);
        Assert.True(entity.VisibleInPortal);
    }

    [Fact]
    public void FeeAgreementEntity_MaterializesNumericFieldsDateOnlyAndNullableFks()
    {
        DateOnly firstDueDate = new(2027, 1, 15);

        FakeDataReader reader = new(
            ("Id", 404L),
            ("CompanyId", 10L),
            ("IsDeleted", false),
            ("DeletedAt", DBNull.Value),
            ("ClientId", 15L),
            ("CaseId", DBNull.Value),
            ("Title", "Contrato Honorários 2027"),
            ("BillingModel", "hibrido"),
            ("TotalValue", 18000.00m),
            ("SuccessFeePercent", 20.50m),
            ("HourlyRate", DBNull.Value),
            ("InstallmentsCount", 6),
            ("FirstDueDate", firstDueDate),
            ("Status", "ativo"),
            ("ContractDocumentId", 88L));

        FeeAgreementEntity entity = reader.ConvertTo<FeeAgreementEntity>();

        Assert.Equal(404L, entity.Id);
        Assert.Equal(10L, entity.CompanyId);
        Assert.False(entity.IsDeleted);
        Assert.Null(entity.DeletedAt);
        Assert.Equal(15L, entity.ClientId);
        Assert.Null(entity.CaseId);
        Assert.Equal("hibrido", entity.BillingModel);
        Assert.Equal(18000.00m, entity.TotalValue);
        Assert.Equal(20.50m, entity.SuccessFeePercent);
        Assert.Null(entity.HourlyRate);
        Assert.Equal(6, entity.InstallmentsCount);
        Assert.Equal(firstDueDate, entity.FirstDueDate);
        Assert.Equal(88L, entity.ContractDocumentId);
    }

    [Fact]
    public void QuestionEntity_MaterializesSharedNullCompanyIdAndNullableExamContestId()
    {
        DateTimeOffset createdAt = new(2026, 10, 10, 12, 0, 0, TimeSpan.Zero);

        FakeDataReader reader = new(
            ("Id", 505L),
            ("CreationTimestamp", createdAt),
            ("CompanyId", DBNull.Value),
            ("ExamContestId", DBNull.Value),
            ("Banca", "CESPE"),
            ("Year", 2024),
            ("Subject", "Direito Constitucional"),
            ("QuestionType", "objetiva"),
            ("Statement", "Julgue o item a seguir."),
            ("Difficulty", "difícil"),
            ("IsActive", true));

        QuestionEntity entity = reader.ConvertTo<QuestionEntity>();

        Assert.Equal(505L, entity.Id);
        Assert.Equal(createdAt, entity.CreationTimestamp);
        Assert.Null(entity.CompanyId);
        Assert.Null(entity.ExamContestId);
        Assert.Equal("CESPE", entity.Banca);
        Assert.Equal(2024, entity.Year);
        Assert.Equal("Direito Constitucional", entity.Subject);
        Assert.Equal("objetiva", entity.QuestionType);
        Assert.Equal("Julgue o item a seguir.", entity.Statement);
        Assert.Equal("difícil", entity.Difficulty);
        Assert.True(entity.IsActive);
    }
}
