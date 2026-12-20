using MelloSilveiraTools.WebApi.Authentication.External;
using MelloSilveiraTools.WebApi.Host;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Moq;
using System.Text.Json;
using System.Xml.Linq;

namespace UnitTests.WebApi.Host;

public class HostCoexistenceRoutingTests
{
    private static string RepoRoot =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void EngineeringWebUi_ProjectAndIndexHtml_ConfigureEngineeringBasePath()
    {
        string csprojPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebUi", "MelloSilveiraTools.WebUi.csproj");
        string indexPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebUi", "wwwroot", "index.html");

        XDocument csproj = XDocument.Load(csprojPath);
        string? staticWebAssetBasePath = csproj
            .Descendants("StaticWebAssetBasePath")
            .Select(element => element.Value.Trim())
            .FirstOrDefault();
        string indexHtml = File.ReadAllText(indexPath);

        Assert.Equal("engineering", staticWebAssetBasePath);
        Assert.Contains("<base href=\"/engineering/\" />", indexHtml, StringComparison.Ordinal);
    }

    [Fact]
    public void WebApiHost_ProgramCs_ConfiguresModuleRedirectsAndDeterministicLegalFallback()
    {
        string programPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebApi.Host", "Program.cs");
        string programSource = File.ReadAllText(programPath);

        Assert.Contains("string.Equals(path, \"/legal\", StringComparison.OrdinalIgnoreCase)", programSource, StringComparison.Ordinal);
        Assert.Contains("context.Response.Redirect(\"/legal/\", permanent: false);", programSource, StringComparison.Ordinal);
        Assert.Contains("string.Equals(path, \"/engineering\", StringComparison.OrdinalIgnoreCase)", programSource, StringComparison.Ordinal);
        Assert.Contains("context.Response.Redirect(\"/engineering/\", permanent: false);", programSource, StringComparison.Ordinal);

        Assert.Contains("app.UseBlazorFrameworkFiles(\"/engineering\");", programSource, StringComparison.Ordinal);
        Assert.Contains("RequestPath = \"/legal\"", programSource, StringComparison.Ordinal);
        Assert.Contains("app.MapGet(\"/legal/\", () => Results.File(legalIndexFilePath, \"text/html; charset=utf-8\"))", programSource, StringComparison.Ordinal);
        Assert.Contains("app.MapFallback(\"/legal/{*path:nonfile}\", () => Results.File(legalIndexFilePath, \"text/html; charset=utf-8\"))", programSource, StringComparison.Ordinal);
        Assert.Contains("app.MapFallbackToFile(\"/engineering/{*path:nonfile}\", \"engineering/index.html\")", programSource, StringComparison.Ordinal);
    }

    [Fact]
    public void WebApiHost_ProgramCs_ConfiguresRootPortalSelectorAndFallbackRedirects()
    {
        string programPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebApi.Host", "Program.cs");
        string programSource = File.ReadAllText(programPath);

        Assert.Contains("app.MapGet(\"/\", () =>", programSource, StringComparison.Ordinal);
        Assert.Contains("if (settings.Modules.EnableLegal && settings.Modules.EnableEngineering)", programSource, StringComparison.Ordinal);
        Assert.Contains("href=\"/legal/\"", programSource, StringComparison.Ordinal);
        Assert.Contains("href=\"/engineering/\"", programSource, StringComparison.Ordinal);
        Assert.Contains("return Results.Content(portalHtml, \"text/html; charset=utf-8\");", programSource, StringComparison.Ordinal);
        Assert.Contains("return Results.Redirect(\"/legal/\", permanent: false);", programSource, StringComparison.Ordinal);
        Assert.Contains("return Results.Redirect(\"/engineering/\", permanent: false);", programSource, StringComparison.Ordinal);
        Assert.Contains("return Results.Redirect(\"/swagger\", permanent: false);", programSource, StringComparison.Ordinal);
    }

    [Fact]
    public void WebApiHost_ProgramCs_AndLegalAuthApi_MatchPublicConfigContractShape()
    {
        string programPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebApi.Host", "Program.cs");
        string authApiPath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.Legal.WebUi", "src", "api", "authApi.js");

        string programSource = File.ReadAllText(programPath);
        string authApiSource = File.ReadAllText(authApiPath);

        string[] requiredKeys =
        [
            "enableEngineering",
            "enableLegal",
            "enableTraining",
            "externalAuthProviders",
            "useMockExternalAuth"
        ];

        Assert.Contains("app.MapGet(\"/api/v1/auth/public-config\"", programSource, StringComparison.Ordinal);
        Assert.Contains(".AllowAnonymous()", programSource, StringComparison.Ordinal);
        Assert.Contains("'/api/v1/auth/public-config'", authApiSource, StringComparison.Ordinal);
        Assert.Contains("unwrap: false", authApiSource, StringComparison.Ordinal);

        foreach (string key in requiredKeys)
        {
            Assert.Contains(key + " =", programSource, StringComparison.Ordinal);
            Assert.Contains(key + ":", authApiSource, StringComparison.Ordinal);
        }

        Mock<IExternalAuthService> externalAuthMock = new();
        externalAuthMock
            .Setup(service => service.GetAvailableProviders())
            .Returns(
            [
                new ExternalAuthProviderInfo("google", Enabled: true, SecondaryLinkOnly: false, IsMock: true),
                new ExternalAuthProviderInfo("microsoft", Enabled: true, SecondaryLinkOnly: false, IsMock: true)
            ]);
        externalAuthMock.SetupGet(service => service.UseMockProviders).Returns(true);

        HostModulesSettings modules = new()
        {
            EnableEngineering = true,
            EnableLegal = true,
            EnableTraining = false
        };

        Dictionary<string, object?> payload = new()
        {
            ["enableEngineering"] = modules.EnableEngineering,
            ["enableLegal"] = modules.EnableLegal,
            ["enableTraining"] = modules.EnableTraining,
            ["externalAuthProviders"] = externalAuthMock.Object.GetAvailableProviders(),
            ["useMockExternalAuth"] = externalAuthMock.Object.UseMockProviders
        };

        string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;

        Assert.True(root.GetProperty("enableEngineering").GetBoolean());
        Assert.True(root.GetProperty("enableLegal").GetBoolean());
        Assert.False(root.GetProperty("enableTraining").GetBoolean());
        JsonElement providers = root.GetProperty("externalAuthProviders");
        Assert.Equal(2, providers.GetArrayLength());
        Assert.Equal("google", providers[0].GetProperty("name").GetString());
        Assert.True(providers[0].GetProperty("enabled").GetBoolean());
        Assert.False(providers[0].GetProperty("secondaryLinkOnly").GetBoolean());
        Assert.True(providers[0].GetProperty("isMock").GetBoolean());
        Assert.True(root.GetProperty("useMockExternalAuth").GetBoolean());
    }

    [Fact]
    public void LegalFallback_ResultsFile_ReturnsDeterministicHtmlContentTypeAndPath()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "mst-legal-fallback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            string indexPath = Path.Combine(tempRoot, "index.html");
            File.WriteAllText(indexPath, "<!doctype html><html><body>Legal</body></html>");

            IResult result = Results.File(indexPath, "text/html; charset=utf-8");

            PhysicalFileHttpResult fileResult = Assert.IsType<PhysicalFileHttpResult>(result);
            Assert.Equal(indexPath, fileResult.FileName);
            Assert.Equal("text/html; charset=utf-8", fileResult.ContentType);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public void WebApiHost_Dockerfile_UsesNode22AlpineMultiStageCopyToWwwrootLegal()
    {
        string dockerfilePath = Path.Combine(RepoRoot, "src", "Hosts", "MelloSilveiraTools.WebApi.Host", "Dockerfile");
        string dockerfile = File.ReadAllText(dockerfilePath);

        Assert.Contains("FROM node:22-alpine AS legal-webui-build", dockerfile, StringComparison.Ordinal);
        Assert.Contains("ARG VITE_BASE_PATH=/legal/", dockerfile, StringComparison.Ordinal);
        Assert.Contains("COPY src/Hosts/MelloSilveiraTools.Legal.WebUi/", dockerfile, StringComparison.Ordinal);
        Assert.Contains("RUN npm run build", dockerfile, StringComparison.Ordinal);
        Assert.Contains("COPY --from=legal-webui-build /legal-webui/dist ./wwwroot/legal", dockerfile, StringComparison.Ordinal);
    }

    [Fact]
    public void GitIgnore_ExcludesDistAndHostedLegalWwwrootOutputs()
    {
        string gitIgnorePath = Path.Combine(RepoRoot, ".gitignore");
        string[] lines = File.ReadAllLines(gitIgnorePath)
            .Select(line => line.Trim())
            .ToArray();

        Assert.Contains("**/dist/", lines);
        Assert.Contains("src/Hosts/MelloSilveiraTools.WebApi.Host/wwwroot/legal/", lines);
    }
}
