using MelloSilveiraTools.Core.ResiliencePipelines;
using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.RateLimiting;
using Polly.Retry;
using Polly.Timeout;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.RateLimiting;

namespace MelloSilveiraTools.Legal.Integrations.Infrastructure;

/// <summary>
/// Dedicated Polly v8 resilience pipeline for outbound legal HTTP integrations
/// (DataJud, DJEN, BrasilAPI, BCB SGS, and BYOK AI providers).
/// </summary>
public sealed class LegalHttpResiliencePipeline
{
    private static readonly ResiliencePropertyKey<string> CallerMemberKey = new("LegalCallerMemberName");
    private static readonly ResiliencePropertyKey<string> CallerFileKey = new("LegalCallerFileName");

    private readonly ResiliencePipeline<HttpResponseMessage> _pipeline;

    /// <summary>
    /// Initializes a new instance of <see cref="LegalHttpResiliencePipeline"/>.
    /// </summary>
    /// <param name="logger">Logger capturing retry, circuit-breaker, and rate-limiter events.</param>
    /// <param name="settings">Optional resilience settings; sensible transient-HTTP settings are used when omitted.</param>
    public LegalHttpResiliencePipeline(
        ILogger<LegalHttpResiliencePipeline> logger,
        ResiliencePipelineSettings? settings = null)
    {
        ResiliencePipelineSettings resolved = settings ?? new ResiliencePipelineSettings
        {
            BackoffType = DelayBackoffType.Exponential,
            DelayInMilliseconds = 300,
            MaxRetryAttempts = 2,
            UseJitter = true
        };

        RateLimiter rateLimiter = new SlidingWindowRateLimiter(new SlidingWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromSeconds(1),
            SegmentsPerWindow = 4,
            QueueLimit = 50,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        });

        ConcurrencyLimiterOptions concurrencyOptions = resolved.ConcurrencyLimiterOptions ?? new ConcurrencyLimiterOptions
        {
            PermitLimit = 50,
            QueueLimit = 50,
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst
        };

        ResiliencePipelineBuilder<HttpResponseMessage> builder = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                ShouldHandle = ShouldHandleRetryAsync,
                BackoffType = resolved.BackoffType,
                Delay = TimeSpan.FromMilliseconds(resolved.DelayInMilliseconds),
                MaxRetryAttempts = resolved.MaxRetryAttempts,
                UseJitter = resolved.UseJitter,
                OnRetry = args =>
                {
                    ResilienceProperties properties = args.Context.Properties;
                    string memberName = properties.GetValue(CallerMemberKey, string.Empty);
                    string fileName = properties.GetValue(CallerFileKey, string.Empty);
                    int attempt = args.AttemptNumber + 1;
                    HttpStatusCode? statusCode = args.Outcome.Result?.StatusCode;

                    logger.LogWarning(
                        args.Outcome.Exception,
                        "Legal HTTP retry {Attempt} on {MethodName} ({ClassName}). StatusCode: {StatusCode}, RetryDelay: {RetryDelay}",
                        attempt,
                        memberName,
                        fileName,
                        statusCode,
                        args.RetryDelay);

                    return default;
                }
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = resolved.CircuitBreakerOptions?.FailureRatio ?? 0.6,
                SamplingDuration = resolved.CircuitBreakerOptions?.SamplingDuration ?? TimeSpan.FromSeconds(30),
                MinimumThroughput = resolved.CircuitBreakerOptions?.MinimumThroughput ?? 8,
                BreakDuration = resolved.CircuitBreakerOptions?.BreakDuration ?? TimeSpan.FromSeconds(15),
                ShouldHandle = ShouldHandleCircuitBreakerAsync,
                OnOpened = args =>
                {
                    logger.LogWarning(
                        args.Outcome.Exception,
                        "Legal HTTP circuit breaker opened for {BreakDuration}.",
                        args.BreakDuration);
                    return default;
                },
                OnClosed = _ =>
                {
                    logger.LogInformation("Legal HTTP circuit breaker closed.");
                    return default;
                },
                OnHalfOpened = _ =>
                {
                    logger.LogInformation("Legal HTTP circuit breaker half-opened.");
                    return default;
                }
            })
            .AddConcurrencyLimiter(concurrencyOptions)
            .AddRateLimiter(resolved.RateLimiterOptions ?? new RateLimiterStrategyOptions
            {
                Name = "legal-http-rate-limiter",
                RateLimiter = args => rateLimiter.AcquireAsync(1, args.Context.CancellationToken),
                OnRejected = _ =>
                {
                    logger.LogWarning("Legal HTTP request rejected by rate limiter.");
                    return default;
                }
            });

        _pipeline = builder.Build();
    }

    /// <summary>
    /// Executes an outbound HTTP operation through the resilience pipeline.
    /// </summary>
    /// <param name="operation">Delegate performing the HTTP call.</param>
    /// <param name="callerMemberName">Automatically populated caller member name for diagnostics.</param>
    /// <param name="callerFilePath">Automatically populated caller source path for diagnostics.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The <see cref="HttpResponseMessage"/> produced by <paramref name="operation"/>.</returns>
    public async ValueTask<HttpResponseMessage> ExecuteAsync(
        Func<CancellationToken, ValueTask<HttpResponseMessage>> operation,
        [CallerMemberName] string callerMemberName = "",
        [CallerFilePath] string callerFilePath = "",
        CancellationToken cancellationToken = default)
    {
        ResilienceContext context = ResilienceContextPool.Shared.Get(cancellationToken);

        try
        {
            context.Properties.Set(CallerMemberKey, callerMemberName);
            context.Properties.Set(CallerFileKey, Path.GetFileNameWithoutExtension(callerFilePath));
            return await _pipeline.ExecuteAsync(
                static (ctx, state) => state(ctx.CancellationToken),
                context,
                operation).ConfigureAwait(false);
        }
        finally
        {
            ResilienceContextPool.Shared.Return(context);
        }
    }

    private static ValueTask<bool> ShouldHandleRetryAsync(RetryPredicateArguments<HttpResponseMessage> args)
    {
        bool shouldRetry = IsTransientOutcome(args.Outcome, args.Context.CancellationToken);
        return ValueTask.FromResult(shouldRetry);
    }

    private static ValueTask<bool> ShouldHandleCircuitBreakerAsync(CircuitBreakerPredicateArguments<HttpResponseMessage> args)
    {
        bool shouldBreak = IsTransientOutcome(args.Outcome, args.Context.CancellationToken);
        return ValueTask.FromResult(shouldBreak);
    }

    private static bool IsTransientOutcome(Outcome<HttpResponseMessage> outcome, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
            return false;

        if (outcome.Exception is not null)
        {
            return outcome.Exception is HttpRequestException
                or TimeoutRejectedException
                or TaskCanceledException;
        }

        HttpResponseMessage? response = outcome.Result;
        if (response is null)
            return false;

        return response.StatusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout;
    }
}
