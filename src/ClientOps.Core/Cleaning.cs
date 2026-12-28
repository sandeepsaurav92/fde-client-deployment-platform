using System.Globalization;
using System.Text.RegularExpressions;

namespace ClientOps.Core;

/// <summary>Result of cleaning one raw record.</summary>
public record CleanResult(ClientRecord? Record, bool Rejected, string? RejectReason);

/// <summary>
/// Validation and cleaning rules applied to every ingested record, whatever
/// the connector. Rules are deliberately explicit and unit-tested: this is
/// the data-mapping layer an FDE agrees with the client during onboarding.
/// </summary>
public static partial class RecordCleaner
{
    private static readonly string[] DateFormats =
    {
        "yyyy-MM-dd", "yyyy/MM/dd", "dd/MM/yyyy", "MM/dd/yyyy", "dd-MM-yyyy",
        "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm:ss", "dd MMM yyyy", "MMM dd, yyyy",
        "dd-MMM-yyyy", "yyyyMMdd",
    };

    private static readonly Dictionary<string, string> CountryAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["usa"] = "United States", ["us"] = "United States", ["u.s.a."] = "United States",
        ["united states of america"] = "United States",
        ["uk"] = "United Kingdom", ["great britain"] = "United Kingdom",
        ["india"] = "India", ["in"] = "India",
        ["uae"] = "United Arab Emirates", ["germany"] = "Germany", ["deutschland"] = "Germany",
        ["france"] = "France", ["canada"] = "Canada", ["australia"] = "Australia",
        ["singapore"] = "Singapore", ["netherlands"] = "Netherlands", ["ireland"] = "Ireland",
    };

    private static readonly HashSet<string> KnownStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "active", "inactive", "pending", "churned", "completed", "cancelled", "trial",
    };

    /// <summary>Amounts above this are kept but flagged as outliers for review.</summary>
    public const decimal OutlierThreshold = 1_000_000m;

    public static string? Get(IReadOnlyDictionary<string, string?> raw, params string[] keys)
    {
        foreach (var key in keys)
            if (raw.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value;
        return null;
    }

    public static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var collapsed = WhitespaceRegex().Replace(value.Trim(), " ");
        return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(collapsed.ToLowerInvariant());
    }

    public static string? NormalizeEmail(string? value, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add("missing email");
            return null;
        }
        var email = value.Trim().ToLowerInvariant();
        if (!EmailRegex().IsMatch(email))
        {
            issues.Add($"invalid email '{value.Trim()}'");
            return null;
        }
        return email;
    }

    /// <summary>Parses "$1,200.50", "1200 USD", "EUR 950", "(450)" etc.</summary>
    public static (decimal? Amount, string Currency) ParseCurrency(string? value, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add("missing amount");
            return (null, "USD");
        }
        var text = value.Trim();
        var currency = "USD";
        if (text.Contains('€') || text.Contains("EUR", StringComparison.OrdinalIgnoreCase)) currency = "EUR";
        else if (text.Contains('£') || text.Contains("GBP", StringComparison.OrdinalIgnoreCase)) currency = "GBP";
        else if (text.Contains('₹') || text.Contains("INR", StringComparison.OrdinalIgnoreCase)
                 || text.Contains("Rs", StringComparison.OrdinalIgnoreCase)) currency = "INR";
        else if (text.Contains("AED", StringComparison.OrdinalIgnoreCase)) currency = "AED";

        var negative = text.StartsWith('(') && text.EndsWith(')');
        var numeric = NumericRegex().Replace(text, "");
        if (!decimal.TryParse(numeric, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)
            || numeric.Count(char.IsDigit) == 0)
        {
            issues.Add($"unparseable amount '{value.Trim()}'");
            return (null, currency);
        }
        if (negative) amount = -amount;
        if (amount < 0) issues.Add("negative amount");
        if (amount > OutlierThreshold) issues.Add($"amount outlier ({amount.ToString("N0", CultureInfo.InvariantCulture)} {currency})");
        return (Math.Round(amount, 2), currency);
    }

    /// <summary>Normalizes common client date formats to yyyy-MM-dd.</summary>
    public static string? ParseDate(string? value, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add("missing date");
            return null;
        }
        var text = value.Trim();
        // Strip any time/zone suffix from ISO timestamps before matching.
        var candidate = text.Length > 19 && text[10] == 'T' ? text[..19] : text;
        if (DateTime.TryParseExact(candidate, DateFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var parsed))
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        issues.Add($"invalid date '{text}'");
        return null;
    }

    public static string NormalizeStatus(string? value, List<string> issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add("missing status");
            return "unknown";
        }
        var status = value.Trim().ToLowerInvariant();
        if (status == "canceled") status = "cancelled";
        if (!KnownStatuses.Contains(status))
        {
            issues.Add($"unknown status '{value.Trim()}'");
            return "unknown";
        }
        return status;
    }

    public static string? NormalizeCountry(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim();
        return CountryAliases.TryGetValue(text, out var canonical) ? canonical : NormalizeName(text);
    }

    /// <summary>Cleans one raw record. Rejects only when nothing identifiable remains.</summary>
    public static CleanResult Clean(IReadOnlyDictionary<string, string?> raw, int index, string source)
    {
        var issues = new List<string>();
        var name = NormalizeName(Get(raw, "name", "customer_name", "customer", "full_name", "company"));
        var email = NormalizeEmail(Get(raw, "email", "email_address", "contact_email"), issues);
        var id = Get(raw, "id", "customer_id", "order_id", "record_id")?.Trim();

        if (string.IsNullOrEmpty(name) && email is null)
            return new CleanResult(null, true, "record has neither a name nor a valid email");
        if (string.IsNullOrEmpty(name))
        {
            issues.Add("missing name");
            name = NormalizeName(email!.Split('@')[0].Replace('.', ' ').Replace('_', ' '));
        }
        if (string.IsNullOrEmpty(id))
        {
            issues.Add("missing id");
            id = $"REC-{index + 1:D4}";
        }

        var (amount, currency) = ParseCurrency(
            Get(raw, "amount", "order_amount", "value", "total", "revenue"), issues);
        var explicitCurrency = Get(raw, "currency")?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(explicitCurrency) && explicitCurrency.Length == 3)
            currency = explicitCurrency;

        var phone = Get(raw, "phone", "phone_number", "mobile")?.Trim();
        var record = new ClientRecord
        {
            Id = id,
            Name = name,
            Email = email,
            Phone = string.IsNullOrEmpty(phone) ? null : phone,
            City = NullIfEmpty(NormalizeName(Get(raw, "city", "town"))),
            Country = NormalizeCountry(Get(raw, "country")),
            Status = NormalizeStatus(Get(raw, "status", "state"), issues),
            Amount = amount,
            Currency = currency,
            OrderDate = ParseDate(Get(raw, "order_date", "date", "created_at", "signup_date"), issues),
            Source = source,
            Issues = issues,
        };
        return new CleanResult(record, false, null);
    }

    /// <summary>
    /// Dedupe key: normalized email when present (the client-agreed identity),
    /// otherwise the record id. First occurrence wins.
    /// </summary>
    public static (List<ClientRecord> Kept, int Removed) Deduplicate(IEnumerable<ClientRecord> records)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var kept = new List<ClientRecord>();
        var removed = 0;
        foreach (var record in records)
        {
            var key = record.Email ?? $"id:{record.Id}";
            if (seen.Add(key)) kept.Add(record);
            else removed++;
        }
        return (kept, removed);
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"[^0-9.\-]")]
    private static partial Regex NumericRegex();
}

/// <summary>Composite data-quality scoring, shared by ingestion and evals.</summary>
public static class QualityScorer
{
    public record QualityResult(
        double Score, double Completeness, double DuplicateRate, double InvalidRate);

    public static QualityResult Score(
        int recordsIn, int rejected, int duplicatesRemoved, IReadOnlyList<ClientRecord> cleaned)
    {
        if (recordsIn == 0) return new QualityResult(0, 0, 0, 0);
        var duplicateRate = (double)duplicatesRemoved / recordsIn;
        var invalidRate = (double)rejected / recordsIn;
        var completeness = Completeness(cleaned);
        var issueRate = cleaned.Count == 0
            ? 1.0
            : (double)cleaned.Count(r => r.Issues.Count > 0) / cleaned.Count;

        var score = 100.0 * (
            0.45 * completeness +
            0.20 * (1 - duplicateRate) +
            0.20 * (1 - invalidRate) +
            0.15 * (1 - issueRate));
        return new QualityResult(
            Math.Round(Math.Clamp(score, 0, 100), 1),
            Math.Round(completeness * 100, 1),
            Math.Round(duplicateRate * 100, 1),
            Math.Round(invalidRate * 100, 1));
    }

    /// <summary>Fraction of core fields (name, email, city, status, amount, date) populated.</summary>
    public static double Completeness(IReadOnlyList<ClientRecord> records)
    {
        if (records.Count == 0) return 0;
        var filled = 0;
        foreach (var r in records)
        {
            if (!string.IsNullOrEmpty(r.Name)) filled++;
            if (r.Email is not null) filled++;
            if (r.City is not null) filled++;
            if (r.Status != "unknown") filled++;
            if (r.Amount is not null) filled++;
            if (r.OrderDate is not null) filled++;
        }
        return (double)filled / (records.Count * 6);
    }
}
