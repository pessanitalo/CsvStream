using System.Globalization;
using System.Text;

namespace FileProcessing.Generation;

public static class CsvGenerator
{
    private static readonly string[] FirstNames = { "Maria", "Joao", "Ana", "Pedro", "Lucas", "Julia", "Carlos", "Fernanda", "Rafael", "Beatriz" };
    private static readonly string[] LastNames = { "Silva", "Souza", "Costa", "Oliveira", "Santos", "Pereira", "Lima", "Almeida", "Ribeiro", "Gomes" };
    private static readonly string[] Statuses = { "ATIVO", "INATIVO", "PENDENTE" };

    public static void Generate(string output, long rows, CancellationToken ct)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var rnd = new Random(42);
        var baseDate = new DateOnly(2020, 1, 1);
        var inv = CultureInfo.InvariantCulture;

        using var writer = new StreamWriter(output, append: false, new UTF8Encoding(false), bufferSize: 1 << 16);
        writer.WriteLine("id,name,email,amount,date,status");

        for (long i = 1; i <= rows; i++)
        {
            var first = FirstNames[rnd.Next(FirstNames.Length)];
            var last = LastNames[rnd.Next(LastNames.Length)];
            var name = i % 50 == 0 ? $"\"{last}, {first}\"" : $"{first} {last}";
            var email = $"{first}.{last}{i}@exemplo.com".ToLowerInvariant();
            var amount = (rnd.Next(100, 5_000_000) / 100m).ToString("0.00", inv);
            var date = baseDate.AddDays(rnd.Next(0, 2000)).ToString("yyyy-MM-dd", inv);
            var status = Statuses[rnd.Next(Statuses.Length)];

            writer.WriteLine($"{i},{name},{email},{amount},{date},{status}");
            if (i % 100_000 == 0) ct.ThrowIfCancellationRequested();
        }
    }
}
