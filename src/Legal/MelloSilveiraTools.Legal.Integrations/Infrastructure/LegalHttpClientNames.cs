namespace MelloSilveiraTools.Legal.Integrations.Infrastructure;

/// <summary>
/// Named <see cref="HttpClient"/> identifiers registered by <c>MelloSilveiraTools.Legal.Integrations</c>.
/// </summary>
public static class LegalHttpClientNames
{
    /// <summary>
    /// Named client for BYOK AI provider calls.
    /// </summary>
    public const string AiGateway = "Legal.AiGateway";

    /// <summary>
    /// Named client for Banco Central do Brasil SGS API calls.
    /// </summary>
    public const string Bcb = "Legal.Bcb";

    /// <summary>
    /// Named client for BrasilAPI calls.
    /// </summary>
    public const string BrasilApi = "Legal.BrasilApi";

    /// <summary>
    /// Named client for CNJ DataJud ElasticSearch API calls.
    /// </summary>
    public const string Datajud = "Legal.Datajud";

    /// <summary>
    /// Named client for CNJ DJEN communications API calls.
    /// </summary>
    public const string Djen = "Legal.Djen";

    /// <summary>
    /// Named client for Stone Open Banking read-only API calls.
    /// </summary>
    public const string StoneBanking = "Legal.StoneBanking";

    /// <summary>
    /// Named client for Pagar.me API V5 payment charge and subscription calls.
    /// </summary>
    public const string PagarMe = "Legal.PagarMe";
}
