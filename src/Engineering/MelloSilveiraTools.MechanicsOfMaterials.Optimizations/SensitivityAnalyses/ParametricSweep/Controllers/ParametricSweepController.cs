using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.GetModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.Process;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.ProcessFromExperimentalData;
using MelloSilveiraTools.WebApi.Application.Controllers;
using MelloSilveiraTools.WebApi.Application.Endpoints;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Controllers;

/// <summary>
/// Exposes HTTP endpoints for executing Parametric Sweep sensitivity analyses and streaming real-time pipeline progress.
/// File artifact queries and downloads are centralized in <see cref="StorageEntryMetadataController"/>.
/// </summary>
[ApiController]
[Route("api/v1/engineering/parametric-sweeps")]
public class ParametricSweepController(ILogger<ParametricSweepController> logger) : ControllerBase
{
    [HttpGet("models")]
    [ProducesResponseType(typeof(ListedResult<ParametricSweepModelMetadata>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetModels(
        [FromServices] GetParametricSweepModelsCommand command,
        CancellationToken cancellationToken = default)
        => await command.ExecuteAsync(cancellationToken).BuildHttpResponseAsync().ConfigureAwait(false);

    [HttpPost("process")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Process(
        [FromServices] ExecuteParametricSweepPipeline command,
        [FromBody] ExecuteParametricSweepPipelineRequest request,
        CancellationToken cancellationToken = default)
        => await command.ExecuteAsync(request, cancellationToken).BuildHttpResponseAsync().ConfigureAwait(false);

    [HttpPost("process-from-experimental-data")]
    [Produces("application/x-ndjson")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ProcessFromExperimentalData(
        [FromServices] ExecuteParametricSweepFromExperimentalDataCommand command,
        [FromBody] ExecuteParametricSweepFromExperimentalDataRequest request,
        CancellationToken cancellationToken = default)
    {
        Result<IAsyncEnumerable<string>> result = await command.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
            return result.BuildHttpResponse();

        // Sets the HTTP StatusCode as 202 Accepted to indicate that the request has been accepted for processing, but the processing has not been completed yet.
        HttpContext.Response.StatusCode = StatusCodes.Status202Accepted;
        await result.Data!.WriteNdjsonAsync(HttpContext, logger, "Progress for parametric sweep pipelines", cancellationToken).ConfigureAwait(false);
        return Empty;
    }
}
