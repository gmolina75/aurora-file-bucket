using Microsoft.Data.Sqlite;

namespace AuroraFileBucket.Server.Data;

/// <summary>Row of <c>upload_sessions</c>.</summary>
public sealed record UploadSessionRow
{
    public string UploadId { get; init; } = string.Empty;
    public string VaultSlug { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public long TotalBytes { get; init; }
    public long ChunkSize { get; init; }
    public int TotalParts { get; init; }
    public string? ExpectedSha256 { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? ClientId { get; init; }
    public string? ClientPlatform { get; init; }
    public string? VaultPath { get; init; }
    public string? FinalSha256 { get; init; }
    public string? ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }
    public string StartedAt { get; init; } = string.Empty;
    public string ExpiresAt { get; init; } = string.Empty;
    public string? CompletedAt { get; init; }
}

/// <summary>Row of <c>upload_parts</c>.</summary>
public sealed record UploadPartRow
{
    public string UploadId { get; init; } = string.Empty;
    public int PartNumber { get; init; }
    public long RawOffset { get; init; }
    public long RawSize { get; init; }
    public long CompressedSize { get; init; }
    public string Compression { get; init; } = string.Empty;
    public string ChunkSha256 { get; init; } = string.Empty;
    public string? RawSha256 { get; init; }
    public string ConfirmedAt { get; init; } = string.Empty;
}

/// <summary>Raw SQL access to the upload session and upload part tables.</summary>
public sealed class UploadRepository
{
    private readonly AuroraDatabase _database;

    public UploadRepository(AuroraDatabase database) => _database = database;

    private const string SessionColumns = """
        upload_id, vault_slug, file_name, total_bytes, chunk_size, total_parts, expected_sha256,
        status, client_id, client_platform, vault_path, final_sha256, error_code, error_message,
        started_at, expires_at, completed_at
        """;

    public async Task<UploadSessionRow?> GetSessionAsync(string uploadId, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SessionColumns} FROM upload_sessions WHERE upload_id = $uploadId;";
        command.Parameters.AddWithValue("$uploadId", uploadId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadSession(reader) : null;
    }

    public async Task InsertSessionAsync(UploadSessionRow row, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO upload_sessions (
              upload_id, vault_slug, file_name, total_bytes, chunk_size, total_parts, expected_sha256,
              status, client_id, client_platform, vault_path, final_sha256, error_code, error_message,
              started_at, expires_at, completed_at)
            VALUES (
              $upload_id, $vault_slug, $file_name, $total_bytes, $chunk_size, $total_parts, $expected_sha256,
              $status, $client_id, $client_platform, NULL, NULL, NULL, NULL,
              $started_at, $expires_at, NULL);
            """;
        command.Parameters.AddWithValue("$upload_id", row.UploadId);
        command.Parameters.AddWithValue("$vault_slug", row.VaultSlug);
        command.Parameters.AddWithValue("$file_name", row.FileName);
        command.Parameters.AddWithValue("$total_bytes", row.TotalBytes);
        command.Parameters.AddWithValue("$chunk_size", row.ChunkSize);
        command.Parameters.AddWithValue("$total_parts", row.TotalParts);
        command.Parameters.AddWithValue("$expected_sha256", (object?)row.ExpectedSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$status", row.Status);
        command.Parameters.AddWithValue("$client_id", (object?)row.ClientId ?? DBNull.Value);
        command.Parameters.AddWithValue("$client_platform", (object?)row.ClientPlatform ?? DBNull.Value);
        command.Parameters.AddWithValue("$started_at", row.StartedAt);
        command.Parameters.AddWithValue("$expires_at", row.ExpiresAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UploadPartRow>> GetPartsAsync(string uploadId, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT upload_id, part_number, raw_offset, raw_size, compressed_size, compression,
                   chunk_sha256, raw_sha256, confirmed_at
            FROM upload_parts WHERE upload_id = $uploadId ORDER BY part_number ASC;
            """;
        command.Parameters.AddWithValue("$uploadId", uploadId);

        var parts = new List<UploadPartRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            parts.Add(new UploadPartRow
            {
                UploadId = reader.GetString(0),
                PartNumber = reader.GetInt32(1),
                RawOffset = reader.GetInt64(2),
                RawSize = reader.GetInt64(3),
                CompressedSize = reader.GetInt64(4),
                Compression = reader.GetString(5),
                ChunkSha256 = reader.GetString(6),
                RawSha256 = reader.IsDBNull(7) ? null : reader.GetString(7),
                ConfirmedAt = reader.GetString(8)
            });
        }

        return parts;
    }

    public async Task<UploadPartRow?> GetPartAsync(string uploadId, int partNumber, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT upload_id, part_number, raw_offset, raw_size, compressed_size, compression,
                   chunk_sha256, raw_sha256, confirmed_at
            FROM upload_parts WHERE upload_id = $uploadId AND part_number = $partNumber;
            """;
        command.Parameters.AddWithValue("$uploadId", uploadId);
        command.Parameters.AddWithValue("$partNumber", partNumber);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? new UploadPartRow
            {
                UploadId = reader.GetString(0),
                PartNumber = reader.GetInt32(1),
                RawOffset = reader.GetInt64(2),
                RawSize = reader.GetInt64(3),
                CompressedSize = reader.GetInt64(4),
                Compression = reader.GetString(5),
                ChunkSha256 = reader.GetString(6),
                RawSha256 = reader.IsDBNull(7) ? null : reader.GetString(7),
                ConfirmedAt = reader.GetString(8)
            }
            : null;
    }

    /// <summary>Inserts or replaces the confirmation of one part.</summary>
    public async Task UpsertPartAsync(UploadPartRow row, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO upload_parts (
              upload_id, part_number, raw_offset, raw_size, compressed_size, compression,
              chunk_sha256, raw_sha256, confirmed_at)
            VALUES (
              $upload_id, $part_number, $raw_offset, $raw_size, $compressed_size, $compression,
              $chunk_sha256, $raw_sha256, $confirmed_at)
            ON CONFLICT(upload_id, part_number) DO UPDATE SET
              raw_offset = excluded.raw_offset,
              raw_size = excluded.raw_size,
              compressed_size = excluded.compressed_size,
              compression = excluded.compression,
              chunk_sha256 = excluded.chunk_sha256,
              raw_sha256 = excluded.raw_sha256,
              confirmed_at = excluded.confirmed_at;
            """;
        command.Parameters.AddWithValue("$upload_id", row.UploadId);
        command.Parameters.AddWithValue("$part_number", row.PartNumber);
        command.Parameters.AddWithValue("$raw_offset", row.RawOffset);
        command.Parameters.AddWithValue("$raw_size", row.RawSize);
        command.Parameters.AddWithValue("$compressed_size", row.CompressedSize);
        command.Parameters.AddWithValue("$compression", row.Compression);
        command.Parameters.AddWithValue("$chunk_sha256", row.ChunkSha256);
        command.Parameters.AddWithValue("$raw_sha256", (object?)row.RawSha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$confirmed_at", row.ConfirmedAt);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Removes the confirmation of a part (used when a transfer was interrupted).</summary>
    public async Task DeletePartAsync(string uploadId, int partNumber, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM upload_parts WHERE upload_id = $uploadId AND part_number = $partNumber;";
        command.Parameters.AddWithValue("$uploadId", uploadId);
        command.Parameters.AddWithValue("$partNumber", partNumber);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SetStatusAsync(string uploadId, string status, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE upload_sessions SET status = $status WHERE upload_id = $uploadId;";
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$uploadId", uploadId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task SetExpectedSha256Async(string uploadId, string? sha256, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = "UPDATE upload_sessions SET expected_sha256 = $sha WHERE upload_id = $uploadId;";
        command.Parameters.AddWithValue("$sha", (object?)sha256 ?? DBNull.Value);
        command.Parameters.AddWithValue("$uploadId", uploadId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkReadyAsync(string uploadId, string vaultPath, string finalSha256, string completedAt, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE upload_sessions
            SET status = 'READY', vault_path = $vault_path, final_sha256 = $final_sha256,
                completed_at = $completed_at, error_code = NULL, error_message = NULL
            WHERE upload_id = $upload_id;
            """;
        command.Parameters.AddWithValue("$vault_path", vaultPath);
        command.Parameters.AddWithValue("$final_sha256", finalSha256);
        command.Parameters.AddWithValue("$completed_at", completedAt);
        command.Parameters.AddWithValue("$upload_id", uploadId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkFailedAsync(string uploadId, string errorCode, string errorMessage, string completedAt, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE upload_sessions
            SET status = 'FAILED', error_code = $error_code, error_message = $error_message, completed_at = $completed_at
            WHERE upload_id = $upload_id;
            """;
        command.Parameters.AddWithValue("$error_code", errorCode);
        command.Parameters.AddWithValue("$error_message", errorMessage);
        command.Parameters.AddWithValue("$completed_at", completedAt);
        command.Parameters.AddWithValue("$upload_id", uploadId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkExpiredAsync(string uploadId, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE upload_sessions
            SET status = 'EXPIRED', error_code = 'expired', error_message = 'Session expired after inactivity.'
            WHERE upload_id = $upload_id;
            """;
        command.Parameters.AddWithValue("$upload_id", uploadId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Sessions still accepting parts, oldest first.</summary>
    public async Task<IReadOnlyList<UploadSessionRow>> GetStaleActiveSessionsAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SessionColumns} FROM upload_sessions
            WHERE status IN ('INIT', 'UPLOADING', 'ASSEMBLING') AND started_at < $cutoff
            ORDER BY started_at ASC;
            """;
        command.Parameters.AddWithValue("$cutoff", cutoff.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture));

        var rows = new List<UploadSessionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(ReadSession(reader));
        }

        return rows;
    }

    /// <summary>Every session, newest first (admin console).</summary>
    public async Task<IReadOnlyList<UploadSessionRow>> ListSessionsAsync(int limit, CancellationToken cancellationToken)
    {
        await using var connection = _database.Open();
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {SessionColumns} FROM upload_sessions
            ORDER BY started_at DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);

        var rows = new List<UploadSessionRow>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            rows.Add(ReadSession(reader));
        }

        return rows;
    }

    private static UploadSessionRow ReadSession(Microsoft.Data.Sqlite.SqliteDataReader reader)
    {
        return new UploadSessionRow
        {
            UploadId = reader.GetString(0),
            VaultSlug = reader.GetString(1),
            FileName = reader.GetString(2),
            TotalBytes = reader.GetInt64(3),
            ChunkSize = reader.GetInt64(4),
            TotalParts = reader.GetInt32(5),
            ExpectedSha256 = reader.IsDBNull(6) ? null : reader.GetString(6),
            Status = reader.GetString(7),
            ClientId = reader.IsDBNull(8) ? null : reader.GetString(8),
            ClientPlatform = reader.IsDBNull(9) ? null : reader.GetString(9),
            VaultPath = reader.IsDBNull(10) ? null : reader.GetString(10),
            FinalSha256 = reader.IsDBNull(11) ? null : reader.GetString(11),
            ErrorCode = reader.IsDBNull(12) ? null : reader.GetString(12),
            ErrorMessage = reader.IsDBNull(13) ? null : reader.GetString(13),
            StartedAt = reader.GetString(14),
            ExpiresAt = reader.GetString(15),
            CompletedAt = reader.IsDBNull(16) ? null : reader.GetString(16)
        };
    }
}
