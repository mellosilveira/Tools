namespace MelloSilveiraTools.Legal;

/// <summary>
/// Configuration settings controlling optional features in <c>MelloSilveiraTools.Legal</c>.
/// </summary>
public sealed record LegalSettings
{
    /// <summary>
    /// Enables optional legal exam training and study module registrations. Defaults to <see langword="false"/>.
    /// </summary>
    public bool EnableTraining { get; init; }
}
