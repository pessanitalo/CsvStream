namespace FileProcessing.Processing;

public static class StreamingProcessor
{
    public static async Task<ProcessingResult> RunAsync(
        string path, IRecordSink sink, int batchSize, long startLine, CancellationToken ct)
    {
        var stats = new ReadStats();
        long rows = 0;

        await foreach (var batch in CsvBatchReader.ReadAsync(path, batchSize, startLine, stats, reuseBuffer: true, ct))
        {
            await sink.WriteBatchAsync(batch.Items, batch.LastLine, ct);
            rows += batch.Items.Count;
        }

        return new ProcessingResult(rows, stats.BadRows);
    }
}
