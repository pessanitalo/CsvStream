using System.Diagnostics;
using System.Text.Json;
using FileProcessing.Cli;
using FileProcessing.Metrics;

namespace FileProcessing.Benchmarking;

public static class ModeComparisonRunner
{
    private const string Marker = "RESULT_JSON:";

    public static async Task<int> RunAsync(CliOptions o, CancellationToken ct)
    {
        var results = new List<RunMetrics>();

        foreach (var mode in new[] { "naive", "stream", "pipeline" })
        {
            Console.WriteLine($"Executando '{mode}'...");
            results.Add(await RunChildAsync(mode, o, ct));
        }

        Console.WriteLine();
        RunMetrics.PrintTable(results);
        return results.All(r => r.Status == "OK") ? 0 : 1;
    }

    private static async Task<RunMetrics> RunChildAsync(string mode, CliOptions o, CancellationToken ct)
    {
        var host = Environment.ProcessPath!;
        var psi = new ProcessStartInfo(host)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        // "dotnet app.dll" precisa do caminho da dll; um executável publicado (apphost) não.
        if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            psi.ArgumentList.Add(typeof(ModeComparisonRunner).Assembly.Location);

        foreach (var arg in new[]
        {
            mode, "--file", o.FilePath, "--sink", o.Sink, "--connection", o.Connection,
            "--batch-size", o.BatchSize.ToString(), "--writers", o.Writers.ToString(), "--json"
        })
            psi.ArgumentList.Add(arg);

        if (o.Sink == "postgres") psi.ArgumentList.Add("--reset"); // cada modo começa com a tabela limpa

        using var child = Process.Start(psi)!;
        var outTask = child.StandardOutput.ReadToEndAsync(ct);
        var errTask = child.StandardError.ReadToEndAsync(ct); // lido em paralelo para o buffer não travar o filho
        await Task.WhenAll(outTask, errTask);
        await child.WaitForExitAsync(ct);
        var stdout = outTask.Result;

        if (child.ExitCode != 0)
        {
            var reason = child.ExitCode == 137 ? " (OOM)" : "";
            return RunMetrics.Failed(mode, $"FALHOU exit {child.ExitCode}{reason}");
        }

        var line = stdout.Split('\n').FirstOrDefault(l => l.StartsWith(Marker));
        return line is null
            ? RunMetrics.Failed(mode, "FALHOU sem resultado")
            : JsonSerializer.Deserialize<RunMetrics>(line[Marker.Length..])!;
    }
}
