using System.Diagnostics;
using FileProcessing.Benchmarking;
using FileProcessing.Cli;
using FileProcessing.Generation;
using FileProcessing.Menu;
using FileProcessing.Processing;

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

try
{
    // Sem argumentos: menu interativo.
    if (args.Length == 0)
        return await ConsoleMenu.RunAsync(cts.Token);

    var options = CliOptions.Parse(args);

    switch (options.Command)
    {
        case "generate":
            var sw = Stopwatch.StartNew();
            CsvGenerator.Generate(options.FilePath, options.Rows, cts.Token);
            Console.WriteLine($"Gerado {options.FilePath}: {options.Rows:N0} linhas em {sw.Elapsed.TotalSeconds:F1}s " +
                              $"({new FileInfo(options.FilePath).Length / 1024d / 1024d:F0} MB)");
            return 0;

        case "naive" or "stream" or "pipeline":
            return await ModeRunner.RunAsync(options, cts.Token);

        case "benchmark":
            return await ModeComparisonRunner.RunAsync(options, cts.Token);

        default:
            PrintHelp();
            return options.Command == "help" ? 0 : 2;
    }
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelado.");
    return 130;
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 2;
}

static void PrintHelp() => Console.WriteLine("""
    Uso: FileProcessing.App [comando] [opções]
    Sem argumentos: abre o menu interativo.

    Comandos:
      generate   --rows N --output PATH
      naive      --file PATH
      stream     --file PATH [--batch-size 10000]
      pipeline   --file PATH [--batch-size 10000] [--writers 1]
      benchmark  --file PATH

    Opções comuns: --sink null|postgres  --connection STR  --reset  --json
    """);
