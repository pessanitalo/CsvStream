using FileProcessing.Benchmarking;
using FileProcessing.Cli;
using FileProcessing.Generation;
using FileProcessing.Metrics;
using FileProcessing.Processing;
using Npgsql;

namespace FileProcessing.Menu;

/// <summary>Menu interativo. Roda quando o app é chamado sem argumentos.</summary>
public static class ConsoleMenu
{
    private const long MaxGenerateRows = 3_000_000;

    public static async Task<int> RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            Console.WriteLine();
            Console.WriteLine("=== FileProcessing ===");
            Console.WriteLine("1 - Gerar massa de dados");
            Console.WriteLine("2 - Carregar CSV no banco");
            Console.WriteLine("3 - Comparar modos (benchmark)");
            Console.WriteLine("4 - Conferir total no banco");
            Console.WriteLine("0 - Sair");

            var choice = Ask("Escolha", "0");
            if (choice is null) return 0; // fim da entrada (EOF)

            try
            {
                switch (choice)
                {
                    case "1": GenerateData(ct); break;
                    case "2": await LoadToDatabaseAsync(ct); break;
                    case "3": await BenchmarkAsync(ct); break;
                    case "4": await CountAsync(ct); break;
                    case "0": return 0;
                    default: Console.WriteLine("Opção inválida."); break;
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Cancelado.");
                return 130;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.Error.WriteLine($"Erro: {ex.Message}");
            }
        }

        return 130;
    }

    private static void GenerateData(CancellationToken ct)
    {
        var rows = AskNumber("Quantidade de linhas (máximo 3.000.000)", 1_000_000, MaxGenerateRows);
        var output = Ask("Arquivo de saída", "data/customers.csv") ?? "data/customers.csv";

        var sw = System.Diagnostics.Stopwatch.StartNew();
        CsvGenerator.Generate(output, rows, ct);
        Console.WriteLine($"Gerado {output}: {rows:N0} linhas em {sw.Elapsed.TotalSeconds:F1}s " +
                          $"({new FileInfo(output).Length / 1024d / 1024d:F0} MB)");
    }

    private static async Task LoadToDatabaseAsync(CancellationToken ct)
    {
        var file = Ask("Arquivo CSV", "data/customers.csv") ?? "data/customers.csv";
        var mode = (Ask("Modo: stream ou pipeline", "stream") ?? "stream").ToLowerInvariant();
        if (mode is not ("stream" or "pipeline"))
        {
            Console.WriteLine("Modo inválido.");
            return;
        }

        var writers = mode == "pipeline" ? (int)AskNumber("Número de gravadores", 1) : 1;
        var reset = AskYesNo("Apagar tabelas antes de carregar (reset)?", false);

        var options = new CliOptions
        {
            Command = mode,
            FilePath = file,
            Sink = "postgres",
            Writers = writers,
            Reset = reset
        };

        await ModeRunner.RunAsync(options, ct);
    }

    private static async Task BenchmarkAsync(CancellationToken ct)
    {
        var file = Ask("Arquivo CSV", "data/customers.csv") ?? "data/customers.csv";
        var usarBanco = AskYesNo("Usar o banco (sink postgres)?", false);

        if (usarBanco)
        {
            Console.WriteLine("ATENÇÃO: o benchmark com banco apaga as tabelas antes de cada modo.");
            if (!AskYesNo("Confirmar?", false)) return;
        }

        var options = new CliOptions
        {
            Command = "benchmark",
            FilePath = file,
            Sink = usarBanco ? "postgres" : "null"
        };

        await ModeComparisonRunner.RunAsync(options, ct);
    }

    private static async Task CountAsync(CancellationToken ct)
    {
        var connection = new CliOptions().Connection;
        await using var ds = NpgsqlDataSource.Create(connection);

        try
        {
            await using var cmd = ds.CreateCommand("SELECT count(*) FROM customers");
            var total = (long)(await cmd.ExecuteScalarAsync(ct))!;

            await using var cp = ds.CreateCommand("SELECT last_line FROM import_checkpoints");
            var checkpoint = await cp.ExecuteScalarAsync(ct);

            Console.WriteLine($"Registros em customers: {total:N0}");
            Console.WriteLine($"Checkpoint (última linha): {(checkpoint is null ? "nenhum" : checkpoint)}");
        }
        catch (PostgresException ex) when (ex.SqlState == "42P01")
        {
            Console.WriteLine("Tabela customers ainda não existe. Rode a opção 2 primeiro.");
        }
    }

    // ---- entrada ----

    /// <summary>Lê uma linha. Enter sem texto devolve o padrão. Retorna null no fim da entrada.</summary>
    private static string? Ask(string prompt, string? fallback)
    {
        var suffix = fallback is null ? "" : $" [{fallback}]";
        Console.Write($"{prompt}{suffix}: ");
        var line = Console.ReadLine();
        if (line is null) return null;
        line = line.Trim();
        return line.Length == 0 ? fallback : line;
    }

    private static long AskNumber(string prompt, long fallback, long max = long.MaxValue)
    {
        while (true)
        {
            var text = Ask(prompt, fallback.ToString());
            if (text is null) throw new OperationCanceledException();
            if (!long.TryParse(text, out var n) || n <= 0)
            {
                Console.WriteLine("Digite um número inteiro positivo.");
                continue;
            }
            if (n > max)
            {
                Console.WriteLine($"O máximo permitido é {max:N0} linhas.");
                continue;
            }
            return n;
        }
    }

    private static bool AskYesNo(string prompt, bool fallback)
    {
        while (true)
        {
            var text = Ask(prompt + " (s/n)", fallback ? "s" : "n");
            if (text is null) throw new OperationCanceledException();
            switch (text.ToLowerInvariant())
            {
                case "s" or "sim" or "y" or "yes": return true;
                case "n" or "nao" or "não" or "no": return false;
                default: Console.WriteLine("Responda s ou n."); break;
            }
        }
    }
}
