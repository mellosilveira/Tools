using Npgsql;

namespace MelloSilveiraTools.WebApi.Application.Services;

/// <summary>
/// Provides atomic multi-tenant company provisioning backed by PostgreSQL <c>SECURITY DEFINER</c> functions.
/// </summary>
public interface ITenantProvisioningService
{
    /// <summary>
    /// Atomically creates a new company tenant, adds the current authenticated user as an active <c>admin</c>,
    /// and writes an audit log entry inside a single database transaction.
    /// </summary>
    /// <param name="userId">Authenticated creator user identifier.</param>
    /// <param name="name">Legal company name.</param>
    /// <param name="tradeName">Optional trade name.</param>
    /// <param name="type">Company category (e.g., <c>escritorio_advocacia</c>).</param>
    /// <param name="industry">Optional industry descriptor.</param>
    /// <param name="description">Optional description.</param>
    /// <param name="document">Optional tax/registration document.</param>
    /// <param name="email">Optional contact email.</param>
    /// <param name="phone">Optional contact phone.</param>
    /// <param name="address">Optional physical address.</param>
    /// <param name="logoUrl">Optional logo URL.</param>
    /// <param name="plan">Subscription plan identifier.</param>
    /// <param name="requireMfa">Whether company members must verify MFA.</param>
    /// <param name="ipAddress">Optional caller IP address for audit trail.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The newly created company identifier.</returns>
    Task<long> CreateCompanyWithAdminAsync(
        long userId,
        string name,
        string? tradeName,
        string type,
        string? industry,
        string? description,
        string? document,
        string? email,
        string? phone,
        string? address,
        string? logoUrl,
        string plan,
        bool requireMfa,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Default PostgreSQL implementation of <see cref="ITenantProvisioningService"/>.
/// </summary>
/// <param name="dataSource">PostgreSQL data source.</param>
public sealed class TenantProvisioningService(NpgsqlDataSource dataSource) : ITenantProvisioningService
{
    /// <inheritdoc/>
    public async Task<long> CreateCompanyWithAdminAsync(
        long userId,
        string name,
        string? tradeName,
        string type,
        string? industry,
        string? description,
        string? document,
        string? email,
        string? phone,
        string? address,
        string? logoUrl,
        string plan,
        bool requireMfa,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        await using NpgsqlConnection connection = await dataSource.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

        await using (NpgsqlCommand setUserCommand = new("SELECT set_config('app.current_user_id', @UserId, true);", connection, transaction))
        {
            setUserCommand.Parameters.AddWithValue("UserId", userId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            await setUserCommand.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        const string sql = """
            SELECT public.create_company_with_admin(
                @Name, @TradeName, @Type, @Industry, @Description, @Document,
                @Email, @Phone, @Address, @LogoUrl, @Plan, @RequireMfa, @IpAddress
            );
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.AddWithValue("Name", name);
        command.Parameters.AddWithValue("TradeName", (object?)tradeName ?? DBNull.Value);
        command.Parameters.AddWithValue("Type", type);
        command.Parameters.AddWithValue("Industry", (object?)industry ?? DBNull.Value);
        command.Parameters.AddWithValue("Description", (object?)description ?? DBNull.Value);
        command.Parameters.AddWithValue("Document", (object?)document ?? DBNull.Value);
        command.Parameters.AddWithValue("Email", (object?)email ?? DBNull.Value);
        command.Parameters.AddWithValue("Phone", (object?)phone ?? DBNull.Value);
        command.Parameters.AddWithValue("Address", (object?)address ?? DBNull.Value);
        command.Parameters.AddWithValue("LogoUrl", (object?)logoUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("Plan", plan);
        command.Parameters.AddWithValue("RequireMfa", requireMfa);
        command.Parameters.AddWithValue("IpAddress", (object?)ipAddress ?? DBNull.Value);

        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return scalar is long companyId ? companyId : throw new InvalidOperationException("Failed to retrieve created company identifier.");
    }
}
