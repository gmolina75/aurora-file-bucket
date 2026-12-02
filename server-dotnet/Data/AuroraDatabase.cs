using Microsoft.Data.Sqlite;

namespace AuroraFileBucket.Server.Data;

/// <summary>
/// SQLite access for the receiver. The schema is the normative one from
/// <c>docs/PROTOCOL.md</c> section 3.1, created verbatim (IF NOT EXISTS) at startup.
/// WAL is enabled so the assembly worker can read while requests write.
/// </summary>
public sealed class AuroraDatabase
{
    private readonly string _connectionString;

    public AuroraDatabase(Services.StorageLayout layout)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = layout.DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Default,
            Pooling = true,
            DefaultTimeout = 30
        }.ToString();
    }

    /// <summary>Opens a connection with a busy timeout so concurrent writers wait instead of failing.</summary>
    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA busy_timeout = 15000;";
            pragma.ExecuteNonQuery();
        }

        return connection;
    }

    /// <summary>Creates the tables of PROTOCOL.md 3.1 and switches the journal to WAL.</summary>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = Open();
        await using (var wal = connection.CreateCommand())
        {
            wal.CommandText = "PRAGMA journal_mode = WAL;";
            await wal.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS upload_sessions (
          upload_id       TEXT PRIMARY KEY,
          vault_slug     TEXT NOT NULL,
          file_name      TEXT NOT NULL,
          total_bytes    INTEGER NOT NULL,
          chunk_size     INTEGER NOT NULL,
          total_parts    INTEGER NOT NULL,
          expected_sha256 TEXT,
          status         TEXT NOT NULL,
          client_id      TEXT,
          client_platform TEXT,
          vault_path     TEXT,
          final_sha256   TEXT,
          error_code     TEXT,
          error_message  TEXT,
          started_at     TEXT NOT NULL,
          expires_at     TEXT NOT NULL,
          completed_at   TEXT
        );

        CREATE TABLE IF NOT EXISTS upload_parts (
          upload_id      TEXT NOT NULL,
          part_number    INTEGER NOT NULL,
          raw_offset     INTEGER NOT NULL,
          raw_size       INTEGER NOT NULL,
          compressed_size INTEGER NOT NULL,
          compression    TEXT NOT NULL,
          chunk_sha256   TEXT NOT NULL,
          raw_sha256     TEXT,
          confirmed_at   TEXT NOT NULL,
          PRIMARY KEY (upload_id, part_number)
        );

        CREATE TABLE IF NOT EXISTS refresh_tokens (
          token_hash    TEXT PRIMARY KEY,
          user_email    TEXT NOT NULL,
          expires_at    TEXT NOT NULL,
          revoked_at    TEXT,
          replaced_by   TEXT
        );

        CREATE INDEX IF NOT EXISTS ix_upload_sessions_status ON upload_sessions (status);
        CREATE INDEX IF NOT EXISTS ix_upload_sessions_started ON upload_sessions (started_at);
        CREATE INDEX IF NOT EXISTS ix_refresh_tokens_user ON refresh_tokens (user_email);
        """;
}
