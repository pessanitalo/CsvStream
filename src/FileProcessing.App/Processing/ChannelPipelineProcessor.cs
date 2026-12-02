using System.Threading.Channels;

namespace FileProcessing.Processing;

public static class ChannelPipelineProcessor
{
    private const int ChannelCapacity = 4; // no máximo 4 lotes em memória à espera de gravação

    public static async Task<ProcessingResult> RunAsync(
        string path, IRecordSink sink, int batchSize, int writers, long startLine, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = cts.Token;

        var channel = Channel.CreateBounded<Batch>(new BoundedChannelOptions(ChannelCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait, // backpressure: o leitor espera
            SingleWriter = true,
            SingleReader = writers == 1
        });

        var stats = new ReadStats();
        long rows = 0;

        var producer = Task.Run(async () =>
        {
            try
            {
                await foreach (var batch in CsvBatchReader.ReadAsync(path, batchSize, startLine, stats, reuseBuffer: false, token))
                    await channel.Writer.WriteAsync(batch, token);
                channel.Writer.Complete();
            }
            catch (Exception ex)
            {
                channel.Writer.TryComplete(ex);
                cts.Cancel();
                throw;
            }
        }, token);

        var consumers = Enumerable.Range(0, writers).Select(_ => Task.Run(async () =>
        {
            try
            {
                await foreach (var batch in channel.Reader.ReadAllAsync(token))
                {
                    await sink.WriteBatchAsync(batch.Items, batch.LastLine, token);
                    Interlocked.Add(ref rows, batch.Items.Count);
                }
            }
            catch
            {
                cts.Cancel();
                throw;
            }
        }, token)).ToList();

        await Task.WhenAll(consumers.Append(producer));
        return new ProcessingResult(Interlocked.Read(ref rows), stats.BadRows);
    }
}
