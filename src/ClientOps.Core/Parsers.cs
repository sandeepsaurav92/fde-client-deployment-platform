using System.Text;
using System.Text.Json;

namespace ClientOps.Core;

/// <summary>
/// Parsers that turn connector payloads into raw string dictionaries, so the
/// cleaning pipeline is identical for CSV, JSON and simulated REST pulls.
/// Keys are lower-cased; values stay raw until RecordCleaner runs.
/// </summary>
public static class RecordParsers
{
    public static List<Dictionary<string, string?>> ParseCsv(string content)
    {
        var rows = SplitCsvRows(content);
        var records = new List<Dictionary<string, string?>>();
        if (rows.Count == 0) return records;
        var headers = rows[0].Select(h => h.Trim().ToLowerInvariant()).ToList();
        foreach (var row in rows.Skip(1))
        {
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            var record = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
                record[headers[i]] = i < row.Count ? row[i] : null;
            records.Add(record);
        }
        return records;
    }

    /// <summary>Minimal RFC 4180 reader: quoted fields, embedded commas/newlines, "" escapes.</summary>
    internal static List<List<string>> SplitCsvRows(string content)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < content.Length; i++)
        {
            var c = content[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < content.Length && content[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"') inQuotes = false;
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < content.Length && content[i + 1] == '\n') i++;
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row);
                row = new List<string>();
            }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>
    /// Accepts a JSON array of objects, or an object wrapping one under
    /// records/data/customers/orders/items. Throws FormatException on bad JSON.
    /// </summary>
    public static List<Dictionary<string, string?>> ParseJson(string content)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(content);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Invalid JSON payload: {ex.Message}", ex);
        }
        using (document)
        {
            var root = document.RootElement;
            JsonElement array;
            if (root.ValueKind == JsonValueKind.Array) array = root;
            else if (root.ValueKind == JsonValueKind.Object && TryFindArray(root, out array)) { }
            else throw new FormatException(
                "JSON payload must be an array of objects, or an object with a records/data/customers/orders array.");

            var records = new List<Dictionary<string, string?>>();
            foreach (var element in array.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object) continue;
                var record = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in element.EnumerateObject())
                {
                    record[property.Name.ToLowerInvariant()] = property.Value.ValueKind switch
                    {
                        JsonValueKind.String => property.Value.GetString(),
                        JsonValueKind.Null or JsonValueKind.Undefined => null,
                        _ => property.Value.GetRawText(),
                    };
                }
                records.Add(record);
            }
            return records;
        }
    }

    private static bool TryFindArray(JsonElement root, out JsonElement array)
    {
        foreach (var key in new[] { "records", "data", "customers", "orders", "items", "results" })
        {
            if (root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Array)
            {
                array = value;
                return true;
            }
        }
        array = default;
        return false;
    }
}
