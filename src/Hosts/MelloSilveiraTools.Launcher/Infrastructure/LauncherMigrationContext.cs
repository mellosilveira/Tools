namespace MelloSilveiraTools.Launcher.Infrastructure;

/// <summary>
/// Defines the contextual scopes passed to <c>MelloSilveiraTools.Database.Migrator</c>.
/// </summary>
public enum LauncherMigrationContext
{
    /// <summary>
    /// Executes all migration scripts across every domain context (Common, Optimizations, Plugins, Legal).
    /// </summary>
    All = 0,

    /// <summary>
    /// Executes common baseline migrations only (<c>users</c>, <c>storage_entry_metadata</c>).
    /// </summary>
    Common = 1,

    /// <summary>
    /// Executes experimental data, constitutive modeling, and parametric sweep migrations (includes Common as a prerequisite).
    /// </summary>
    Optimizations = 2,

    /// <summary>
    /// Executes dynamic plugin cache and submission migrations.
    /// </summary>
    Plugins = 3,

    /// <summary>
    /// Executes legal practice management, CRM, documents, finance, settings, and training migrations (includes Common as a prerequisite).
    /// </summary>
    Legal = 4
}
