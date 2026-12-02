using System.Runtime.CompilerServices;
using System.Text;
using FileProcessing.Models;
using FileProcessing.Parsing;

namespace FileProcessing.Processing;

public sealed record Batch(List<Customer> Items, long LastLine);

public sealed class ReadStats
{
    public long BadRows;
}

public static class CsvBatchReader
{
    public static async IAsyncEnumerable<Batch> ReadAsync(
        string path,
        int batchSize,
        long startLine,
        ReadStats stats,
        bool reuseBuffer,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await using var fs = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.Read,
            BufferSize = 1 << 16,
            Options = FileOptions.SequentialScan | FileOptions.Asynchronous
        });
        using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1 << 16);

        var batch = new List<Customer>(batchSize);
        long lineNo = 0;

        while (await reader.ReadLineAsync(ct) is { } line)
        {
            lineNo++;
            if (lineNo == 1 || lineNo <= startLine) continue; // cabeçalho e linhas já confirmadas
            if (line.Length == 0) continue;

            if (!CsvLineParser.TryParse(line, out var customer))
            {
                stats.BadRows++;
                continue;
            }

            batch.Add(customer);
            if (batch.Count >= batchSize)
            {
                yield return new Batch(batch, lineNo);
                if (reuseBuffer) batch.Clear();
                else batch = new List<Customer>(batchSize);
            }
        }

        if (batch.Count > 0)
            yield return new Batch(batch, lineNo);
    }
}
