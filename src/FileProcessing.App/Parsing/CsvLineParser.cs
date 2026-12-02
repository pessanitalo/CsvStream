using System.Globalization;
using FileProcessing.Models;

namespace FileProcessing.Parsing;

public static class CsvLineParser
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static bool TryParse(ReadOnlySpan<char> line, out Customer customer)
    {
        customer = default;
        var pos = 0;

        if (!NextField(line, ref pos, out var idF, out _)) return false;
        if (!NextField(line, ref pos, out var nameF, out var nameQuoted)) return false;
        if (!NextField(line, ref pos, out var emailF, out var emailQuoted)) return false;
        if (!NextField(line, ref pos, out var amountF, out _)) return false;
        if (!NextField(line, ref pos, out var dateF, out _)) return false;
        if (!NextField(line, ref pos, out var statusF, out var statusQuoted)) return false;
        if (pos <= line.Length) return false; // sobrou campo: linha com colunas demais

        if (!long.TryParse(idF, NumberStyles.Integer, Inv, out var id)) return false;
        if (!decimal.TryParse(amountF, NumberStyles.Number, Inv, out var amount)) return false;
        if (!DateOnly.TryParseExact(dateF, "yyyy-MM-dd", Inv, DateTimeStyles.None, out var date)) return false;

        customer = new Customer(id, Text(nameF, nameQuoted), Text(emailF, emailQuoted), amount, date, Text(statusF, statusQuoted));
        return true;
    }

    private static string Text(ReadOnlySpan<char> field, bool quoted)
        => quoted ? field.ToString().Replace("\"\"", "\"") : field.ToString();

    // pos == line.Length + 1 sinaliza "fim da linha, sem mais campos".
    private static bool NextField(ReadOnlySpan<char> line, ref int pos, out ReadOnlySpan<char> field, out bool quoted)
    {
        field = default;
        quoted = false;
        if (pos > line.Length) return false;

        if (pos < line.Length && line[pos] == '"')
        {
            quoted = true;
            var i = pos + 1;
            while (i < line.Length)
            {
                if (line[i] == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"') { i += 2; continue; }
                    break;
                }
                i++;
            }
            if (i >= line.Length) return false; // aspas sem fechar

            field = line.Slice(pos + 1, i - pos - 1);
            pos = i + 1;
            if (pos < line.Length)
            {
                if (line[pos] != ',') return false;
                pos++;
            }
            else pos = line.Length + 1;
            return true;
        }

        var comma = line[pos..].IndexOf(',');
        if (comma < 0) { field = line[pos..]; pos = line.Length + 1; }
        else { field = line.Slice(pos, comma); pos += comma + 1; }
        return true;
    }
}
