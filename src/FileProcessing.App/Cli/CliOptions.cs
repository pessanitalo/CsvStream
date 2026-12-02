namespace FileProcessing.Cli;

public sealed class CliOptions
{
    public string Command { get; init; } = "help";
    public string FilePath { get; init; } = "data/customers.csv";
    public long Rows { get; init; } = 1_000_000;
    public int BatchSize { get; init; } = 10_000;
    public int Writers { get; init; } = 1;
    public string Sink { get; init; } = "null";
    public string Connection { get; init; } =
        Environment.GetEnvironmentVariable("FP_CONNECTION_STRING")
        ?? "Host=localhost;Port=5432;Username=fp;Password=fp;Database=fp";
    public bool Reset { get; init; }
    public bool Json { get; init; }

    public static CliOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 1; i < args.Length; i++)
        {
            var arg = args[i];
            if (!arg.StartsWith("--")) throw new ArgumentException($"Argumento inesperado: {arg}");
            var key = arg[2..];
            if (key is "reset" or "json") flags.Add(key);
            else if (i + 1 < args.Length) values[key] = args[++i];
            else throw new ArgumentException($"Falta o valor de --{key}");
        }

        string Str(string key, string fallback) => values.TryGetValue(key, out var v) ? v : fallback;
        long Num(string key, long fallback) =>
            values.TryGetValue(key, out var v)
                ? (long.TryParse(v, out var n) && n > 0 ? n : throw new ArgumentException($"--{key} precisa ser um número positivo"))
                : fallback;

        var defaults = new CliOptions();
        var file = values.TryGetValue("file", out var f) ? f : values.TryGetValue("output", out var o) ? o : defaults.FilePath;

        return new CliOptions
        {
            Command = args.Length > 0 ? args[0] : "help",
            FilePath = file,
            Rows = Num("rows", defaults.Rows),
            BatchSize = (int)Num("batch-size", defaults.BatchSize),
            Writers = (int)Num("writers", defaults.Writers),
            Sink = Str("sink", defaults.Sink).ToLowerInvariant(),
            Connection = Str("connection", defaults.Connection),
            Reset = flags.Contains("reset"),
            Json = flags.Contains("json")
        };
    }
}
