using Npgsql;

namespace FileProcessing.Sinks;

public static class PostgresSchema
{
    public static async Task EnsureAsync(NpgsqlDataSource ds, bool reset, CancellationToken ct)
    {
        await using (var create = ds.CreateCommand("""
            CREATE TABLE IF NOT EXISTS customers (
                id      bigint PRIMARY KEY,
                name    text NOT NULL,
                email   text NOT NULL,
                amount  numeric(14,2) NOT NULL,
                date    date NOT NULL,
                status  text NOT NULL
            );
            CREATE TABLE IF NOT EXISTS import_checkpoints (
                file_name  text PRIMARY KEY,
                last_line  bigint NOT NULL,
                updated_at timestamptz NOT NULL DEFAULT now()
            );
            """))
        {
            await create.ExecuteNonQueryAsync(ct);
        }

        if (reset)
        {
            await using var truncate = ds.CreateCommand("TRUNCATE customers; TRUNCATE import_checkpoints;");
            await truncate.ExecuteNonQueryAsync(ct);
        }
    }
}
