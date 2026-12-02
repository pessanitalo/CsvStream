using FileProcessing.Models;
using FileProcessing.Parsing;

namespace FileProcessing.Processing;

public static class NaiveProcessor
{
    public static async Task<ProcessingResult> RunAsync(string path, IRecordSink sink, CancellationToken ct)
    {
        var lines = await File.ReadAllLinesAsync(path, ct); // tudo na RAM, em UTF-16
        var all = new List<Customer>(lines.Length);
        long bad = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            if (CsvLineParser.TryParse(lines[i], out var c)) all.Add(c);
            else bad++;
        }

        await sink.WriteBatchAsync(all, lines.Length, ct);
        return new ProcessingResult(all.Count, bad);
    }
}
