using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Application.Middlewares;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Moq;
using System.Security.Claims;
using System.Text.Json;

namespace UnitTests.WebApi.Application.Middlewares;

public sealed class UserContextMiddlewareTests
{
    private static ClaimsPrincipal CreatePrincipal(
        long userId,
        long? companyId = null,
        string? companyRole = null,
        bool? mfaVerified = null,
        string purpose = AuthClaimNames.PurposeAccess)
    {
        List<Claim> claims =
        [
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(AuthClaimNames.Purpose, purpose)
        ];

        if (companyId.HasValue)
            claims.Add(new Claim(AuthClaimNames.CompanyId, companyId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        if (!string.IsNullOrWhiteSpace(companyRole))
            claims.Add(new Claim(AuthClaimNames.CompanyRole, companyRole));

        if (mfaVerified.HasValue)
            claims.Add(new Claim(AuthClaimNames.MfaVerified, mfaVerified.Value ? "true" : "false"));

        ClaimsIdentity identity = new(claims, authenticationType: "Bearer");
        return new ClaimsPrincipal(identity);
    }

    private static DefaultHttpContext CreateHttpContext(string path, ClaimsPrincipal? user = null, string? companyHeader = null, string method = "GET")
    {
        DefaultHttpContext context = new();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        if (user is not null)
            context.User = user;

        if (companyHeader is not null)
            context.Request.Headers[UserContextMiddleware.CompanyIdHeaderName] = companyHeader;

        return context;
    }

    [Fact]
    public async Task InvokeAsync_AnonymousRequest_EstablishesAnonymousScopeAndCallsNext()
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        bool nextCalled = false;
        long? observedUserId = 999L;

        UserContextMiddleware middleware = new(_ =>
        {
            nextCalled = true;
            observedUserId = currentUserProvider.GetCurrentUserId();
            return Task.CompletedTask;
        });

        DefaultHttpContext context = CreateHttpContext("/api/v1/storage");

        await middleware.InvokeAsync(context, currentUserProvider, repoMock.Object);

        Assert.True(nextCalled);
        Assert.Null(observedUserId);
        repoMock.Verify(r => r.GetAsync<UserEntity>(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task InvokeAsync_MfaChallengeToken_Returns401AndClearsPrincipal()
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        bool nextCalled = false;

        UserContextMiddleware middleware = new(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        ClaimsPrincipal challengePrincipal = CreatePrincipal(10L, purpose: AuthClaimNames.PurposeMfaChallenge);
        DefaultHttpContext context = CreateHttpContext("/api/v1/storage", challengePrincipal);

        await middleware.InvokeAsync(context, currentUserProvider, repoMock.Object);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.False(context.User.Identity?.IsAuthenticated == true);
    }

    [Theory]
    [InlineData(false, UserStatuses.Active)]
    [InlineData(true, UserStatuses.Suspended)]
    [InlineData(true, UserStatuses.PendingApproval)]
    [InlineData(true, UserStatuses.PendingVerification)]
    public async Task InvokeAsync_DeactivatedOrNonActiveUser_Returns401(bool isActive, string status)
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<UserEntity>(10L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 10L, Username = "user10", IsActive = isActive, Status = status });

        bool nextCalled = false;
        UserContextMiddleware middleware = new(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        DefaultHttpContext context = CreateHttpContext("/api/v1/storage", CreatePrincipal(10L));

        await middleware.InvokeAsync(context, currentUserProvider, repoMock.Object);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status401Unauthorized, context.Response.StatusCode);
        Assert.False(context.User.Identity?.IsAuthenticated == true);
    }

    [Fact]
    public async Task InvokeAsync_XCompanyIdHeader_VerifiesMembershipAndDropsNonMemberCompany()
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<UserEntity>(10L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 10L, Username = "alice", IsActive = true, Status = UserStatuses.Active });

        repoMock
            .Setup(r => r.GetAsync<CompanyEntity>(5L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyEntity { Id = 5L, Name = "Acme Legal", IsActive = true, RequireMfa = false });
        repoMock
            .Setup(r => r.GetAsync<CompanyEntity>(99L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyEntity { Id = 99L, Name = "Other Firm", IsActive = true, RequireMfa = false });

        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                It.Is<CompanyMembershipFilter>(f => f.CompanyId == 5L && f.UserId == 10L && f.IsActive == true && f.Status == MembershipStatuses.Active),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyMembershipEntity { Id = 1L, CompanyId = 5L, UserId = 10L, Role = MembershipRoles.Advogado, AccessLevel = "write", IsActive = true, Status = MembershipStatuses.Active });

        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                It.Is<CompanyMembershipFilter>(f => f.CompanyId == 99L && f.UserId == 10L),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CompanyMembershipEntity?)null);

        long? capturedCompanyId = null;
        string? capturedRole = null;
        UserContextMiddleware middleware = new(_ =>
        {
            capturedCompanyId = currentUserProvider.GetCurrentCompanyId();
            capturedRole = currentUserProvider.GetCurrentCompanyRole();
            return Task.CompletedTask;
        });

        // Member with X-Company-Id overriding claim -> scoped to company 5 as advogado
        DefaultHttpContext memberContext = CreateHttpContext("/api/v1/cases", CreatePrincipal(10L, companyId: 99L), companyHeader: "5");
        await middleware.InvokeAsync(memberContext, currentUserProvider, repoMock.Object);
        Assert.Equal(5L, capturedCompanyId);
        Assert.Equal(MembershipRoles.Advogado, capturedRole);

        // Non-member attempting X-Company-Id=99 -> tenant scope cleared
        DefaultHttpContext nonMemberContext = CreateHttpContext("/api/v1/cases", CreatePrincipal(10L), companyHeader: "99");
        await middleware.InvokeAsync(nonMemberContext, currentUserProvider, repoMock.Object);
        Assert.Null(capturedCompanyId);
        Assert.Null(capturedRole);
    }

    [Theory]
    [InlineData("GET", "/api/v1/storage/entries")]
    [InlineData("GET", "/api/v1/companies/5")]
    [InlineData("GET", "/api/v1/companies/members")]
    [InlineData("PUT", "/api/v1/companies/current")]
    [InlineData("POST", "/api/v1/companies/members/invite")]
    [InlineData("POST", "/api/v1/companies/mine")]
    [InlineData("GET", "/api/v1/companies/switch")]
    public async Task InvokeAsync_WhenCompanyRequiresMfaAndNotVerified_BlocksProtectedRoutesWith403MfaRequired(string method, string path)
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<UserEntity>(10L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 10L, Username = "alice", IsActive = true, Status = UserStatuses.Active });
        repoMock
            .Setup(r => r.GetAsync<CompanyEntity>(5L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyEntity { Id = 5L, Name = "Strict Firm", IsActive = true, RequireMfa = true });
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                It.IsAny<CompanyMembershipFilter>(),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyMembershipEntity { Id = 1L, CompanyId = 5L, UserId = 10L, Role = MembershipRoles.Admin, AccessLevel = "admin", IsActive = true, Status = MembershipStatuses.Active });

        bool nextCalled = false;
        UserContextMiddleware middleware = new(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        DefaultHttpContext blockedContext = CreateHttpContext(path, CreatePrincipal(10L, companyId: 5L, mfaVerified: false), method: method);
        await middleware.InvokeAsync(blockedContext, currentUserProvider, repoMock.Object);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, blockedContext.Response.StatusCode);
        blockedContext.Response.Body.Position = 0;
        using JsonDocument doc = await JsonDocument.ParseAsync(blockedContext.Response.Body);
        Assert.Equal("mfa_required", doc.RootElement.GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("POST", "/api/v1/auth/mfa/setup", false)]
    [InlineData("GET", "/api/v1/auth/me", false)]
    [InlineData("GET", "/api/health", false)]
    [InlineData("GET", "/api/v1/companies/mine", false)]
    [InlineData("POST", "/api/v1/companies/switch", false)]
    [InlineData("GET", "/api/v1/storage/entries", true)]
    public async Task InvokeAsync_WhenCompanyRequiresMfa_AllowsExemptPathsAndVerifiedSessions(string method, string path, bool mfaVerified)
    {
        CurrentUserProvider currentUserProvider = new();
        Mock<IRepository> repoMock = new();
        repoMock
            .Setup(r => r.GetAsync<UserEntity>(10L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserEntity { Id = 10L, Username = "alice", IsActive = true, Status = UserStatuses.Active });
        repoMock
            .Setup(r => r.GetAsync<CompanyEntity>(5L, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyEntity { Id = 5L, Name = "Strict Firm", IsActive = true, RequireMfa = true });
        repoMock
            .Setup(r => r.GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                It.IsAny<CompanyMembershipFilter>(),
                It.IsAny<SortOrder>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CompanyMembershipEntity { Id = 1L, CompanyId = 5L, UserId = 10L, Role = MembershipRoles.Admin, AccessLevel = "admin", IsActive = true, Status = MembershipStatuses.Active });

        bool nextCalled = false;
        UserContextMiddleware middleware = new(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        DefaultHttpContext context = CreateHttpContext(path, CreatePrincipal(10L, companyId: 5L, mfaVerified: mfaVerified), method: method);
        await middleware.InvokeAsync(context, currentUserProvider, repoMock.Object);

        Assert.True(nextCalled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }
}
