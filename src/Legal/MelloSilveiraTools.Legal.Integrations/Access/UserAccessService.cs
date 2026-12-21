using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Integrations.Infrastructure;
using Npgsql;
using NpgsqlTypes;
using System.Globalization;
using System.Text.Json;

namespace MelloSilveiraTools.Legal.Integrations.Access;

/// <summary>
/// Thread-safe, Native AOT-compatible transactional user access service coordinating
/// <c>company_memberships</c>, <c>user_access_levels</c>, <c>clients.portal_user_id</c>, and <c>audit_logs</c>.
/// </summary>
/// <param name="repository">Repository executing validations and single-attempt ACID transactions.</param>
/// <param name="timeProvider">Mandatory clock abstraction for timestamps.</param>
public sealed class UserAccessService(
    IRepository repository,
    TimeProvider timeProvider) : IUserAccessService
{
    /// <inheritdoc/>
    public async Task<Result<SetUserAccessResponse>> SetUserAccessAsync(
        SetUserAccessRequest request,
        long actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (request.CompanyId <= 0)
            return Result.CreateBadRequest("Identificador de empresa inválido.");

        if (request.UserId <= 0)
            return Result.CreateBadRequest("user_id é obrigatório.");

        if (request.Role is not null && !UserAccessConstants.ValidRoles.Contains(request.Role, StringComparer.Ordinal))
            return Result.CreateBadRequest("Perfil de acesso inválido.");

        if (request.Status is not null && !UserAccessConstants.ValidStatuses.Contains(request.Status, StringComparer.Ordinal))
            return Result.CreateBadRequest("Status de associação inválido.");

        List<string>? normalizedLevels = null;
        if (request.AllowedLevels is not null)
        {
            normalizedLevels = [];
            foreach (string level in request.AllowedLevels)
            {
                if (UserAccessConstants.ValidConfidentialityLevels.Contains(level, StringComparer.Ordinal)
                    && !normalizedLevels.Contains(level, StringComparer.Ordinal))
                {
                    normalizedLevels.Add(level);
                }
            }

            if (normalizedLevels.Count == 0)
                return Result.CreateBadRequest("Níveis de confidencialidade inválidos.");
        }

        bool hasUpdates = request.Role is not null
            || request.AccessLevel is not null
            || request.PermissionsJson is not null
            || request.Status is not null
            || request.IsActive.HasValue
            || normalizedLevels is not null
            || request.LinkedClientId.HasValue;

        if (!hasUpdates)
            return Result.CreateBadRequest("Nenhum campo válido para atualizar.");

        bool userExists = await repository.ExistAsync<UserEntity>(request.UserId, cancellationToken).ConfigureAwait(false);
        if (!userExists)
            return Result.CreateNotFound("Usuário não encontrado.");

        bool companyExists = await repository.ExistAsync<CompanyEntity>(request.CompanyId, cancellationToken).ConfigureAwait(false);
        if (!companyExists)
            return Result.CreateBadRequest("Empresa inválida.");

        if (request.LinkedClientId.HasValue && request.LinkedClientId.Value > 0)
        {
            ClientEntity? client = await repository.GetAsync<ClientEntity>(request.LinkedClientId.Value, cancellationToken).ConfigureAwait(false);
            if (client is null || client.CompanyId != request.CompanyId || client.IsDeleted)
                return Result.CreateBadRequest("Cliente inválido.");
        }

        CompanyMembershipFilter membershipFilter = new() { CompanyId = request.CompanyId, UserId = request.UserId };
        CompanyMembershipEntity? existingMembership = await repository
            .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(membershipFilter, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        string resolvedRole = request.Role ?? existingMembership?.Role ?? MembershipRoles.Advogado;
        string resolvedAccessLevel = request.AccessLevel ?? existingMembership?.AccessLevel ?? resolvedRole;
        string? resolvedPermissions = request.PermissionsJson ?? existingMembership?.PermissionsJson;
        string resolvedStatus = request.Status ?? existingMembership?.Status ?? MembershipStatuses.Active;
        bool resolvedIsActive = request.IsActive ?? existingMembership?.IsActive ?? true;
        DateTimeOffset now = timeProvider.GetUtcNow();

        SetUserAccessResponse response = await repository.ExecuteInTransactionAsync(
            async (connection, transaction, ct) =>
            {
                long membershipId = await UpsertMembershipAsync(
                    connection,
                    transaction,
                    request.CompanyId,
                    request.UserId,
                    resolvedRole,
                    resolvedAccessLevel,
                    resolvedPermissions,
                    resolvedStatus,
                    resolvedIsActive,
                    now,
                    ct).ConfigureAwait(false);

                if (normalizedLevels is not null)
                {
                    string levelsJson = JsonSerializer.Serialize(normalizedLevels, LegalIntegrationsJsonContext.Default.ListString);
                    await UpsertUserAccessLevelsAsync(
                        connection,
                        transaction,
                        request.CompanyId,
                        request.UserId,
                        levelsJson,
                        actorUserId > 0 ? actorUserId : null,
                        request.Notes,
                        now,
                        ct).ConfigureAwait(false);
                }

                long? linkedClientId = null;
                if (request.LinkedClientId.HasValue)
                {
                    await ClearPreviousClientLinksAsync(connection, transaction, request.CompanyId, request.UserId, ct).ConfigureAwait(false);
                    if (request.LinkedClientId.Value > 0)
                    {
                        await LinkClientPortalUserAsync(connection, transaction, request.CompanyId, request.LinkedClientId.Value, request.UserId, ct).ConfigureAwait(false);
                        linkedClientId = request.LinkedClientId.Value;
                    }
                }

                UserAccessAuditDetails details = new(
                    request.UserId,
                    resolvedRole,
                    resolvedAccessLevel,
                    resolvedStatus,
                    normalizedLevels,
                    linkedClientId);
                string detailsJson = JsonSerializer.Serialize(details, LegalIntegrationsJsonContext.Default.UserAccessAuditDetails);

                await InsertAuditLogAsync(
                    connection,
                    transaction,
                    request.CompanyId,
                    actorUserId > 0 ? actorUserId : null,
                    membershipId.ToString(CultureInfo.InvariantCulture),
                    detailsJson,
                    request.IpAddress,
                    now,
                    ct).ConfigureAwait(false);

                return new SetUserAccessResponse(
                    membershipId,
                    request.CompanyId,
                    request.UserId,
                    resolvedRole,
                    resolvedAccessLevel,
                    resolvedPermissions,
                    resolvedStatus,
                    resolvedIsActive,
                    normalizedLevels,
                    linkedClientId);
            },
            cancellationToken).ConfigureAwait(false);

        return Result.CreateSuccessOk(response);
    }

    private static async Task<long> UpsertMembershipAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long userId,
        string role,
        string accessLevel,
        string? permissionsJson,
        string status,
        bool isActive,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO company_memberships (creation_timestamp, company_id, user_id, role, access_level, permissions_json, status, is_active)
            VALUES (@CreationTimestamp, @CompanyId, @UserId, @Role, @AccessLevel, @PermissionsJson, @Status, @IsActive)
            ON CONFLICT (company_id, user_id) DO UPDATE SET
                role = EXCLUDED.role,
                access_level = EXCLUDED.access_level,
                permissions_json = EXCLUDED.permissions_json,
                status = EXCLUDED.status,
                is_active = EXCLUDED.is_active
            RETURNING id;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId });
        command.Parameters.Add(new NpgsqlParameter("Role", NpgsqlDbType.Text) { Value = role });
        command.Parameters.Add(new NpgsqlParameter("AccessLevel", NpgsqlDbType.Text) { Value = accessLevel });
        command.Parameters.Add(new NpgsqlParameter("PermissionsJson", NpgsqlDbType.Text) { Value = (object?)permissionsJson ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Status", NpgsqlDbType.Text) { Value = status });
        command.Parameters.Add(new NpgsqlParameter("IsActive", NpgsqlDbType.Boolean) { Value = isActive });

        object? scalar = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        return Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
    }

    private static async Task UpsertUserAccessLevelsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long userId,
        string accessLevelsJson,
        long? grantedByUserId,
        string? notes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO user_access_levels (creation_timestamp, company_id, user_id, access_levels_json, granted_by_user_id, notes)
            VALUES (@CreationTimestamp, @CompanyId, @UserId, @AccessLevelsJson, @GrantedByUserId, @Notes)
            ON CONFLICT (company_id, user_id) DO UPDATE SET
                access_levels_json = EXCLUDED.access_levels_json,
                granted_by_user_id = EXCLUDED.granted_by_user_id,
                notes = EXCLUDED.notes;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId });
        command.Parameters.Add(new NpgsqlParameter("AccessLevelsJson", NpgsqlDbType.Text) { Value = accessLevelsJson });
        command.Parameters.Add(new NpgsqlParameter("GrantedByUserId", NpgsqlDbType.Bigint) { Value = (object?)grantedByUserId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("Notes", NpgsqlDbType.Text) { Value = (object?)notes ?? DBNull.Value });

        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task ClearPreviousClientLinksAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long userId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE clients
            SET portal_user_id = NULL
            WHERE company_id = @CompanyId AND portal_user_id = @UserId;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task LinkClientPortalUserAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long clientId,
        long userId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE clients
            SET portal_user_id = @UserId
            WHERE company_id = @CompanyId AND id = @ClientId;
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("ClientId", NpgsqlDbType.Bigint) { Value = clientId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = userId });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task InsertAuditLogAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long companyId,
        long? actorUserId,
        string entityId,
        string detailsJson,
        string? ipAddress,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO audit_logs (creation_timestamp, company_id, user_id, action, entity_name, entity_id, details_json, ip_address)
            VALUES (@CreationTimestamp, @CompanyId, @UserId, 'set_user_access', 'company_memberships', @EntityId, @DetailsJson, @IpAddress);
            """;

        await using NpgsqlCommand command = new(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter("CreationTimestamp", NpgsqlDbType.TimestampTz) { Value = now });
        command.Parameters.Add(new NpgsqlParameter("CompanyId", NpgsqlDbType.Bigint) { Value = companyId });
        command.Parameters.Add(new NpgsqlParameter("UserId", NpgsqlDbType.Bigint) { Value = (object?)actorUserId ?? DBNull.Value });
        command.Parameters.Add(new NpgsqlParameter("EntityId", NpgsqlDbType.Text) { Value = entityId });
        command.Parameters.Add(new NpgsqlParameter("DetailsJson", NpgsqlDbType.Text) { Value = detailsJson });
        command.Parameters.Add(new NpgsqlParameter("IpAddress", NpgsqlDbType.Text) { Value = (object?)ipAddress ?? DBNull.Value });
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }
}
