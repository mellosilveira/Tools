using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.Datajud;

/// <summary>
/// Request payload for querying a lawsuit on the CNJ DataJud ElasticSearch API.
/// </summary>
public sealed record DatajudQueryRequest
{
    /// <summary>Unified CNJ lawsuit number (formatted or 20 raw digits).</summary>
    public required string CnjNumber { get; init; }

    /// <summary>Optional manual court index alias override (e.g. <c>tjsp</c> or <c>api_publica_tjsp</c>).</summary>
    public string? Alias { get; init; }
}

/// <summary>
/// Normalized lawsuit movement returned by DataJud.
/// </summary>
public sealed record DatajudMovementDto(
    string Code,
    string Name,
    DateTimeOffset Date,
    string Complements,
    string Hash);

/// <summary>
/// Result payload returned by <c>IDatajudService.QueryByCnjAsync</c>.
/// </summary>
public sealed record DatajudQueryResponse(
    bool Found,
    string Alias,
    string Tribunal,
    string? NumeroProcesso,
    string? Classe,
    string? OrgaoJulgador,
    IReadOnlyList<string> Assuntos,
    string? DataAjuizamento,
    string? Grau,
    string? LastUpdate,
    IReadOnlyList<DatajudMovementDto> Movements,
    string? Message = null);

/// <summary>
/// Resolved CNJ court alias and label derived from a 20-digit CNJ lawsuit number.
/// </summary>
public readonly record struct DatajudTribunalResolution(string Alias, string Label);

internal sealed record DatajudSearchRequest(
    [property: JsonPropertyName("size")] int Size,
    [property: JsonPropertyName("query")] DatajudMatchQuery Query);

internal sealed record DatajudMatchQuery(
    [property: JsonPropertyName("match")] DatajudNumeroProcessoMatch Match);

internal sealed record DatajudNumeroProcessoMatch(
    [property: JsonPropertyName("numeroProcesso")] string NumeroProcesso);
