using FileProcessing.Models;

namespace FileProcessing.Processing;

public interface IRecordSink : IAsyncDisposable
{
    /// <summary>Última linha já confirmada (0 se não há checkpoint ou ele está desligado).</summary>
    Task<long> GetResumeLineAsync(CancellationToken ct);

    /// <param name="lastLine">Número da última linha do arquivo contida no lote (cabeçalho = 1).</param>
    Task WriteBatchAsync(IReadOnlyList<Customer> batch, long lastLine, CancellationToken ct);
}

public sealed record ProcessingResult(long Rows, long BadRows);
