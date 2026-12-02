using System.Diagnostics;
using FileProcessing.Processing;

namespace FileProcessing.Metrics;

public sealed record RunMetrics(
    string Mode,
    string Status,
    long Rows,
    long BadRows,
    double ElapsedSeconds,
    double PeakWorkingSetMb,
    double AllocatedMb)
{
    public double RowsPerSecond => ElapsedSeconds > 0 ? Rows / ElapsedSeconds : 0;

    public static RunMetrics Create(string mode, ProcessingResult result, TimeSpan elapsed)
    {
        using var proc = Process.GetCurrentProcess();
        return new RunMetrics(
            mode, "OK", result.Rows, result.BadRows, elapsed.TotalSeconds,
            proc.PeakWorkingSet64 / 1024d / 1024d,
            GC.GetTotalAllocatedBytes() / 1024d / 1024d);
    }

    public static RunMetrics Failed(string mode, string status) => new(mode, status, 0, 0, 0, 0, 0);

    public static void PrintTable(IEnumerable<RunMetrics> items)
    {
        Console.WriteLine($"{"Modo",-10} {"Status",-22} {"Linhas",12} {"Tempo(s)",9} {"Linhas/s",11} {"Pico MB",9} {"Alocado MB",11}");
        Console.WriteLine(new string('-', 90));
        foreach (var m in items)
            Console.WriteLine($"{m.Mode,-10} {m.Status,-22} {m.Rows,12:N0} {m.ElapsedSeconds,9:F2} {m.RowsPerSecond,11:N0} {m.PeakWorkingSetMb,9:F0} {m.AllocatedMb,11:F0}");
    }
}
