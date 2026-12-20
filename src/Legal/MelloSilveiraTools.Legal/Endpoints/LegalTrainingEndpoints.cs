using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Services;
using MelloSilveiraTools.Legal.Training.Entities;
using MelloSilveiraTools.Legal.Training.Filters;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.Legal.Endpoints;

/// <summary>
/// Maps optional legal exam training and study endpoints under <c>/api/v1/legal/training/...</c>.
/// Registered strictly when <c>enableTraining</c> is <see langword="true"/>.
/// </summary>
public static class LegalTrainingEndpoints
{
    /// <summary>
    /// Maps all exam training CRUD, bulk import, leaderboard, and server-evaluated session answer endpoints.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalTrainingEndpoints(this IEndpointRouteBuilder builder)
    {
        builder.MapLegalCrud<ExamContestEntity, ExamContestFilter>(
            "/api/v1/legal/training/contests",
            "exam contest",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyAdmin);

        RouteGroupBuilder questionsGroup = builder.MapLegalCrud<QuestionEntity, QuestionFilter>(
            "/api/v1/legal/training/questions",
            "training question",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyAdmin,
            mapPagedGet: false);

        questionsGroup
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                string? subject,
                string? difficulty,
                long? examContestId,
                string? search,
                bool? includeInactive,
                [AsParameters] Pagination pagination) => await queryService
                .GetQuestionsAsync(subject, difficulty, examContestId, search, includeInactive ?? false, pagination, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<PagedResult<QuestionWithOptionsDto>>(StatusCodes.Status200OK)
            .WithName("LegalTrainingReadPaged_QuestionsJoined")
            .WithSummary("Retrieves paginated exam questions joined with parent contest names and ordered options.");

        questionsGroup
            .MapPost("/import", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                [FromBody] BulkImportQuestionsRequest request) => await queryService
                .ImportQuestionsAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
            .Produces<Result<BulkImportQuestionsResponse>>(StatusCodes.Status201Created)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalTrainingImportQuestions")
            .WithSummary("Atomically bulk-imports exam training questions, objective options, and discursive rubrics.");

        builder.MapLegalCrud<QuestionOptionEntity, QuestionOptionFilter>(
            "/api/v1/legal/training/question-options",
            "question option",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyAdmin);

        builder.MapLegalCrud<QuestionAnswerEntity, QuestionAnswerFilter>(
            "/api/v1/legal/training/answers",
            "question answer",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyMember);

        builder.MapLegalCrud<StudyTrailEntity, StudyTrailFilter>(
            "/api/v1/legal/training/trails",
            "study trail",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyAdmin);

        builder.MapLegalCrud<UserProgressEntity, UserProgressFilter>(
            "/api/v1/legal/training/progress",
            "user progress",
            "Legal - Training",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyMember);

        RouteGroupBuilder trainingGroup = builder.MapGroup("/api/v1/legal/training").WithTags("Legal - Training");

        trainingGroup
            .MapGet("/leaderboard", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                int? limit) => await queryService
                .GetTrainingLeaderboardAsync(limit ?? 20, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<IReadOnlyList<TrainingLeaderboardEntryDto>>>(StatusCodes.Status200OK)
            .WithName("LegalTrainingLeaderboard")
            .WithSummary("Returns the exam training leaderboard ordered by total XP.");

        trainingGroup
            .MapPost("/sessions/answer", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                [FromBody] SubmitTrainingAnswerRequest request) => await queryService
                .SubmitTrainingAnswerAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<SubmitTrainingAnswerResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalTrainingSubmitAnswer")
            .WithSummary("Evaluates an answer server-side and records question_answers and user_progress atomically.");

        return builder;
    }
}
