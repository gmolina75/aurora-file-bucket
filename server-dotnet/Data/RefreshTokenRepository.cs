using Microsoft.Data.Sqlite;

namespace AuroraFileBucket.Server.Data;

/// <summary>Row of <c>refresh_tokens</c>. Only the SHA-256 hash of the token is ever stored.</summary>
public sealed class RefreshTokenRow
{
    public string TokenHash { get; init; } = string.Empty;
    public string UserEmail { get; init; } = string.Empty;
    public string ExpiresAt { get; init; } = string.Empty;
    public string? RevokedAt { get; init; }
    public string? ReplacedBy { get; init; }
}

/// <summary>Raw SQL access to <c>refresh_tokens</c>.</summary>
public sealed class RefreshTokenRepository
{
    private readonly AuroraDatabase _database;

    public RefreshTokenRepository(AuroraDatabase database) => _database = database;

    public async Task InsertAsync(string tokenHash, string userEmail, string expiresAt, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO refresh_tokens (token_hash, user_email, expires_at, revoked_at, replaced_by)
            VALUES ($token_hash, $user_email, $expires_at, NULL, NULL);
            """;
        command.Parameters.AddWithValue("$token_hash", tokenHash);
        command.Parameters.AddWithValue("$user_email", userEmail);
        command.Parameters.AddWithValue("$expires_at", expiresAt);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<RefreshTokenRow?> GetAsync(string tokenHash, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT token_hash, user_email, expires_at, revoked_at, replaced_by
            FROM refresh_tokens WHERE token_hash = $token_hash;
            """;
        command.Parameters.AddWithValue("$token_hash", tokenHash);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new RefreshTokenRow
            {
                TokenHash = reader.GetString(0),
                UserEmail = reader.GetString(1),
                ExpiresAt = reader.GetString(2),
                RevokedAt = reader.IsDBNull(3) ? null : reader.GetString(3),
                ReplacedBy = reader.IsDBNull(4) ? null : reader.GetString(4)
            }
            : null;
    }

    /// <summary>Marks a token as used (single use) and points at its replacement.</summary>
    public async Task RevokeAsync(string tokenHash, string revokedAt, string? replacedBy, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE refresh_tokens SET revoked_at = $revoked_at, replaced_by = $replaced_by
            WHERE token_hash = $token_hash;
            """;
        command.Parameters.AddWithValue("$revoked_at", revokedAt);
        command.Parameters.AddWithValue("$replaced_by", (object?)replacedBy ?? DBNull.Value);
        command.Parameters.AddWithValue("$token_hash", tokenHash);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Reuse detection: revokes every refresh token of the user.</summary>
    public async Task RevokeAllForUserAsync(string userEmail, string revokedAt, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE refresh_tokens SET revoked_at = $revoked_at
            WHERE user_email = $user_email AND revoked_at IS NULL;
            """;
        command.Parameters.AddWithValue("$revoked_at", revokedAt);
        command.Parameters.AddWithValue("$user_email", userEmail);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
