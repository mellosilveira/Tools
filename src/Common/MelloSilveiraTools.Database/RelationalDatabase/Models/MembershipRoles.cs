namespace MelloSilveiraTools.Database.RelationalDatabase.Models;

/// <summary>
/// Canonical tenant roles permitted by the <c>ck_company_memberships_role</c> constraint on the <c>company_memberships</c> table.
/// </summary>
public static class MembershipRoles
{
    /// <summary>
    /// Company administrator with tenant management privileges.
    /// </summary>
    public const string Admin = "admin";

    /// <summary>
    /// Managing partner with company-level administrative privileges.
    /// </summary>
    public const string Socio = "socio";

    /// <summary>
    /// Internal lawyer role.
    /// </summary>
    public const string Advogado = "advogado";

    /// <summary>
    /// Intern role with scoped operational access.
    /// </summary>
    public const string Estagiario = "estagiario";

    /// <summary>
    /// Finance team role.
    /// </summary>
    public const string Financeiro = "financeiro";

    /// <summary>
    /// Administrative secretariat role.
    /// </summary>
    public const string Secretaria = "secretaria";

    /// <summary>
    /// External client portal role with restricted tenant visibility.
    /// </summary>
    public const string Cliente = "cliente";

    /// <summary>
    /// Academic studies administrator role for educational or research workspaces.
    /// </summary>
    public const string AdminEstudos = "admin_estudos";

    /// <summary>
    /// Student role with scoped learning or research access.
    /// </summary>
    public const string Estudante = "estudante";
}
