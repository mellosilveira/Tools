using MelloSilveiraTools.Core.Caching;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Integrations;
using MelloSilveiraTools.Legal.Integrations.Access;
using MelloSilveiraTools.Legal.Integrations.Ai;
using MelloSilveiraTools.Legal.Integrations.Bcb;
using MelloSilveiraTools.Legal.Integrations.BrasilApi;
using MelloSilveiraTools.Legal.Integrations.Datajud;
using MelloSilveiraTools.Legal.Integrations.Djen;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Polly;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace UnitTests.Legal;

public sealed class LegalIntegrationsServicesTests
{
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

    private static IHttpClientFactory CreateStubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> handler)
    {
        StubHttpMessageHandler messageHandler = new(handler);
        HttpClient client = new(messageHandler);
        Mock<IHttpClientFactory> factoryMock = new();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(client);
        return factoryMock.Object;
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(IEnumerable<T> items)
    {
        foreach (T item in items)
        {
            yield return item;
        }

        await Task.CompletedTask;
    }

    // ==================== LegalSecretProtector ====================

    [Fact]
    public void LegalSecretProtector_EncryptAndDecrypt_RoundTripsPlaintext()
    {
        // Arrange
        LegalSecretProtector protector = new("super-secret-master-key-2026");
        const string plaintext = "sk-live-legal-byok-secret-1234";

        // Act
        string encrypted = protector.Encrypt(plaintext);
        string decrypted = protector.Decrypt(encrypted);

        // Assert
        Assert.NotEqual(plaintext, encrypted);
        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void LegalSecretProtector_DecryptWithWrongKey_ThrowsCryptographicException()
    {
        // Arrange
        LegalSecretProtector encryptor = new("master-key-alpha");
        LegalSecretProtector decryptor = new("master-key-beta");
        string encrypted = encryptor.Encrypt("tenant-secret-api-key");

        // Act & Assert
        Assert.ThrowsAny<CryptographicException>(() => decryptor.Decrypt(encrypted));
    }

    [Fact]
    public void LegalSecretProtector_EncryptSamePlaintextTwice_UsesRandomNonces()
    {
        // Arrange
        LegalSecretProtector protector = new("nonce-test-master-key");
        const string plaintext = "identical-secret";

        // Act
        string first = protector.Encrypt(plaintext);
        string second = protector.Encrypt(plaintext);

        // Assert
        Assert.NotEqual(first, second);
        byte[] firstNonce = Convert.FromBase64String(first)[..12];
        byte[] secondNonce = Convert.FromBase64String(second)[..12];
        Assert.False(firstNonce.AsSpan().SequenceEqual(secondNonce));
    }

    [Fact]
    public void LegalSecretProtector_MissingMasterKey_ThrowsInvalidOperationException()
    {
        // Arrange
        LegalSecretProtector protector = new("   ");

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => protector.Encrypt("secret"));
        Assert.Throws<InvalidOperationException>(() => protector.Decrypt("AAAA"));
    }

    // ==================== AiGatewayService ====================

    [Fact]
    public async Task AiGatewayService_MockMode_TestConnectionAndExecuteTaskSucceedAndWriteAuditLog()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<AuditLogEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(99L);

        LegalSecretProtector protector = new("ai-test-master-key");
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ => throw new InvalidOperationException("HTTP should not be called in mock mode."));
        LegalIntegrationsSettings settings = new() { UseMockIntegrations = true };
        AiGatewayService service = new(
            NullLogger<AiGatewayService>.Instance,
            repoMock.Object,
            protector,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            settings);

        // Act
        Result<AiConnectionTestResponse> connResult = await service.TestConnectionAsync(companyId: 7);
        Result<AiTaskResponse> taskResult = await service.ExecuteTaskAsync(
            new AiTaskRequest { TaskType = AiGatewayConstants.TaskSimplifyText, Text = "Prazo fatal para réplica em 15 dias úteis." },
            companyId: 7,
            actorUserId: 42);

        // Assert
        Assert.True(connResult.Success);
        Assert.NotNull(connResult.Data);
        Assert.Equal("mock", connResult.Data.Provider);
        Assert.Equal("OK", connResult.Data.Reply);

        Assert.True(taskResult.Success);
        Assert.NotNull(taskResult.Data);
        Assert.Equal("mock", taskResult.Data.Provider);
        Assert.True(taskResult.Data.Masked);
        Assert.Contains("Versão simplificada", taskResult.Data.Text, StringComparison.Ordinal);
        repoMock.Verify(r => r.InsertAsync(It.Is<AuditLogEntity>(a => a.Action == "uso_ia" && a.CompanyId == 7 && a.UserId == 42), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AiGatewayService_LiveMode_DecryptsByokKeyAndMasksPiiBeforeSending()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        LegalSecretProtector protector = new("byok-master-key");
        string encryptedKey = protector.Encrypt("sk-tenant-secret-9999");

        AiProviderConfigEntity config = new()
        {
            Id = 5,
            CompanyId = 10,
            Provider = AiGatewayConstants.ProviderOpenAi,
            ModelName = "gpt-4o-mini",
            ApiKeyEncrypted = encryptedKey,
            ApiKeyLast4 = "9999",
            MaxAllowedConfidentiality = "confidencial",
            MaskPiiBeforeSend = true,
            Active = true
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(
                It.Is<AiProviderConfigFilter>(f => f.CompanyId == 10 && f.Active == true),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(config);
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<AuditLogEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(101L);

        string? capturedAuth = null;
        string? capturedBody = null;
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(req =>
        {
            capturedAuth = req.Headers.Authorization?.ToString();
            capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
            const string json = """{"choices":[{"message":{"role":"assistant","content":"{\"risks\":[],\"missing_clauses\":[],\"suggestions\":[\"OK\"]}"}}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        LegalIntegrationsSettings settings = new()
        {
            UseMockIntegrations = false,
            OpenAiBaseUrl = "https://stub-openai.local/v1"
        };
        AiGatewayService service = new(
            NullLogger<AiGatewayService>.Instance,
            repoMock.Object,
            protector,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            settings);

        // Act
        Result<AiTaskResponse> result = await service.ExecuteTaskAsync(
            new AiTaskRequest
            {
                TaskType = AiGatewayConstants.TaskMinutaReview,
                ConfidentialityLevel = "interno",
                Content = "Partes: CPF 123.456.789-00, CNPJ 12.345.678/0001-99, email cliente@exemplo.com.br."
            },
            companyId: 10,
            actorUserId: 1);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.True(result.Data.Masked);
        Assert.Equal("Bearer sk-tenant-secret-9999", capturedAuth);
        Assert.NotNull(capturedBody);
        Assert.DoesNotContain("123.456.789-00", capturedBody, StringComparison.Ordinal);
        Assert.DoesNotContain("12.345.678/0001-99", capturedBody, StringComparison.Ordinal);
        Assert.DoesNotContain("cliente@exemplo.com.br", capturedBody, StringComparison.Ordinal);
        Assert.Contains("[CPF_1]", capturedBody, StringComparison.Ordinal);
        Assert.Contains("[CNPJ_1]", capturedBody, StringComparison.Ordinal);
        Assert.Contains("[EMAIL_1]", capturedBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AiGatewayService_ConfidentialityGuard_BlocksRestrictedContentAboveTenantLimit()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        LegalSecretProtector protector = new("guard-master-key");
        AiProviderConfigEntity config = new()
        {
            Id = 8,
            CompanyId = 10,
            Provider = AiGatewayConstants.ProviderOpenAi,
            ModelName = "gpt-4o-mini",
            ApiKeyEncrypted = protector.Encrypt("sk-guard-1234"),
            MaxAllowedConfidentiality = "interno",
            MaskPiiBeforeSend = true,
            Active = true
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(
                It.IsAny<AiProviderConfigFilter>(),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(config);

        bool httpCalled = false;
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ =>
        {
            httpCalled = true;
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        AiGatewayService service = new(
            NullLogger<AiGatewayService>.Instance,
            repoMock.Object,
            protector,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = false });

        // Act
        Result<AiTaskResponse> result = await service.ExecuteTaskAsync(
            new AiTaskRequest
            {
                TaskType = AiGatewayConstants.TaskMinutaReview,
                ConfidentialityLevel = "restrito",
                Content = "Cláusula sob segredo de justiça."
            },
            companyId: 10,
            actorUserId: 1);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(StatusCode.Forbidden, result.StatusCode);
        Assert.False(httpCalled);
    }

    // ==================== BcbIndicesService ====================

    [Theory]
    [InlineData("ipca", 0.40, 4)]
    [InlineData("igpm", 0.50, 4)]
    [InlineData("selic", 0.04, 4)]
    [InlineData("cdi", 0.038, 4)]
    public async Task BcbIndicesService_MockMode_ReturnsSupportedSeries(string indexKey, decimal expectedRate, int expectedCount)
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        InMemorySingleLevelCache cache = new();
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ => throw new InvalidOperationException("HTTP not expected in mock mode."));
        BcbIndicesService service = new(
            NullLogger<BcbIndicesService>.Instance,
            cache,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        Result<IReadOnlyList<BcbSeriesEntry>> result = await service.GetSeriesAsync(
            indexKey,
            new DateOnly(2026, 1, 1),
            new DateOnly(2026, 4, 15));

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(expectedCount, result.Data.Count);
        Assert.All(result.Data, entry => Assert.Equal(expectedRate, entry.Value));
    }

    [Fact]
    public async Task BcbIndicesService_CacheHitWithinTtl_ReusesCachedInstanceAndRefreshesAfterExpiry()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        InMemorySingleLevelCache cache = new();
        int httpCalls = 0;
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ =>
        {
            httpCalls++;
            string json = $$"""[{"data":"01/01/2026","valor":"{{httpCalls}}.00"}]""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        LegalIntegrationsSettings settings = new()
        {
            UseMockIntegrations = false,
            BcbBaseUrl = "https://stub-bcb.local/dados/serie",
            BcbCacheTtlMinutes = 30
        };
        BcbIndicesService service = new(
            NullLogger<BcbIndicesService>.Instance,
            cache,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            settings);

        DateOnly start = new(2026, 1, 1);
        DateOnly end = new(2026, 1, 31);

        // Act
        Result<IReadOnlyList<BcbSeriesEntry>> first = await service.GetSeriesAsync("ipca", start, end);
        timeProvider.Advance(TimeSpan.FromMinutes(29));
        Result<IReadOnlyList<BcbSeriesEntry>> cached = await service.GetSeriesAsync("ipca", start, end);
        timeProvider.Advance(TimeSpan.FromMinutes(2));
        Result<IReadOnlyList<BcbSeriesEntry>> refreshed = await service.GetSeriesAsync("ipca", start, end);

        // Assert
        Assert.True(first.Success);
        Assert.True(cached.Success);
        Assert.True(refreshed.Success);
        Assert.Equal(2, httpCalls);
        Assert.Same(first.Data, cached.Data);
        Assert.NotSame(first.Data, refreshed.Data);
        Assert.Equal(2.00m, refreshed.Data![0].Value);
    }

    [Fact]
    public async Task BcbIndicesService_CalculateMonetaryCorrection_ComputesExactCompoundedAmountAndInterest()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        InMemorySingleLevelCache cache = new();
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ =>
        {
            const string json = """[{"data":"01/01/2026","valor":"1.00"},{"data":"01/02/2026","valor":"2.00"}]""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        LegalIntegrationsSettings settings = new()
        {
            UseMockIntegrations = false,
            BcbBaseUrl = "https://stub-bcb.local/dados/serie"
        };
        BcbIndicesService service = new(
            NullLogger<BcbIndicesService>.Instance,
            cache,
            httpFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            settings);

        BcbCorrectionRequest request = new()
        {
            Index = "ipca",
            OriginalValue = 1000.00m,
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 3, 2), // 60 days => 2.00 months
            MonthlyInterestPercent = 1.00m
        };

        // Act
        Result<BcbCorrectionResponse> result = await service.CalculateMonetaryCorrectionAsync(request);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.Equal(1.03020000m, result.Data.Factor);
        Assert.Equal(30.20m, result.Data.Correction);
        Assert.Equal(3.02m, result.Data.CorrectionPercent);
        Assert.Equal(2.00m, result.Data.InterestMonths);
        Assert.Equal(20.00m, result.Data.Interest);
        Assert.Equal(1050.20m, result.Data.Total);
    }

    // ==================== BrasilApiService ====================

    [Fact]
    public async Task BrasilApiService_MockMode_CoversCnpjCepBanksHolidaysAndStateLookups()
    {
        // Arrange
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(_ => throw new InvalidOperationException("HTTP not expected in mock mode."));
        BrasilApiService service = new(
            NullLogger<BrasilApiService>.Instance,
            httpFactory,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        Result<BrasilApiCnpjResponse> cnpj = await service.LookupCnpjAsync("12.345.678/0001-99");
        Result<BrasilApiCepResponse> cep = await service.LookupCepAsync("01001-000");
        Result<IReadOnlyList<BrasilApiBankResponse>> banks = await service.GetBanksAsync();
        Result<IReadOnlyList<BrasilApiHolidayResponse>> holidays = await service.GetHolidaysAsync(2026);
        Result<BrasilApiStateResponse> state = await service.LookupStateAsync("rj");

        // Assert
        Assert.True(cnpj.Success);
        Assert.Equal("12345678000199", cnpj.Data!.Cnpj);
        Assert.True(cep.Success);
        Assert.Equal("01001000", cep.Data!.ZipCode);
        Assert.True(banks.Success);
        Assert.Equal(2, banks.Data!.Count);
        Assert.True(holidays.Success);
        Assert.Equal(4, holidays.Data!.Count);
        Assert.True(state.Success);
        Assert.Equal("RJ", state.Data!.Sigla);
        Assert.Equal("Rio de Janeiro", state.Data.Nome);
    }

    [Fact]
    public async Task BrasilApiService_LiveModeWithStubHandler_ParsesCnpjJsonAndValidatesInputs()
    {
        // Arrange
        IHttpClientFactory httpFactory = CreateStubHttpClientFactory(req =>
        {
            Assert.Contains("/cnpj/v1/12345678000199", req.RequestUri!.PathAndQuery, StringComparison.Ordinal);
            const string json = """
                {
                  "cnpj": "12345678000199",
                  "razao_social": "Mello Silveira Advogados",
                  "nome_fantasia": "MS Legal",
                  "situacao_cadastral": 2,
                  "email": "contato@ms.adv.br",
                  "ddd_telefone_1": "21999990000",
                  "cep": "20040002",
                  "logradouro": "Av. Rio Branco",
                  "numero": "100",
                  "complemento": "Sala 501",
                  "bairro": "Centro",
                  "municipio": "Rio de Janeiro",
                  "uf": "RJ",
                  "qsa": [{"nome_socio": "Ana Silva", "qualificacao_socio": "Sócia"}]
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        });

        BrasilApiService service = new(
            NullLogger<BrasilApiService>.Instance,
            httpFactory,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings
            {
                UseMockIntegrations = false,
                BrasilApiBaseUrl = "https://stub-brasilapi.local/api"
            });

        // Act
        Result<BrasilApiCnpjResponse> badCnpj = await service.LookupCnpjAsync("123");
        Result<BrasilApiCnpjResponse> okCnpj = await service.LookupCnpjAsync("12.345.678/0001-99");

        // Assert
        Assert.False(badCnpj.Success);
        Assert.Equal(StatusCode.BadRequest, badCnpj.StatusCode);
        Assert.True(okCnpj.Success);
        Assert.Equal("Ativa", okCnpj.Data!.SituacaoCadastral);
        Assert.Equal("100 - Sala 501", okCnpj.Data.AddressNumber);
        Assert.Single(okCnpj.Data.Partners, "Ana Silva (Sócia)");
    }

    // ==================== DatajudService ====================

    [Theory]
    [InlineData("0000001-00.2026.8.26.0001", "tjsp", "TJSP")]
    [InlineData("0000001-00.2026.8.19.0001", "tjrj", "TJRJ")]
    [InlineData("0000001-00.2026.4.02.5101", "trf2", "TRF2")]
    [InlineData("0000001-00.2026.5.01.0001", "trt1", "TRT1")]
    [InlineData("0000001-00.2026.5.00.0000", "tst", "TST")]
    [InlineData("0000001-00.2026.3.00.0001", "stj", "STJ")]
    [InlineData("0000001-00.2026.1.00.0001", "stf", "STF")]
    [InlineData("0000001-00.2026.6.00.0001", "tse", "TSE")]
    [InlineData("0000001-00.2026.7.00.0001", "stm", "STM")]
    public void DatajudService_ResolveTribunal_ParsesCnjAliasesAccurately(string cnj, string expectedAlias, string expectedLabel)
    {
        // Arrange
        DatajudService service = new(
            NullLogger<DatajudService>.Instance,
            Mock.Of<IRepository>(),
            new LegalSecretProtector("datajud-key"),
            CreateStubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)),
            TimeProvider.System,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        DatajudTribunalResolution? resolved = service.ResolveTribunal(cnj);

        // Assert
        Assert.NotNull(resolved);
        Assert.Equal(expectedAlias, resolved.Value.Alias);
        Assert.Equal(expectedLabel, resolved.Value.Label);
    }

    [Fact]
    public async Task DatajudService_MockModeAndLiveElasticSearchStub_ReturnNormalizedMovements()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        DatajudService mockService = new(
            NullLogger<DatajudService>.Instance,
            Mock.Of<IRepository>(),
            new LegalSecretProtector("datajud-key"),
            CreateStubHttpClientFactory(_ => throw new InvalidOperationException("HTTP not expected in mock mode.")),
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        string? capturedAuth = null;
        string? capturedUrl = null;
        IHttpClientFactory liveFactory = CreateStubHttpClientFactory(req =>
        {
            capturedUrl = req.RequestUri!.ToString();
            capturedAuth = req.Headers.GetValues("Authorization").Single();
            const string elasticJson = """
                {
                  "hits": {
                    "hits": [{
                      "_source": {
                        "tribunal": "TJRJ",
                        "classe": { "nome": "Ação de Cobrança" },
                        "orgaoJulgador": { "nome": "2ª Vara Cível" },
                        "assuntos": [{ "nome": "Contratos" }],
                        "dataAjuizamento": "2026-01-10",
                        "grau": "G1",
                        "dataHoraUltimaAtualizacao": "2026-12-19T10:00:00Z",
                        "movimentos": [
                          { "codigo": 26, "nome": "Distribuição", "dataHora": "2026-01-10T09:00:00Z" },
                          { "codigo": 51, "nome": "Conclusão", "dataHora": "2026-12-18T14:00:00Z", "complementosTabelados": [{ "descricao": "Para sentença" }] }
                        ]
                      }
                    }]
                  }
                }
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(elasticJson, Encoding.UTF8, "application/json")
            };
        });

        DatajudService liveService = new(
            NullLogger<DatajudService>.Instance,
            Mock.Of<IRepository>(),
            new LegalSecretProtector("datajud-key"),
            liveFactory,
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings
            {
                UseMockIntegrations = false,
                DatajudBaseUrl = "https://stub-datajud.local",
                FallbackDatajudApiKey = "fallback-dj-key"
            });

        // Act
        Result<DatajudQueryResponse> mockResult = await mockService.QueryByCnjAsync(new DatajudQueryRequest { CnjNumber = "0000001-00.2026.8.26.0001" });
        Result<DatajudQueryResponse> liveResult = await liveService.QueryByCnjAsync(new DatajudQueryRequest { CnjNumber = "0000001-00.2026.8.19.0001" });

        // Assert
        Assert.True(mockResult.Success);
        Assert.Equal("api_publica_tjsp", mockResult.Data!.Alias);
        Assert.Equal(2, mockResult.Data.Movements.Count);

        Assert.True(liveResult.Success);
        Assert.Equal("APIKey fallback-dj-key", capturedAuth);
        Assert.Equal("https://stub-datajud.local/api_publica_tjrj/_search", capturedUrl);
        Assert.Equal("TJRJ", liveResult.Data!.Tribunal);
        Assert.Equal("Conclusão", liveResult.Data.Movements[0].Name);
        Assert.Equal("Para sentença", liveResult.Data.Movements[0].Complements);
    }

    // ==================== DjenSyncService ====================

    [Fact]
    public async Task DjenSyncService_MockMode_DeduplicatesExistingAndMatchesLegalCaseByCnj()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        MonitoredOabEntity oab = new()
        {
            Id = 3,
            CompanyId = 10,
            OabNumber = "123456",
            OabUf = "SP",
            LawyerName = "Dra. Maria",
            Active = true
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .SetupSequence(r => r.ExistAsync<OfficialPublicationEntity, OfficialPublicationFilter>(
                It.Is<OfficialPublicationFilter>(f => f.CompanyId == 10 && f.ExternalId == "mock-djen-123456-SP-20261220-p1"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false)
            .ReturnsAsync(true);

        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<LegalCaseEntity, LegalCaseFilter>(
                It.Is<LegalCaseFilter>(f => f.CompanyId == 10 && f.CnjNumber == "0000001-00.2026.8.26.0001" && f.IsDeleted == false),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LegalCaseEntity { Id = 77, CompanyId = 10, CnjNumber = "0000001-00.2026.8.26.0001", Title = "Caso Teste", PracticeArea = "Cível" });

        OfficialPublicationEntity? insertedEntity = null;
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<OfficialPublicationEntity>(), It.IsAny<CancellationToken>()))
            .Callback<OfficialPublicationEntity, CancellationToken>((e, _) => insertedEntity = e)
            .ReturnsAsync(500L);

        repoMock
            .Setup(r => r.TryUpdateAsync(It.IsAny<MonitoredOabEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        DjenSyncService service = new(
            NullLogger<DjenSyncService>.Instance,
            repoMock.Object,
            CreateStubHttpClientFactory(_ => throw new InvalidOperationException("HTTP not expected in mock mode.")),
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        Result<DjenSyncSummary> firstSync = await service.SyncMonitoredOabAsync(oab);
        Result<DjenSyncSummary> secondSync = await service.SyncMonitoredOabAsync(oab);

        // Assert
        Assert.True(firstSync.Success);
        Assert.Equal(1, firstSync.Data!.PublicationsInserted);
        Assert.Equal(0, firstSync.Data.PublicationsSkipped);
        Assert.NotNull(insertedEntity);
        Assert.Equal(77L, insertedEntity.CaseId);
        Assert.Equal("123456/SP", insertedEntity.OabReference);

        Assert.True(secondSync.Success);
        Assert.Equal(0, secondSync.Data!.PublicationsInserted);
        Assert.Equal(1, secondSync.Data.PublicationsSkipped);
        repoMock.Verify(r => r.InsertAsync(It.IsAny<OfficialPublicationEntity>(), It.IsAny<CancellationToken>()), Times.Once);
        repoMock.Verify(r => r.TryUpdateAsync(It.Is<MonitoredOabEntity>(m => m.LastSyncedAt == timeProvider.GetUtcNow()), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    // ==================== UserAccessService ====================

    [Fact]
    public async Task UserAccessService_ValidatesInputsAndRoleConstraintsBeforeTransaction()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        Mock<IRepository> repoMock = new();
        UserAccessService service = new(repoMock.Object, timeProvider);

        // Act
        Result<SetUserAccessResponse> badCompany = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 0, UserId = 1, Role = MembershipRoles.Advogado }, 1);
        Result<SetUserAccessResponse> badUser = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 1, UserId = 0, Role = MembershipRoles.Advogado }, 1);
        Result<SetUserAccessResponse> badRole = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 1, UserId = 2, Role = "super_hacker" }, 1);
        Result<SetUserAccessResponse> badStatus = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 1, UserId = 2, Status = "banned" }, 1);
        Result<SetUserAccessResponse> badLevels = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 1, UserId = 2, AllowedLevels = ["top_secret"] }, 1);
        Result<SetUserAccessResponse> noUpdates = await service.SetUserAccessAsync(new SetUserAccessRequest { CompanyId = 1, UserId = 2 }, 1);

        // Assert
        Assert.Equal(StatusCode.BadRequest, badCompany.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badUser.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badRole.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badStatus.StatusCode);
        Assert.Equal(StatusCode.BadRequest, badLevels.StatusCode);
        Assert.Equal(StatusCode.BadRequest, noUpdates.StatusCode);
        repoMock.Verify(
            r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<SetUserAccessResponse>>>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task UserAccessService_ValidRequest_CallsExecuteInTransactionAsyncOnce()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        Mock<IRepository> repoMock = new();
        repoMock.Setup(r => r.ExistAsync<UserEntity>(20, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repoMock.Setup(r => r.ExistAsync<CompanyEntity>(10, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                It.IsAny<CompanyMembershipFilter>(),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CompanyMembershipEntity?)null);

        SetUserAccessResponse expected = new(99, 10, 20, MembershipRoles.Advogado, MembershipRoles.Advogado, null, MembershipStatuses.Active, true, ["interno"], null);
        repoMock
            .Setup(r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<SetUserAccessResponse>>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        UserAccessService service = new(repoMock.Object, timeProvider);

        // Act
        Result<SetUserAccessResponse> result = await service.SetUserAccessAsync(
            new SetUserAccessRequest
            {
                CompanyId = 10,
                UserId = 20,
                Role = MembershipRoles.Advogado,
                AllowedLevels = ["interno"]
            },
            actorUserId: 1);

        // Assert
        Assert.True(result.Success);
        Assert.Same(expected, result.Data);
        repoMock.Verify(
            r => r.ExecuteInTransactionAsync(
                It.IsAny<Func<NpgsqlConnection, NpgsqlTransaction, CancellationToken, Task<SetUserAccessResponse>>>(),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task AiGatewayService_SaveConfigAsync_UpdatesExistingRecordInPlaceOnProviderChange()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        LegalSecretProtector protector = new("byok-master-key");
        string existingEncryptedKey = protector.Encrypt("sk-existing-1234");
        AiProviderConfigEntity existing = new()
        {
            Id = 55,
            CompanyId = 10,
            Provider = AiGatewayConstants.ProviderOpenAi,
            ModelName = "gpt-4o-mini",
            ApiKeyEncrypted = existingEncryptedKey,
            ApiKeyLast4 = "1234",
            MaxAllowedConfidentiality = "confidencial",
            MaskPiiBeforeSend = true,
            Active = true
        };

        AiProviderConfigEntity? updatedEntity = null;
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<AiProviderConfigEntity>(55L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(
                It.Is<AiProviderConfigFilter>(f => f.CompanyId == 10 && f.Provider == AiGatewayConstants.ProviderGemini),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((AiProviderConfigEntity?)null);
        repoMock
            .Setup(r => r.TryUpdateAsync(It.IsAny<AiProviderConfigEntity>(), It.IsAny<CancellationToken>()))
            .Callback<AiProviderConfigEntity, CancellationToken>((e, _) => updatedEntity = e)
            .ReturnsAsync(true);

        AiGatewayService service = new(
            NullLogger<AiGatewayService>.Instance,
            repoMock.Object,
            protector,
            CreateStubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)),
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        Result<AiProviderConfigSummary> result = await service.SaveConfigAsync(
            new SaveAiProviderConfigRequest
            {
                Provider = AiGatewayConstants.ProviderGemini,
                ModelName = "gemini-2.5-flash",
                ApiKey = string.Empty
            },
            companyId: 10,
            actorUserId: 1,
            existingConfigId: 55);

        // Assert
        Assert.True(result.Success);
        Assert.NotNull(updatedEntity);
        Assert.Equal(55L, updatedEntity.Id);
        Assert.Equal(AiGatewayConstants.ProviderGemini, updatedEntity.Provider);
        Assert.Equal(existingEncryptedKey, updatedEntity.ApiKeyEncrypted);
        repoMock.Verify(r => r.InsertAsync(It.IsAny<AiProviderConfigEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        repoMock.Verify(r => r.TryUpdateAsync(It.IsAny<AiProviderConfigEntity>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AiGatewayService_SaveConfigAsync_ReturnsConflictWhenTargetProviderAlreadyExistsOnAnotherId()
    {
        // Arrange
        FakeTimeProvider timeProvider = new(new DateTimeOffset(2026, 12, 21, 12, 0, 0, TimeSpan.Zero));
        LegalSecretProtector protector = new("byok-master-key");
        AiProviderConfigEntity existing = new()
        {
            Id = 55,
            CompanyId = 10,
            Provider = AiGatewayConstants.ProviderOpenAi,
            ModelName = "gpt-4o-mini",
            ApiKeyEncrypted = protector.Encrypt("sk-existing-1234"),
            ApiKeyLast4 = "1234"
        };
        AiProviderConfigEntity conflicting = new()
        {
            Id = 77,
            CompanyId = 10,
            Provider = AiGatewayConstants.ProviderGemini,
            ModelName = "gemini-2.5-flash",
            ApiKeyEncrypted = protector.Encrypt("AIza-other-5678"),
            ApiKeyLast4 = "5678"
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<AiProviderConfigEntity>(55L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<AiProviderConfigEntity, AiProviderConfigFilter>(
                It.Is<AiProviderConfigFilter>(f => f.CompanyId == 10 && f.Provider == AiGatewayConstants.ProviderGemini),
                SortOrder.Asc,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(conflicting);

        AiGatewayService service = new(
            NullLogger<AiGatewayService>.Instance,
            repoMock.Object,
            protector,
            CreateStubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK)),
            timeProvider,
            CreateNoRetryPipeline(),
            new LegalIntegrationsSettings { UseMockIntegrations = true });

        // Act
        Result<AiProviderConfigSummary> result = await service.SaveConfigAsync(
            new SaveAiProviderConfigRequest
            {
                Provider = AiGatewayConstants.ProviderGemini,
                ModelName = "gemini-2.5-flash"
            },
            companyId: 10,
            actorUserId: 1,
            existingConfigId: 55);

        // Assert
        Assert.False(result.Success);
        Assert.Equal(StatusCode.Conflict, result.StatusCode);
        repoMock.Verify(r => r.TryUpdateAsync(It.IsAny<AiProviderConfigEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        repoMock.Verify(r => r.InsertAsync(It.IsAny<AiProviderConfigEntity>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(handler(request));
    }

    private sealed class FakeTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }
}
