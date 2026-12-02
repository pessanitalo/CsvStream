using System.Diagnostics;
using System.Text.Json;
using FileProcessing.Cli;
using FileProcessing.Metrics;
using FileProcessing.Sinks;
using Npgsql;

namespace FileProcessing.Processing;

/// <summary>Executa um modo de processamento (naive, stream, pipeline). Usado pela CLI e pelo menu.</summary>
public static class ModeRunner
{
    public static async Task<int> RunAsync(CliOptions o, CancellationToken ct)
    {
        if (!File.Exists(o.FilePath))
        {
            Console.Error.WriteLine($"Arquivo não encontrado: {o.FilePath} (gere com: generate --rows 1000000 --output {o.FilePath})");
            return 2;
        }

        // Checkpoint só faz sentido com um único gravador (ver a skill de arquitetura).
        var useCheckpoint = o.Command != "naive" && o.Writers == 1;

        IRecordSink sink;
        if (o.Sink == "postgres")
        {
            var ds = NpgsqlDataSource.Create(o.Connection);
            await PostgresSchema.EnsureAsync(ds, o.Reset, ct);
            sink = new PostgresSink(ds, Path.GetFullPath(o.FilePath), useCheckpoint);
        }
        else sink = new NullSink();

        await using (sink)
        {
            var startLine = await sink.GetResumeLineAsync(ct);
            if (startLine > 0 && !o.Json) Console.WriteLine($"Retomando após a linha {startLine:N0}.");

            var sw = Stopwatch.StartNew();
            var result = o.Command switch
            {
                "naive" => await NaiveProcessor.RunAsync(o.FilePath, sink, ct),
                "stream" => await StreamingProcessor.RunAsync(o.FilePath, sink, o.BatchSize, startLine, ct),
                _ => await ChannelPipelineProcessor.RunAsync(o.FilePath, sink, o.BatchSize, o.Writers, startLine, ct)
            };
            sw.Stop();

            var metrics = RunMetrics.Create(o.Command, result, sw.Elapsed);
            if (o.Json) Console.WriteLine("RESULT_JSON:" + JsonSerializer.Serialize(metrics));
            else RunMetrics.PrintTable(new[] { metrics });
        }

        return 0;
    }
}
