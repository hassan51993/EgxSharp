using System.Globalization;
using System.Reflection;
using System.Text;

namespace EgxSharp.Providers.Files;

/// <summary>
/// Small header-based CSV reader: comma separated, optional double quotes, invariant culture.
/// Columns map to properties by name, case-insensitive. Unknown columns are ignored;
/// empty cells leave nullable properties null.
/// </summary>
public static class SimpleCsv
{
    public static List<T> Read<T>(string text) where T : new()
    {
        var rows = ParseRows(text);
        var result = new List<T>();
        if (rows.Count == 0) return result;

        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite)
            .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var header = rows[0].Select(h => h.Trim().TrimStart('\uFEFF')).ToArray();
        var map = header.Select(h => props.GetValueOrDefault(h)).ToArray();

        for (var r = 1; r < rows.Count; r++)
        {
            var cells = rows[r];
            if (cells.All(string.IsNullOrWhiteSpace)) continue;
            var item = new T();
            for (var c = 0; c < map.Length && c < cells.Count; c++)
            {
                var prop = map[c];
                if (prop is null) continue;
                var raw = cells[c].Trim();
                try
                {
                    var value = Convert(raw, prop.PropertyType);
                    if (value is not null || Nullable.GetUnderlyingType(prop.PropertyType) is not null || !prop.PropertyType.IsValueType)
                        prop.SetValue(item, value);
                }
                catch (FormatException ex)
                {
                    throw new FormatException($"CSV row {r + 1}, column '{header[c]}': cannot read '{raw}' as {prop.PropertyType.Name}.", ex);
                }
            }
            result.Add(item);
        }
        return result;
    }

    private static object? Convert(string raw, Type type)
    {
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (raw.Length == 0) return target == typeof(string) ? "" : null;
        if (target == typeof(string)) return raw;
        if (target == typeof(decimal)) return decimal.Parse(raw, NumberStyles.Number | NumberStyles.AllowExponent, CultureInfo.InvariantCulture);
        if (target == typeof(long)) return long.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (target == typeof(int)) return int.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);
        if (target == typeof(double)) return double.Parse(raw, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (target == typeof(DateOnly)) return DateOnly.Parse(raw, CultureInfo.InvariantCulture);
        throw new NotSupportedException($"Type {target.Name} is not supported by SimpleCsv.");
    }

    internal static List<List<string>> ParseRows(string text, char delimiter = ',')
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else inQuotes = false;
                }
                else cell.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"': inQuotes = true; break;
                case var d when d == delimiter: row.Add(cell.ToString()); cell.Clear(); break;
                case '\r': break;
                case '\n': row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = []; break;
                default: cell.Append(ch); break;
            }
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
