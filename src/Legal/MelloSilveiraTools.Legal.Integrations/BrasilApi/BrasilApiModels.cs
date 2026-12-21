using System.Text.Json.Serialization;

namespace MelloSilveiraTools.Legal.Integrations.BrasilApi;

/// <summary>
/// Normalized Brazilian company (CNPJ) registry payload returned by BrasilAPI.
/// </summary>
public sealed record BrasilApiCnpjResponse(
    string Cnpj,
    string RazaoSocial,
    string NomeFantasia,
    string SituacaoCadastral,
    string Email,
    string Phone,
    string ZipCode,
    string Street,
    string AddressNumber,
    string Neighborhood,
    string City,
    string State,
    IReadOnlyList<string> Partners);

/// <summary>
/// Normalized Brazilian postal code (CEP) address payload returned by BrasilAPI.
/// </summary>
public sealed record BrasilApiCepResponse(
    string ZipCode,
    string Street,
    string Neighborhood,
    string City,
    string State);

/// <summary>
/// Normalized Brazilian bank metadata returned by BrasilAPI.
/// </summary>
public sealed record BrasilApiBankResponse(
    string? Ispb,
    string Name,
    int? Code,
    string FullName);

/// <summary>
/// Normalized Brazilian national holiday entry returned by BrasilAPI.
/// </summary>
public sealed record BrasilApiHolidayResponse(
    string Date,
    string Name);

/// <summary>
/// Normalized Brazilian state (UF) metadata returned by BrasilAPI IBGE endpoints.
/// </summary>
public sealed record BrasilApiStateResponse(
    int Id,
    string Sigla,
    string Nome,
    string Region);

internal sealed record BrasilApiRawCnpj(
    [property: JsonPropertyName("cnpj")] string? Cnpj,
    [property: JsonPropertyName("razao_social")] string? RazaoSocial,
    [property: JsonPropertyName("nome_fantasia")] string? NomeFantasia,
    [property: JsonPropertyName("situacao_cadastral")] int? SituacaoCadastral,
    [property: JsonPropertyName("descricao_situacao_cadastral")] string? DescricaoSituacaoCadastral,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("ddd_telefone_1")] string? DddTelefone1,
    [property: JsonPropertyName("cep")] string? Cep,
    [property: JsonPropertyName("logradouro")] string? Logradouro,
    [property: JsonPropertyName("numero")] string? Numero,
    [property: JsonPropertyName("complemento")] string? Complemento,
    [property: JsonPropertyName("bairro")] string? Bairro,
    [property: JsonPropertyName("municipio")] string? Municipio,
    [property: JsonPropertyName("uf")] string? Uf,
    [property: JsonPropertyName("qsa")] IReadOnlyList<BrasilApiRawPartner>? Qsa);

internal sealed record BrasilApiRawPartner(
    [property: JsonPropertyName("nome_socio")] string? NomeSocio,
    [property: JsonPropertyName("qualificacao_socio")] string? QualificacaoSocio);

internal sealed record BrasilApiRawCep(
    [property: JsonPropertyName("cep")] string? Cep,
    [property: JsonPropertyName("street")] string? Street,
    [property: JsonPropertyName("neighborhood")] string? Neighborhood,
    [property: JsonPropertyName("city")] string? City,
    [property: JsonPropertyName("state")] string? State);

internal sealed record BrasilApiRawBank(
    [property: JsonPropertyName("ispb")] string? Ispb,
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("code")] int? Code,
    [property: JsonPropertyName("fullName")] string? FullName);

internal sealed record BrasilApiRawHoliday(
    [property: JsonPropertyName("date")] string? Date,
    [property: JsonPropertyName("name")] string? Name);

internal sealed record BrasilApiRawState(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("sigla")] string? Sigla,
    [property: JsonPropertyName("nome")] string? Nome,
    [property: JsonPropertyName("regiao")] BrasilApiRawRegion? Regiao);

internal sealed record BrasilApiRawRegion(
    [property: JsonPropertyName("nome")] string? Nome);
