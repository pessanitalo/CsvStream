using FileProcessing.Models;
using FileProcessing.Processing;

namespace FileProcessing.Sinks;

public sealed class NullSink : IRecordSink
{
    private long _rows;
    public long Rows => Interlocked.Read(ref _rows);

    public Task<long> GetResumeLineAsync(CancellationToken ct) => Task.FromResult(0L);

    public Task WriteBatchAsync(IReadOnlyList<Customer> batch, long lastLine, CancellationToken ct)
    {
        Interlocked.Add(ref _rows, batch.Count);
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
