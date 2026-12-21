using MelloSilveiraTools.Core.Caching;
using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.MechanicsOfMaterials;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Commands.MechanicalModels.Get;
using MelloSilveiraTools.MechanicsOfMaterials.Commands.SpecimenAnalysis;
using MelloSilveiraTools.MechanicsOfMaterials.Controllers;
using MelloSilveiraTools.MechanicsOfMaterials.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Upload;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Controllers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Entities;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Endpoints;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Entities;
using MelloSilveiraTools.Plugins.Application.Endpoints;
using MelloSilveiraTools.WebApi.Application.Commands.StorageEntryMetadata;
using MelloSilveiraTools.WebApi.Application.Commands.StorageEntryMetadata.Read;
using MelloSilveiraTools.WebApi.Application.Commands.Users.Login;
using MelloSilveiraTools.WebApi.Application.Commands.Users.RefreshToken;
using MelloSilveiraTools.WebApi.Application.Commands.Users.Register;
using MelloSilveiraTools.WebApi.Application.Commands.Users.ValidateToken;
using MelloSilveiraTools.WebApi.Application.Controllers;
using MelloSilveiraTools.WebApi.Application.Endpoints;
using MelloSilveiraTools.WebApi.Application.Middlewares;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using MelloSilveiraTools.WebApi.Host.Commands;
using MelloSilveiraTools.WebApi.Host.Controllers;
using MelloSilveiraTools.WebApi.Host.Endpoints;
using MelloSilveiraTools.WebUi.Models;
using MelloSilveiraTools.WebUi.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Moq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using HostSettings = MelloSilveiraTools.WebApi.Host.Settings;

namespace UnitTests.WebApi.Host;

public class WebApiHostAndQuickstartTests
{
    private static ExperimentalDataSettings CreateExperimentalDataSettings() => new()
    {
        SegmenterOptions = new PipelineStepOptions(1, 64, true),
        FileWriterOptions = new PipelineStepOptions(1, 64, true),
        PersistanceOptions = new PipelineStepOptions(1, 64, true),
        SegmentBuilderOptions = new PipelineStepOptions(1, 64, true),
        CurveFitterOptions = new PipelineStepOptions(1, 64, true),
        SimulationInputBuilderOptions = new PipelineStepOptions(1, 64, true),
        IngestionBufferCapacity = 64,
        MaxCsvSizeBytes = 50L * 1024 * 1024
    };

    private static readonly JsonSerializerOptions _serverJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public async Task AuthController_RegisterAsync_CreatesUserAndReturnsCreatedToken()
    {
        AuthenticationToken expectedToken = new("jwe-token-value", TimeProvider.System.GetUtcNow().AddHours(2));
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserEntity, UserFilter>(It.IsAny<UserFilter>(), It.IsAny<SortOrder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserEntity?)null);
        repoMock
            .Setup(r => r.TryInsertAsync(It.IsAny<UserEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessCreated(42L));

        Mock<IEncryptionService> encryptionMock = new();
        encryptionMock.Setup(e => e.GeneratePasswordHash("secret123")).Returns("hashed-secret");

        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock.Setup(s => s.Generate(42L)).Returns(expectedToken);

        RegisterUserCommand command = new(new RegisterUserValidator(), repoMock.Object, encryptionMock.Object, tokenServiceMock.Object);
        AuthController controller = new();
        IActionResult actionResult = await controller.RegisterAsync(command, new RegisterUserRequest { Username = "researcher", Password = "secret123" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);
        Result<AuthenticationToken> payload = Assert.IsType<Result<AuthenticationToken>>(jsonResult.Value);
        Assert.True(payload.Success);
        Assert.Equal(expectedToken, payload.Data);
    }

    [Fact]
    public async Task AuthController_LoginAsync_WithValidCredentials_ReturnsOkToken()
    {
        AuthenticationToken expectedToken = new("jwe-login-token", TimeProvider.System.GetUtcNow().AddHours(2));
        UserEntity user = new() { Id = 7L, Username = "researcher", PasswordHash = "stored-hash", IsActive = true };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserEntity, UserFilter>(It.IsAny<UserFilter>(), It.IsAny<SortOrder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        Mock<IEncryptionService> encryptionMock = new();
        encryptionMock.Setup(e => e.IsPasswordValid("secret123", "stored-hash")).Returns(true);

        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock.Setup(s => s.GenerateAccessToken(7L, null, null, false)).Returns(expectedToken);

        LoginCommand command = new(new LoginValidator(), repoMock.Object, encryptionMock.Object, tokenServiceMock.Object);
        AuthController controller = new();
        IActionResult actionResult = await controller.LoginAsync(command, new LoginRequest { Username = "researcher", Password = "secret123" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);
        Result<AuthenticationToken> payload = Assert.IsType<Result<AuthenticationToken>>(jsonResult.Value);
        Assert.True(payload.Success);
        Assert.Equal(expectedToken, payload.Data);
    }

    [Fact]
    public async Task AuthController_LoginAsync_WithInvalidPassword_ReturnsUnauthorized()
    {
        UserEntity user = new() { Id = 7L, Username = "researcher", PasswordHash = "stored-hash", IsActive = true };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<UserEntity, UserFilter>(It.IsAny<UserFilter>(), It.IsAny<SortOrder>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        Mock<IEncryptionService> encryptionMock = new();
        encryptionMock.Setup(e => e.IsPasswordValid("wrong-pass", "stored-hash")).Returns(false);

        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        LoginCommand command = new(new LoginValidator(), repoMock.Object, encryptionMock.Object, tokenServiceMock.Object);
        AuthController controller = new();
        IActionResult actionResult = await controller.LoginAsync(command, new LoginRequest { Username = "researcher", Password = "wrong-pass" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status401Unauthorized, jsonResult.StatusCode);
    }

    [Fact]
    public async Task AuthController_ValidateAsync_WithValidToken_ReturnsIsValidTrue()
    {
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock.Setup(s => s.IsValidAsync("valid-jwe")).ReturnsAsync(true);

        AuthController controller = new();
        IActionResult actionResult = await controller.ValidateAsync(new ValidateAuthenticationTokenCommand(tokenServiceMock.Object), new ValidateTokenRequest { Token = "valid-jwe" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);
        Result payload = Assert.IsType<Result>(jsonResult.Value);
        Assert.True(payload.Success);
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(IEnumerable<T> items)
    {
        foreach (T item in items)
        {
            yield return item;
            await Task.Yield();
        }
    }

    [Fact]
    public async Task AuthController_RefreshAsync_WithEmptyToken_ReturnsBadRequest()
    {
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        AuthController controller = new();

        IActionResult actionResult = await controller.RefreshAsync(new RefreshAuthenticationTokenCommand(tokenServiceMock.Object, Mock.Of<IRepository>()), new RefreshTokenRequest { Token = "   " });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, jsonResult.StatusCode);
    }

    [Fact]
    public async Task AuthController_RefreshAsync_WithValidToken_ReturnsRefreshedToken()
    {
        AuthenticationToken refreshedToken = new("new-jwe-token", TimeProvider.System.GetUtcNow().AddHours(2));
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock
            .Setup(s => s.ValidateAndReadClaimsAsync("old-jwe-token"))
            .ReturnsAsync(new ValidatedTokenClaims("42", CompanyId: null, CompanyRole: null, MfaVerified: false, Purpose: AuthClaimNames.PurposeAccess));
        tokenServiceMock.Setup(s => s.RefreshAsync("old-jwe-token")).ReturnsAsync(refreshedToken);

        Mock<IRepository> repositoryMock = new();
        repositoryMock
            .Setup(r => r.GetAsync<UserEntity>(42L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 42L, Username = "researcher", PasswordHash = "hash", IsActive = true });

        AuthController controller = new();
        IActionResult actionResult = await controller.RefreshAsync(new RefreshAuthenticationTokenCommand(tokenServiceMock.Object, repositoryMock.Object), new RefreshTokenRequest { Token = "old-jwe-token" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);
        Result<AuthenticationToken> payload = Assert.IsType<Result<AuthenticationToken>>(jsonResult.Value);
        Assert.True(payload.Success);
        Assert.Equal(refreshedToken, payload.Data);
    }

    [Fact]
    public async Task AuthController_RefreshAsync_WhenTokenIsInvalid_ReturnsUnauthorized()
    {
        Mock<IAuthenticationTokenService> tokenServiceMock = new();
        tokenServiceMock.Setup(s => s.GetValidatedSubjectAsync("bad-token")).ThrowsAsync(new SecurityTokenException("Expired"));

        AuthController controller = new();
        IActionResult actionResult = await controller.RefreshAsync(new RefreshAuthenticationTokenCommand(tokenServiceMock.Object, Mock.Of<IRepository>()), new RefreshTokenRequest { Token = "bad-token" });

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status401Unauthorized, jsonResult.StatusCode);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WithMissingFile_ReturnsBadRequest()
    {
        Mock<IFileStorageService> storageMock = new();
        Mock<IRepository> repoMock = new();
        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());

        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), null!, null!);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, jsonResult.StatusCode);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WithEmptyFile_ReturnsBadRequest()
    {
        Mock<IFileStorageService> storageMock = new();
        Mock<IRepository> repoMock = new();
        IFormFile emptyStrain = new FormFile(new MemoryStream([]), 0, 0, "strainFile", "strain.csv");
        IFormFile validStress = new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("Time,Stress\n0,0\n")), 0, 14, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), emptyStrain, validStress);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, jsonResult.StatusCode);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WithNonCsvExtension_ReturnsBadRequest()
    {
        Mock<IFileStorageService> storageMock = new();
        Mock<IRepository> repoMock = new();
        byte[] content = Encoding.UTF8.GetBytes("Time,Data\n0,1\n");
        IFormFile txtStrain = new FormFile(new MemoryStream(content), 0, content.Length, "strainFile", "strain.txt");
        IFormFile csvStress = new FormFile(new MemoryStream(content), 0, content.Length, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), txtStrain, csvStress);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, jsonResult.StatusCode);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WithOversizedFile_ReturnsBadRequest()
    {
        Mock<IFileStorageService> storageMock = new();
        Mock<IRepository> repoMock = new();
        Mock<IFormFile> oversizedStrain = new();
        oversizedStrain.Setup(f => f.Length).Returns((50L * 1024 * 1024) + 1);
        oversizedStrain.Setup(f => f.FileName).Returns("strain.csv");

        byte[] content = Encoding.UTF8.GetBytes("Time,Stress\n0,0\n");
        IFormFile validStress = new FormFile(new MemoryStream(content), 0, content.Length, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), oversizedStrain.Object, validStress);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status400BadRequest, jsonResult.StatusCode);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WhenPersistenceFails_PropagatesError()
    {
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteAsync(It.IsAny<string>(), "ExperimentalUploads", It.Is<string>(n => n.Contains("strain")), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((Stream)new MemoryStream(), "/storage/upload-1/ExperimentalUploads/strain.csv"));
        storageMock.Setup(s => s.GetMetadataAsync("/storage/upload-1/ExperimentalUploads/strain.csv", It.IsAny<CancellationToken>())).ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/upload-1/ExperimentalUploads/strain.csv", "upload-1", "ExperimentalUploads", 14, DateTimeOffset.UtcNow, "strain.csv"));

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.TryInsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Result<long> { Success = false, StatusCode = StatusCode.UnknownError, Messages = ["DB offline"] });

        byte[] content = Encoding.UTF8.GetBytes("Time,Data\n0,1\n");
        IFormFile strainForm = new FormFile(new MemoryStream(content), 0, content.Length, "strainFile", "strain.csv");
        IFormFile stressForm = new FormFile(new MemoryStream(content), 0, content.Length, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), strainForm, stressForm);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status500InternalServerError, jsonResult.StatusCode);
        Result<UploadExperimentalDataResultData> payload = Assert.IsType<Result<UploadExperimentalDataResultData>>(jsonResult.Value);
        Assert.False(payload.Success);
        storageMock.Verify(s => s.DeleteAsync("/storage/upload-1/ExperimentalUploads/strain.csv", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WhenSecondFilePersistenceFails_CleansUpFirstFileAndDbRecord()
    {
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteAsync(It.IsAny<string>(), "ExperimentalUploads", It.Is<string>(n => n.Contains("strain")), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((Stream)new MemoryStream(), "/storage/upload-1/ExperimentalUploads/strain.csv"));
        storageMock.Setup(s => s.GetMetadataAsync("/storage/upload-1/ExperimentalUploads/strain.csv", It.IsAny<CancellationToken>())).ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/upload-1/ExperimentalUploads/strain.csv", "upload-1", "ExperimentalUploads", 14, DateTimeOffset.UtcNow, "strain.csv"));
        storageMock
            .Setup(s => s.CreateWriteAsync(It.IsAny<string>(), "ExperimentalUploads", It.Is<string>(n => n.Contains("stress")), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((Stream)new MemoryStream(), "/storage/upload-1/ExperimentalUploads/stress.csv"));
        storageMock.Setup(s => s.GetMetadataAsync("/storage/upload-1/ExperimentalUploads/stress.csv", It.IsAny<CancellationToken>())).ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/upload-1/ExperimentalUploads/stress.csv", "upload-1", "ExperimentalUploads", 14, DateTimeOffset.UtcNow, "stress.csv"));

        Mock<IRepository> repoMock = new();
        repoMock
            .SetupSequence(r => r.TryInsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(201L))
            .ReturnsAsync(new Result<long> { Success = false, StatusCode = StatusCode.UnknownError, Messages = ["DB write failed"] });

        byte[] content = Encoding.UTF8.GetBytes("Time,Data\n0,1\n");
        IFormFile strainForm = new FormFile(new MemoryStream(content), 0, content.Length, "strainFile", "strain.csv");
        IFormFile stressForm = new FormFile(new MemoryStream(content), 0, content.Length, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), strainForm, stressForm);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status500InternalServerError, jsonResult.StatusCode);
        storageMock.Verify(s => s.DeleteAsync("/storage/upload-1/ExperimentalUploads/stress.csv", It.IsAny<CancellationToken>()), Times.Once);
        storageMock.Verify(s => s.DeleteAsync("/storage/upload-1/ExperimentalUploads/strain.csv", It.IsAny<CancellationToken>()), Times.Once);
        repoMock.Verify(r => r.DeleteAsync<StorageEntryMetadataEntity>(201L, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExperimentalDataUploadController_UploadAsync_WithValidCsvPair_StoresFilesAndReturnsOk()
    {
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteAsync(It.IsAny<string>(), "ExperimentalUploads", It.Is<string>(n => n.Contains("strain")), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((Stream)new MemoryStream(), "/storage/upload-1/ExperimentalUploads/strain.csv"));
        storageMock.Setup(s => s.GetMetadataAsync("/storage/upload-1/ExperimentalUploads/strain.csv", It.IsAny<CancellationToken>())).ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/upload-1/ExperimentalUploads/strain.csv", "upload-1", "ExperimentalUploads", 14, DateTimeOffset.UtcNow, "strain.csv"));
        storageMock
            .Setup(s => s.CreateWriteAsync(It.IsAny<string>(), "ExperimentalUploads", It.Is<string>(n => n.Contains("stress")), It.IsAny<CancellationToken>()))
            .ReturnsAsync(((Stream)new MemoryStream(), "/storage/upload-1/ExperimentalUploads/stress.csv"));
        storageMock.Setup(s => s.GetMetadataAsync("/storage/upload-1/ExperimentalUploads/stress.csv", It.IsAny<CancellationToken>())).ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/upload-1/ExperimentalUploads/stress.csv", "upload-1", "ExperimentalUploads", 14, DateTimeOffset.UtcNow, "stress.csv"));

        Mock<IRepository> repoMock = new();
        repoMock
            .SetupSequence(r => r.TryInsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(101L))
            .ReturnsAsync(Result.CreateSuccessOk(102L));

        byte[] strainBytes = Encoding.UTF8.GetBytes("Time,Strain\n0,0\n1,0.05\n");
        byte[] stressBytes = Encoding.UTF8.GetBytes("Time,Stress\n0,0\n1,1.25\n");
        IFormFile strainForm = new FormFile(new MemoryStream(strainBytes), 0, strainBytes.Length, "strainFile", "strain.csv");
        IFormFile stressForm = new FormFile(new MemoryStream(stressBytes), 0, stressBytes.Length, "stressFile", "stress.csv");

        ExperimentalDataController controller = new(Mock.Of<ILogger<ExperimentalDataController>>());
        IActionResult actionResult = await controller.UploadAsync(new UploadExperimentalDataCommand(new UploadExperimentalDataValidator(CreateExperimentalDataSettings()), storageMock.Object, repoMock.Object), strainForm, stressForm);

        JsonResult jsonResult = Assert.IsType<JsonResult>(actionResult);
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);
        Result<UploadExperimentalDataResultData> payload =
            Assert.IsType<Result<UploadExperimentalDataResultData>>(jsonResult.Value);

        Assert.True(payload.Success);
        Assert.NotNull(payload.Data);
        Assert.Equal(101L, payload.Data.StrainStorageEntryId);
        Assert.Equal(102L, payload.Data.StressStorageEntryId);
    }

    [Fact]
    public void EntitiesAndFilters_ParameterlessConstructorsAndFilterProperties_AreValid()
    {
        MechanicalModelSimulationEntity simEntity = new();
        ParametricSweepEntity sweepEntity = new();
        MechanicalModelSimulationFilter simFilter = new() { ExternalIdentifier = "exp-1", CurveFitIdentifier = "fit-1", MechanicalModelName = "Fung" };
        ParametricSweepFilter sweepFilter = new() { ExternalIdentifier = "sweep-1", MechanicalModelName = "Schapery" };

        Assert.NotNull(simEntity.Identifier);
        Assert.NotNull(sweepEntity.Identifier);
        Assert.Equal("exp-1", simFilter.ExternalIdentifier);
        Assert.Equal("sweep-1", sweepFilter.ExternalIdentifier);
    }

    [Fact]
    public void WebUiDtos_SerializeAndDeserializeCompatiblyWithServerContracts()
    {
        ExecuteExperimentalDataRequestDto clientRequest = new()
        {
            ExperimentalDataGroupRequest = new ExperimentalDataGroupDto
            {
                StrainFileLocation = "strain.csv",
                StressFileLocation = "stress.csv"
            },
            MechanicalModelName = "Fung",
            TargetSegments = ["Relaxation"],
            CurveFitterType = "Alglib",
            TargetRSquared = 0.92
        };

        string requestJson = JsonSerializer.Serialize(clientRequest, _serverJsonOptions);
        ExecuteExperimentalDataPipelineRequest? serverRequest = JsonSerializer.Deserialize<ExecuteExperimentalDataPipelineRequest>(requestJson, _serverJsonOptions);
        Assert.NotNull(serverRequest);
        Assert.Equal("Fung", serverRequest.MechanicalModelName);
        Assert.Equal(0.92, serverRequest.TargetRSquared, precision: 6);
        Assert.Contains(SegmentType.Relaxation, serverRequest.TargetSegments);

        PipelineProgressEvent serverEvent = new()
        {
            PipelineIdentifier = "run-123",
            StepName = "MechanicalModelOutputPersistenceStep",
            Description = "Persisted outputs",
            State = PipelineStepState.Completed,
            Timestamp = TimeProvider.System.GetUtcNow(),
            ReceivedItems = 4,
            ProcessedItems = 4
        };

        string eventJson = JsonSerializer.Serialize(serverEvent, _serverJsonOptions);
        PipelineProgressEventDto? clientEvent = JsonSerializer.Deserialize<PipelineProgressEventDto>(eventJson, _serverJsonOptions);
        Assert.NotNull(clientEvent);
        Assert.Equal("run-123", clientEvent.PipelineIdentifier);
        Assert.Equal("Persisted outputs", clientEvent.Description);
        Assert.Equal("Completed", clientEvent.State);
        Assert.Equal(100.0, clientEvent.ProgressPercentage, precision: 6);

        Result<string> serverResult = new() { Success = false, StatusCode = StatusCode.BadRequest, Messages = ["Invalid input"] };
        string resultJson = JsonSerializer.Serialize(serverResult, _serverJsonOptions);
        ApiResultDto<string>? clientResult = JsonSerializer.Deserialize<ApiResultDto<string>>(resultJson, _serverJsonOptions);
        Assert.NotNull(clientResult);
        Assert.False(clientResult.Success);
        Assert.Contains("Invalid input", clientResult.JoinedMessages);
    }

    [Fact]
    public void ApiClientService_CsvParsers_ParseExperimentalAndSensitivityData()
    {
        string expCsv = "Time,Strain,Stress,SegmentType\n0.5,0.02,0.50,1\n2.0,0.05,1.20,2\n";
        List<ChartDataPoint> expPoints = CsvChartParser.ParseStressStrainCsv(expCsv);

        Assert.Equal(2, expPoints.Count);
        Assert.Equal("1", expPoints[0].SegmentType);
        Assert.Equal(1.20, expPoints[1].Stress, precision: 6);

        string sweepCsv = "VariableValue,InitialStress,FinalStress,AbsoluteDeltaStress,PercentageDeltaStress,AsymptoteTime\n0.03,1.10,0.80,-0.30,-27.27,15.0\n";
        List<SensitivityPoint> sweepPoints = CsvChartParser.ParseSensitivityCsv(sweepCsv);

        Assert.Single(sweepPoints);
        Assert.Equal(0.03, sweepPoints[0].VariableValue, precision: 6);
        Assert.Equal(-27.27, sweepPoints[0].PercentageDeltaStress, precision: 6);
    }

    [Theory]
    [InlineData("appsettings.json")]
    [InlineData("appsettings.Docker.json")]
    public void WebApiHost_Settings_BindsCompletelyFromAppSettingsAndSecrets(string appSettingsFileName)
    {
        string hostDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Hosts", "MelloSilveiraTools.WebApi.Host"));
        string appSettingsPath = Path.Combine(hostDir, appSettingsFileName);
        string secretsExamplePath = Path.Combine(hostDir, "secrets.example.json");

        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddJsonFile(appSettingsPath, optional: false)
            .AddJsonFile(secretsExamplePath, optional: false)
            .Build();

        HostSettings? settings = configuration.Get<HostSettings>();
        Assert.NotNull(settings);
        Result validationResult = settings.Validate();
        Assert.True(validationResult.Success, validationResult.JoinedMessages);

        Assert.True(settings.AddMechanicalModels);
        Assert.True(settings.UploadSampleDatasetsOnStartup);
        Assert.Equal(3, settings.DefaultResiliencePipeline.MaxRetryAttempts);
        Assert.Equal(100_000, settings.Encryption.Iterations);
        Assert.Equal(StorageProvider.Local, settings.FileStorage.DefaultStorageProvider);
        if (appSettingsFileName == "appsettings.json")
            Assert.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), settings.FileStorage.Local!.BaseDirectory, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(CurveFitterType.Alglib, settings.CurveFitter.DefaultCurveFitter);
        Assert.Equal(256, settings.ExperimentalData.IngestionBufferCapacity);
        Assert.Equal(256, settings.ExperimentalData.SegmenterOptions.MaxBufferSize);
        Assert.Equal(52_428_800L, settings.ExperimentalData.MaxCsvSizeBytes);
        Assert.Equal(256, settings.ParametricSweep.IngestionBufferCapacity);
        Assert.Equal(512, settings.PipelineProgressNotifier.ChannelCapacity);
        Assert.Equal("MelloSilveiraTools.WebApi.Host", settings.Jwt.Issuer);
        Assert.Equal("admin", settings.Superuser.Username);
        Assert.Equal("SuperuserQuickstart2026!", settings.Superuser.Password);
        Assert.Equal("plugins", settings.Plugins.Directory);
    }

    [Fact]
    public void WebApiHost_Settings_Validate_ReturnsFailureResultWhenSecretsAreMissing()
    {
        string hostDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Hosts", "MelloSilveiraTools.WebApi.Host"));
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(hostDir, "appsettings.json"), optional: false)
            .Build();

        HostSettings? settings = configuration.Get<HostSettings>();
        Assert.NotNull(settings);

        Result validationResult = settings.Validate();
        Assert.False(validationResult.Success);
        Assert.Equal(StatusCode.BadRequest, validationResult.StatusCode);
        Assert.NotEmpty(validationResult.Messages);
    }

    [Fact]
    public async Task MechanicsOfMaterialsController_GetModels_ResolvesStaticAndDynamicResolversWithJsonSchemas()
    {
        ServiceCollection services = new();
        services.AddSingleton<IDynamicServiceProvider, InMemoryDynamicServiceProvider>();
        services.AddSingleton<ServiceLocator>();
        services.AddMechanicsOfMaterialsServices();

        using ServiceProvider provider = services.BuildServiceProvider();
        IDynamicServiceProvider dynamicProvider = provider.GetRequiredService<IDynamicServiceProvider>();
        Mock<IMechanicalModelTypeResolver> pluginResolver = new();
        pluginResolver.SetupGet(r => r.MechanicalModelName).Returns("CustomPluginModel");
        pluginResolver.SetupGet(r => r.Calculator).Returns(typeof(ElasticModelTypeResolver));
        pluginResolver.SetupGet(r => r.ConstitutiveParameters).Returns(typeof(ElasticConstitutiveParameters));
        pluginResolver.SetupGet(r => r.Output).Returns(typeof(ElasticModelOutput));
        dynamicProvider.AddKeyed("CustomPluginModel", pluginResolver.Object);

        GetMechanicalModelsCommand command = provider.GetRequiredService<GetMechanicalModelsCommand>();
        MechanicsOfMaterialsController controller = new();

        JsonResult modelsResult = Assert.IsType<JsonResult>(await controller.GetModelsAsync(command));
        Assert.Equal(StatusCodes.Status200OK, modelsResult.StatusCode);

        ListedResult<MechanicalModelMetadata> payload =
            Assert.IsType<ListedResult<MechanicalModelMetadata>>(modelsResult.Value);
        Assert.True(payload.Success);
        Assert.NotNull(payload.Data);
        Assert.Equal(7, payload.Data.Count());

        Assert.Contains(payload.Data, m => m.MechanicalModelName == nameof(MechanicalModel.Fung) && m.CalculatorTypeName == "IFungModelCalculator");
        Assert.Contains(payload.Data, m => m.MechanicalModelName == "CustomPluginModel");

        foreach (MechanicalModelMetadata model in payload.Data)
        {
            Assert.False(string.IsNullOrWhiteSpace(model.MechanicalModelName));
            Assert.False(string.IsNullOrWhiteSpace(model.CalculatorTypeName));
            Assert.NotNull(model.ConstitutiveParameters);
            Assert.NotNull(model.Output);

            string paramsJson = model.ConstitutiveParameters.ToJsonString();
            string outputJson = model.Output.ToJsonString();
            Assert.DoesNotContain("\"$schema\"", paramsJson);
            Assert.DoesNotContain("\"$schema\"", outputJson);
            Assert.Contains("strain", outputJson, StringComparison.OrdinalIgnoreCase);
        }

        MechanicalModelMetadata fungModel = Assert.Single(payload.Data, m => m.MechanicalModelName == nameof(MechanicalModel.Fung));
        string fungParamsJson = fungModel.ConstitutiveParameters.ToJsonString();
        Assert.Contains("elasticStressConstant", fungParamsJson);
        Assert.Contains("reducedRelaxationFunction", fungParamsJson);

        MechanicalModelMetadata pluginModel = Assert.Single(payload.Data, m => m.MechanicalModelName == "CustomPluginModel");
        Assert.Contains("youngModulus", pluginModel.ConstitutiveParameters.ToJsonString());
    }

    [Fact]
    public void MinimalApiEndpoints_RegisterAllSuiteRoutes()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        using WebApplication app = builder.Build();

        app.MapHealthEndpoint();
        app.MapAuthEndpoints();
        app.MapStorageEntryMetadataEndpoints();
        app.MapSamplesEndpoints();
        app.MapExperimentalDataEndpoints();
        app.MapParametricSweepEndpoints();
        app.MapPipelineProgressEndpoints();
        app.MapOptimizationsCrudEndpoints();
        app.MapPluginEndpoints();
        app.MapMechanicsOfMaterialsEndpoints();

        List<string> routes = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(dataSource => dataSource.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText ?? string.Empty)
            .ToList();

        Assert.Contains("/api/health", routes);
        Assert.Contains("/api/v1/auth/register", routes);
        Assert.Contains("/api/v1/auth/login", routes);
        Assert.Contains("/api/v1/auth/refresh", routes);
        Assert.Contains("/api/v1/auth/validate", routes);
        Assert.Contains("/api/v1/auth/me", routes);
        Assert.Contains("/api/v1/storage-entry-metadata/{fileId:long}/download", routes);
        Assert.Contains("/api/v1/engineering/samples/", routes);
        Assert.Contains("/api/v1/engineering/experimental-data/upload", routes);
        Assert.Contains("/api/v1/engineering/experimental-data/process", routes);
        Assert.Contains("/api/v1/engineering/experimental-data/process/batch", routes);
        Assert.Contains("/api/v1/engineering/parametric-sweeps/process", routes);
        Assert.Contains("/api/v1/engineering/parametric-sweeps/process/experimental-data", routes);
        Assert.Contains("/api/v1/engineering/pipelines/{pipelineId}/progress", routes);
        Assert.Contains("/api/v1/engineering/curve-fit-outputs/", routes);
        Assert.Contains("/api/v1/engineering/mechanical-model-simulations/", routes);
        Assert.Contains("/api/v1/engineering/parametric-sweeps/", routes);
        Assert.Contains("/api/v1/plugins/submissions", routes);
        Assert.Contains("/api/v1/plugins/upload", routes);
        Assert.Contains("/api/v1/engineering/mechanics/models", routes);
        Assert.Contains("/api/v1/engineering/mechanics/specimen-analysis/execute", routes);
        Assert.Contains("/api/v1/engineering/mechanics/fatigue/calculate", routes);
        Assert.Contains("/api/v1/engineering/mechanics/fatigue/calculate/endurance-limit", routes);
    }

    [Fact]
    public async Task ExecuteSpecimenAnalysisCommand_WithElasticModel_PersistsMetadataAndReturnsDeltaOutput()
    {
        MemoryStream captureStream = new();
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteTimebasedAsync(
                It.IsAny<string>(),
                nameof(MechanicalModel.Elastic),
                nameof(RampTimeConsideration.Disregard),
                FileExtensions.CommaSeparatedValues,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => ((Stream)captureStream, "/storage/spec-1/Elastic/Disregard.csv"));
        storageMock
            .Setup(s => s.GetMetadataAsync("/storage/spec-1/Elastic/Disregard.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "/storage/spec-1/Elastic/Disregard.csv", "spec-1", "Elastic", 128, DateTimeOffset.UtcNow, "Disregard.csv"));

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.InsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(77L);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<ISingleLevelCache, InMemorySingleLevelCache>();
        services.AddSingleton<IDynamicServiceProvider, InMemoryDynamicServiceProvider>();
        services.AddSingleton<ServiceLocator>();
        services.AddSingleton(storageMock.Object);
        services.AddSingleton(repoMock.Object);
        services.AddMathematicsServices(new MathematicsSettings
        {
            DefaultRootFindingAlgorithm = RootFindingAlgorithm.BrentMethod,
            DefaultDifferentialEquationMethodType = DifferentialEquationMethodType.NewmarkBeta,
            DefaultIntegrationMethodType = IntegrationMethodType.GaussLegendre
        });
        services.AddMechanicsOfMaterialsServices(addMechanicalModels: true);

        using ServiceProvider provider = services.BuildServiceProvider();
        ExecuteSpecimenAnalysisCommand command = provider.GetRequiredService<ExecuteSpecimenAnalysisCommand>();
        MechanicsOfMaterialsController controller = new();

        using JsonDocument constitutiveJson = JsonDocument.Parse("""{"youngModulus": 100.0}""");
        ExecuteSpecimenAnalysisRequest request = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Elastic),
            AnalysisIdentifier = "spec-1",
            AnalysisParameter = new AnalysisParameter
            {
                InitialDependentMechanicalParameterValue = 0.0,
                IndependentMechanicalParameter = new MechanicalParameter(0.05)
            },
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.Disregard,
            InitialTime = 0.0,
            TimeStep = 0.5,
            FinalTime = 1.0,
            ConstitutiveParameters = constitutiveJson.RootElement.Clone()
        };

        JsonResult jsonResult = Assert.IsType<JsonResult>(await controller.ExecuteSpecimenAnalysisAsync(command, request));
        Assert.Equal(StatusCodes.Status200OK, jsonResult.StatusCode);

        Result<ExecuteSpecimenAnalysisResultData> payload = Assert.IsType<Result<ExecuteSpecimenAnalysisResultData>>(jsonResult.Value);
        Assert.True(payload.Success);
        Assert.NotNull(payload.Data);
        Assert.Equal(77L, payload.Data.OutputMetadataEntityId);
        Assert.NotNull(payload.Data.DeltaOutput);

        string csvText = Encoding.UTF8.GetString(captureStream.ToArray());
        Assert.Contains("Time", csvText);
        Assert.True(csvText.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length >= 4);
    }

    [Fact]
    public async Task ExecuteSpecimenAnalysisCommand_WithUnknownModel_ReturnsNotFound()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<ISingleLevelCache, InMemorySingleLevelCache>();
        services.AddSingleton<IDynamicServiceProvider, InMemoryDynamicServiceProvider>();
        services.AddSingleton<ServiceLocator>();
        services.AddSingleton(Mock.Of<IFileStorageService>());
        services.AddSingleton(Mock.Of<IRepository>());
        services.AddMathematicsServices(new MathematicsSettings
        {
            DefaultRootFindingAlgorithm = RootFindingAlgorithm.BrentMethod,
            DefaultDifferentialEquationMethodType = DifferentialEquationMethodType.NewmarkBeta,
            DefaultIntegrationMethodType = IntegrationMethodType.GaussLegendre
        });
        services.AddMechanicsOfMaterialsServices(addMechanicalModels: true);

        using ServiceProvider provider = services.BuildServiceProvider();
        ExecuteSpecimenAnalysisCommand command = provider.GetRequiredService<ExecuteSpecimenAnalysisCommand>();

        using JsonDocument constitutiveJson = JsonDocument.Parse("""{"youngModulus": 100.0}""");
        ExecuteSpecimenAnalysisRequest request = new()
        {
            MechanicalModelName = "NonExistentModel",
            AnalysisParameter = new AnalysisParameter
            {
                InitialDependentMechanicalParameterValue = 0.0,
                IndependentMechanicalParameter = new MechanicalParameter(0.05)
            },
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.Disregard,
            TimeStep = 0.5,
            FinalTime = 1.0,
            ConstitutiveParameters = constitutiveJson.RootElement.Clone()
        };

        Result<ExecuteSpecimenAnalysisResultData> result = await command.ExecuteAsync(request);
        Assert.False(result.Success);
        Assert.Equal(StatusCode.NotFound, result.StatusCode);
    }

    [Fact]
    public async Task SamplesController_GetSamples_ReturnsStoredSampleEntries()
    {
        StorageEntryMetadataEntity storedEntity = new()
        {
            Id = 42,
            ExternalIdentifier = GetSampleDatasetsCommand.SampleIdentifier,
            StorageProvider = StorageProvider.Local,
            StorageEntryType = StorageEntryType.File,
            Location = "/storage/strain/SamplesData/strain.csv",
            Identifier = GetSampleDatasetsCommand.SampleIdentifier,
            Context = GetSampleDatasetsCommand.SampleContext,
            FileName = "strain.csv",
            SizeBytes = 256,
            ContentType = "text/csv"
        };

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<StorageEntryMetadataEntity, StorageEntryMetadataFilter>(
                It.Is<StorageEntryMetadataFilter>(f => f.Context == GetSampleDatasetsCommand.SampleContext && f.Identifier == GetSampleDatasetsCommand.SampleIdentifier),
                It.IsAny<Pagination?>(),
                It.IsAny<CancellationToken>()))
            .Returns(ToAsyncEnumerable(storedEntity));

        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.GetMetadataAsync(storedEntity.Location, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, storedEntity.Location, GetSampleDatasetsCommand.SampleIdentifier, GetSampleDatasetsCommand.SampleContext, storedEntity.SizeBytes, DateTimeOffset.UtcNow, storedEntity.FileName!));

        ServiceCollection services = new();
        services.AddSingleton<IDynamicServiceProvider, InMemoryDynamicServiceProvider>();
        services.AddSingleton<ServiceLocator>();
        services.AddSingleton(storageMock.Object);
        using ServiceProvider provider = services.BuildServiceProvider();

        ReadStorageEntriesCommand readCommand = new(repoMock.Object, provider.GetRequiredService<ServiceLocator>(), new StorageEntryResultMapper());
        GetSampleDatasetsCommand command = new(readCommand);
        SamplesController controller = new();

        JsonResult result = Assert.IsType<JsonResult>(await controller.GetSamples(command));
        Assert.Equal(StatusCodes.Status200OK, result.StatusCode);

        ListedResult<StorageEntryResultData> payload = Assert.IsType<ListedResult<StorageEntryResultData>>(result.Value);
        Assert.True(payload.Success);
        Assert.NotNull(payload.Data);
        StorageEntryResultData item = Assert.Single(payload.Data);
        Assert.Equal(42L, item.EntityId);
        Assert.Equal("strain.csv", item.Metadata.FileName);
    }

    [Fact]
    public async Task SuperuserAuth_JweTokenCarriesOnlySubject_AndMiddlewareResolvesLivePrivilegesFromDatabase()
    {
        JwtSettings jwtSettings = new()
        {
            Issuer = "MelloSilveiraTools.Tests",
            Audience = "MelloSilveiraTools.Tests",
            EncryptionKey = "MelloSilveiraToolsQuickstartKey!",
            SigningKey = "MelloSilveiraToolsSigningKey2026!!",
            ClockSkewInSeconds = 30,
            SecurityKeyType = SecurityKeyType.Symmetric,
            TokenExperitationTimeInMinutes = 60
        };

        AuthenticationJweTokenService tokenService = new(TimeProvider.System, jwtSettings);
        AuthenticationToken token = tokenService.Generate(1L);
        AuthenticationToken refreshedToken = await tokenService.RefreshAsync(token.Value);

        Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler handler = new();
        TokenValidationResult validation = await handler.ValidateTokenAsync(
            refreshedToken.Value,
            AuthenticationJweTokenService.BuildTokenValidationParameters(jwtSettings));

        Assert.True(validation.IsValid);
        System.Security.Claims.ClaimsPrincipal principal = new(validation.ClaimsIdentity);
        // Zero privilege claims embedded inside the JWE token.
        Assert.DoesNotContain(principal.Claims, c => string.Equals(c.Type, "is_superuser", StringComparison.OrdinalIgnoreCase));

        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<UserEntity>(1L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 1L, Username = "admin", PasswordHash = "hash", IsActive = true, IsSuperuser = true });

        CurrentUserProvider currentUserProvider = new();
        long? capturedUserId = null;
        bool capturedIsSuperuser = false;
        UserContextMiddleware middleware = new(_ =>
        {
            capturedUserId = currentUserProvider.GetCurrentUserId();
            capturedIsSuperuser = currentUserProvider.IsSuperuser();
            return Task.CompletedTask;
        });

        DefaultHttpContext httpContext = new() { User = principal };
        await middleware.InvokeAsync(httpContext, currentUserProvider, repoMock.Object);

        Assert.Equal(1L, capturedUserId);
        Assert.True(capturedIsSuperuser);
        Assert.Null(currentUserProvider.GetCurrentUserId());
        Assert.False(currentUserProvider.IsSuperuser());
    }

    [Fact]
    public void WebUiAndHost_AuthAndPolymorphicContracts_RoundTripCleanly()
    {
        AuthenticationToken serverToken = new("encrypted-jwe-value", TimeProvider.System.GetUtcNow().AddHours(1));
        string tokenJson = JsonSerializer.Serialize(Result.CreateSuccessOk(serverToken), _serverJsonOptions);
        ApiResultDto<AuthTokenDto>? clientToken = JsonSerializer.Deserialize<ApiResultDto<AuthTokenDto>>(tokenJson, _serverJsonOptions);
        Assert.NotNull(clientToken?.Data);
        Assert.Equal("encrypted-jwe-value", clientToken.Data.Value);

        CurrentUserInfo serverUser = new(7L, "admin", IsSuperuser: true);
        string userJson = JsonSerializer.Serialize(Result.CreateSuccessOk(serverUser), _serverJsonOptions);
        ApiResultDto<CurrentUserInfoDto>? clientUser = JsonSerializer.Deserialize<ApiResultDto<CurrentUserInfoDto>>(userJson, _serverJsonOptions);
        Assert.NotNull(clientUser?.Data);
        Assert.Equal("admin", clientUser.Data.Username);
        Assert.True(clientUser.Data.IsSuperuser);

        FatigueInputDto fatigueRequest = new()
        {
            MinimumAppliedStress = -50.0,
            MaximumAppliedStress = 150.0,
            TensileStress = 700.0,
            FatigueLimit = 350.0,
            FatigueLimitFraction = 0.85,
            IsRotativeSection = true,
            Reliability = "NinetyNine",
            SurfaceFinish = "Machined",
            LoadingType = "Bending",
            Temperature = 25.0,
            Profile = new FatigueProfileDto { Type = "Circular", Diameter = 25.0 }
        };

        string fatigueJson = JsonSerializer.Serialize(fatigueRequest, _serverJsonOptions);
        MelloSilveiraTools.MechanicsOfMaterials.Models.Fatigue.FatigueInput? serverFatigue =
            JsonSerializer.Deserialize<MelloSilveiraTools.MechanicsOfMaterials.Models.Fatigue.FatigueInput>(fatigueJson, _serverJsonOptions);
        Assert.NotNull(serverFatigue);
        MelloSilveiraTools.MechanicsOfMaterials.Models.Profiles.CircularProfile circular =
            Assert.IsType<MelloSilveiraTools.MechanicsOfMaterials.Models.Profiles.CircularProfile>(serverFatigue.Profile);
        Assert.Equal(25.0, circular.Diameter, precision: 6);

        string baselineJson = """{"$type":"Elastic","youngModulus":123.5}""";
        ConstitutiveParameters? parsedBaseline = JsonSerializer.Deserialize<ConstitutiveParameters>(baselineJson, _serverJsonOptions);
        ElasticConstitutiveParameters elastic = Assert.IsType<ElasticConstitutiveParameters>(parsedBaseline);
        Assert.Equal(123.5, elastic.YoungModulus, precision: 6);
    }

    [Fact]
    public void LauncherRuntimeSecrets_ResolveOrCreate_ProducesValidNonPlaceholderSecrets()
    {
        MelloSilveiraTools.Launcher.Infrastructure.LauncherRuntimeSecrets secrets =
            MelloSilveiraTools.Launcher.Infrastructure.LauncherRuntimeSecrets.ResolveOrCreate();

        Assert.Equal(32, Encoding.UTF8.GetByteCount(secrets.JwtEncryptionKey));
        Assert.False(string.IsNullOrWhiteSpace(secrets.JwtSigningKey));
        Assert.True(secrets.SuperuserPassword.Length >= 8);
        Assert.NotEqual("MelloSilveiraToolsQuickstartKey!", secrets.JwtEncryptionKey);
        Assert.NotEqual("MelloSilveiraToolsSigningKey2026!!", secrets.JwtSigningKey);
        Assert.NotEqual("SuperuserQuickstart2026!", secrets.SuperuserPassword);
    }

    [Fact]
    public void DynamicJsonFieldHelper_ParsesEditsInjectsDiscriminator_AndCreatesArrayTemplates()
    {
        JsonObject editable = DynamicJsonFieldHelper.ParseMutableObject(
            """
            {
              "elasticStressConstant": 12.5,
              "reducedRelaxationFunction": {
                "independentParameter": 0.4,
                "iteratorCoefficients": [0.5, -0.1]
              }
            }
            """,
            "SimplifiedFung");

        Assert.Equal("SimplifiedFung", DynamicJsonFieldHelper.ExtractDiscriminator(editable));
        Assert.Equal("Elastic Stress Constant", DynamicJsonFieldHelper.FormatLabel("elasticStressConstant"));

        editable["elasticStressConstant"] = JsonValue.Create(22.5);
        JsonObject nested = Assert.IsType<JsonObject>(editable["reducedRelaxationFunction"]);
        JsonArray coeffs = Assert.IsType<JsonArray>(nested["iteratorCoefficients"]);
        JsonNode? addedCoeff = DynamicJsonFieldHelper.CreateArrayItemTemplate(coeffs);
        coeffs.Add(addedCoeff);
        coeffs.Add(DynamicJsonFieldHelper.CreateArrayItemTemplate(coeffs));

        JsonValue addedScalar = Assert.IsAssignableFrom<JsonValue>(coeffs[^1]);
        Assert.Equal(JsonValueKind.Number, addedScalar.GetValueKind());
        Assert.Equal("0", DynamicJsonFieldHelper.FormatScalarDisplay(addedScalar));
        Assert.Equal("22.5", DynamicJsonFieldHelper.FormatScalarDisplay(editable["elasticStressConstant"]));
        Assert.Equal("42", DynamicJsonFieldHelper.FormatNumberValue(JsonValue.Create(42)));
        Assert.Equal("false", DynamicJsonFieldHelper.FormatScalarDisplay(JsonValue.Create(false)));

        JsonElement serialized = DynamicJsonFieldHelper.ToJsonElement(editable, "SimplifiedFung");
        Assert.Equal("SimplifiedFung", serialized.GetProperty("$type").GetString());
        Assert.Equal(22.5, serialized.GetProperty("elasticStressConstant").GetDouble(), precision: 6);
        Assert.Equal(4, serialized.GetProperty("reducedRelaxationFunction").GetProperty("iteratorCoefficients").GetArrayLength());

        JsonObject objectArrayHost = DynamicJsonFieldHelper.ParseMutableObject("""{"terms":[{"modulus":50.0,"relaxationTime":2.5}]}""");
        JsonArray terms = Assert.IsType<JsonArray>(objectArrayHost["terms"]);
        JsonObject newTerm = Assert.IsType<JsonObject>(DynamicJsonFieldHelper.CreateArrayItemTemplate(terms));
        terms.Add(newTerm);
        JsonObject secondTerm = Assert.IsType<JsonObject>(DynamicJsonFieldHelper.CreateArrayItemTemplate(terms));
        Assert.Equal(0.0, newTerm["modulus"]!.GetValue<double>());
        Assert.Equal(0.0, newTerm["relaxationTime"]!.GetValue<double>());
        Assert.Equal("0", DynamicJsonFieldHelper.FormatScalarDisplay(secondTerm["modulus"]));

        using JsonDocument docA = JsonDocument.Parse("""{"$type":"Fung","time":0.0,"stress":0.0,"reducedRelaxationFunction":1.0}""");
        using JsonDocument docB = JsonDocument.Parse("""{"$type":"Elastic","time":0.0,"stress":0.0}""");
        (JsonObject commons, List<JsonObject> specifics) = DynamicJsonFieldHelper.SplitCommonFields(
            [docA.RootElement, docB.RootElement]);

        Assert.Equal(2, commons.Count);
        Assert.True(commons.ContainsKey("time"));
        Assert.True(commons.ContainsKey("stress"));
        Assert.Single(specifics[0]);
        Assert.True(specifics[0].ContainsKey("reducedRelaxationFunction"));
        Assert.Empty(specifics[1]);
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(params T[] items)
    {
        foreach (T item in items)
        {
            yield return item;
        }

        await Task.CompletedTask;
    }
}
