using FileProcessing.Models;
using FileProcessing.Processing;
using Npgsql;
using NpgsqlTypes;

namespace FileProcessing.Sinks;

public sealed class PostgresSink : IRecordSink
{
    private readonly NpgsqlDataSource _ds;
    private readonly string _fileKey;
    private readonly bool _useCheckpoint;

    public PostgresSink(NpgsqlDataSource ds, string fileKey, bool useCheckpoint)
    {
        _ds = ds;
        _fileKey = fileKey;
        _useCheckpoint = useCheckpoint;
    }

    public async Task<long> GetResumeLineAsync(CancellationToken ct)
    {
        if (!_useCheckpoint) return 0;
        await using var cmd = _ds.CreateCommand("SELECT last_line FROM import_checkpoints WHERE file_name = @f");
        cmd.Parameters.AddWithValue("f", _fileKey);
        return await cmd.ExecuteScalarAsync(ct) is long last ? last : 0;
    }

    public async Task WriteBatchAsync(IReadOnlyList<Customer> batch, long lastLine, CancellationToken ct)
    {
        await using var conn = await _ds.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var importer = await conn.BeginBinaryImportAsync(
            "COPY customers (id, name, email, amount, date, status) FROM STDIN (FORMAT BINARY)", ct))
        {
            foreach (var c in batch)
            {
                await importer.StartRowAsync(ct);
                await importer.WriteAsync(c.Id, NpgsqlDbType.Bigint, ct);
                await importer.WriteAsync(c.Name, NpgsqlDbType.Text, ct);
                await importer.WriteAsync(c.Email, NpgsqlDbType.Text, ct);
                await importer.WriteAsync(c.Amount, NpgsqlDbType.Numeric, ct);
                await importer.WriteAsync(c.Date, NpgsqlDbType.Date, ct);
                await importer.WriteAsync(c.Status, NpgsqlDbType.Text, ct);
            }
            await importer.CompleteAsync(ct);
        }

        if (_useCheckpoint)
        {
            await using var cp = new NpgsqlCommand("""
                INSERT INTO import_checkpoints (file_name, last_line, updated_at)
                VALUES (@f, @l, now())
                ON CONFLICT (file_name) DO UPDATE
                SET last_line = GREATEST(import_checkpoints.last_line, EXCLUDED.last_line), updated_at = now()
                """, conn, tx);
            cp.Parameters.AddWithValue("f", _fileKey);
            cp.Parameters.AddWithValue("l", lastLine);
            await cp.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    public async ValueTask DisposeAsync() => await _ds.DisposeAsync();
}
