using System.Globalization;
using BenchmarkDotNet.Attributes;
using CsvHelper;
using CsvHelper.Configuration;
using FileProcessing.Models;
using FileProcessing.Parsing;

namespace FileProcessing.Benchmarks;

[MemoryDiagnoser]
public class ParserBenchmarks
{
    private string[] _lines = null!;
    private string _text = null!;

    [GlobalSetup]
    public void Setup()
    {
        _lines = Enumerable.Range(1, 10_000)
            .Select(i => i % 50 == 0
                ? $"{i},\"Silva, Maria\",maria{i}@exemplo.com,1523.90,2024-03-15,ATIVO"
                : $"{i},Maria Silva,maria{i}@exemplo.com,1523.90,2024-03-15,ATIVO")
            .ToArray();
        _text = string.Join('\n', _lines);
    }

    [Benchmark(Baseline = true)]
    public int SplitParse()
    {
        var ok = 0;
        foreach (var line in _lines)
        {
            var p = line.Split(',');
            if (p.Length != 6) continue;
            var c = new Customer(long.Parse(p[0]), p[1], p[2],
                decimal.Parse(p[3], CultureInfo.InvariantCulture),
                DateOnly.ParseExact(p[4], "yyyy-MM-dd", CultureInfo.InvariantCulture), p[5]);
            ok += c.Name.Length > 0 ? 1 : 0;
        }
        return ok;
    }

    [Benchmark]
    public int SpanParse()
    {
        var ok = 0;
        foreach (var line in _lines)
            if (CsvLineParser.TryParse(line, out _)) ok++;
        return ok;
    }

    [Benchmark]
    public int CsvHelperParse()
    {
        var ok = 0;
        using var reader = new StringReader(_text);
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture) { HasHeaderRecord = false });
        while (csv.Read())
        {
            var c = new Customer(csv.GetField<long>(0), csv.GetField(1)!, csv.GetField(2)!,
                csv.GetField<decimal>(3), DateOnly.ParseExact(csv.GetField(4)!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                csv.GetField(5)!);
            ok += c.Name.Length > 0 ? 1 : 0;
        }
        return ok;
    }
}
