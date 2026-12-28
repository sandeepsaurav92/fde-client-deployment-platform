using ClientOps.Core;
using Xunit;

namespace ClientOps.Tests;

public class CleaningTests
{
    private static Dictionary<string, string?> Raw(params (string Key, string? Value)[] fields) =>
        fields.ToDictionary(f => f.Key, f => f.Value, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void NormalizeName_TrimsCollapsesAndTitleCases()
    {
        Assert.Equal("John Smith", RecordCleaner.NormalizeName("  jOHN    sMITH  "));
        Assert.Equal("", RecordCleaner.NormalizeName("   "));
        Assert.Equal("", RecordCleaner.NormalizeName(null));
    }

    [Theory]
    [InlineData("$1,200.50", 1200.50, "USD")]
    [InlineData("1200 USD", 1200, "USD")]
    [InlineData("€950", 950, "EUR")]
    [InlineData("£300.25", 300.25, "GBP")]
    [InlineData("₹85,000", 85000, "INR")]
    [InlineData("AED 2,400", 2400, "AED")]
    [InlineData("(450)", -450, "USD")]
    public void ParseCurrency_HandlesClientFormats(string input, double expected, string currency)
    {
        var issues = new List<string>();
        var (amount, parsedCurrency) = RecordCleaner.ParseCurrency(input, issues);
        Assert.Equal((decimal)expected, amount);
        Assert.Equal(currency, parsedCurrency);
    }

    [Fact]
    public void ParseCurrency_UnparseableAndOutlierAreFlagged()
    {
        var issues = new List<string>();
        var (amount, _) = RecordCleaner.ParseCurrency("abc", issues);
        Assert.Null(amount);
        Assert.Contains(issues, i => i.Contains("unparseable"));

        issues.Clear();
        var (big, _) = RecordCleaner.ParseCurrency("$9,999,999", issues);
        Assert.Equal(9999999m, big);
        Assert.Contains(issues, i => i.Contains("outlier"));
    }

    [Theory]
    [InlineData("2026-01-15", "2026-01-15")]
    [InlineData("15/01/2026", "2026-01-15")]
    [InlineData("15-Jan-2026", "2026-01-15")]
    [InlineData("2026-01-15T10:30:00", "2026-01-15")]
    public void ParseDate_NormalizesToIso(string input, string expected)
    {
        var issues = new List<string>();
        Assert.Equal(expected, RecordCleaner.ParseDate(input, issues));
    }

    [Theory]
    [InlineData("2026-13-45")]
    [InlineData("32/01/2026")]
    [InlineData("not-a-date")]
    public void ParseDate_InvalidDatesBecomeNullWithIssue(string input)
    {
        var issues = new List<string>();
        Assert.Null(RecordCleaner.ParseDate(input, issues));
        Assert.Contains(issues, i => i.Contains("invalid date"));
    }

    [Fact]
    public void Clean_MessyRecordIsNormalizedWithIssues()
    {
        var result = RecordCleaner.Clean(Raw(
            ("id", " CUST-1 "), ("name", "  jANE   doe "), ("email", " Jane.Doe@EXAMPLE.com "),
            ("city", "london"), ("country", "UK"), ("status", "ACTIVE"),
            ("amount", "$1,200.50"), ("order_date", "15/01/2026")), 0, "csv-upload");

        Assert.False(result.Rejected);
        var record = result.Record!;
        Assert.Equal("Jane Doe", record.Name);
        Assert.Equal("jane.doe@example.com", record.Email);
        Assert.Equal("London", record.City);
        Assert.Equal("United Kingdom", record.Country);
        Assert.Equal("active", record.Status);
        Assert.Equal(1200.50m, record.Amount);
        Assert.Equal("2026-01-15", record.OrderDate);
    }

    [Fact]
    public void Clean_RecordWithNoNameOrEmailIsRejected()
    {
        var result = RecordCleaner.Clean(Raw(
            ("id", ""), ("name", ""), ("email", "not-an-email")), 0, "csv-upload");
        Assert.True(result.Rejected);
        Assert.Null(result.Record);
    }

    [Fact]
    public void Clean_MissingNameFallsBackToEmailPrefix()
    {
        var result = RecordCleaner.Clean(Raw(
            ("id", "CUST-2"), ("name", ""), ("email", "nameless.person@example.com"),
            ("status", "active"), ("amount", "100"), ("order_date", "2026-01-01")), 0, "json-upload");
        Assert.False(result.Rejected);
        Assert.Equal("Nameless Person", result.Record!.Name);
        Assert.Contains(result.Record.Issues, i => i.Contains("missing name"));
    }

    [Fact]
    public void Deduplicate_ByNormalizedEmailKeepsFirst()
    {
        ClientRecord Record(string id, string? email) => new() { Id = id, Name = "A", Email = email };
        var (kept, removed) = RecordCleaner.Deduplicate(new[]
        {
            Record("1", "a@example.com"), Record("2", "A@EXAMPLE.COM"),
            Record("3", "b@example.com"), Record("3", null), Record("3", null),
        });
        Assert.Equal(3, kept.Count);
        Assert.Equal(2, removed);
        Assert.Equal("1", kept[0].Id);
    }

    [Fact]
    public void QualityScorer_CleanDataScoresHigherThanMessyData()
    {
        var clean = new List<ClientRecord>
        {
            new() { Id = "1", Name = "A", Email = "a@example.com", City = "London",
                    Status = "active", Amount = 100, OrderDate = "2026-01-01" },
        };
        var messy = new List<ClientRecord>
        {
            new() { Id = "1", Name = "A", Status = "unknown", Issues = new() { "missing email" } },
        };
        var cleanScore = QualityScorer.Score(1, 0, 0, clean);
        var messyScore = QualityScorer.Score(4, 1, 1, messy);
        Assert.Equal(100, cleanScore.Score);
        Assert.True(messyScore.Score < cleanScore.Score);
        Assert.Equal(25, messyScore.DuplicateRate);
        Assert.Equal(25, messyScore.InvalidRate);
    }

    [Fact]
    public void ParseCsv_HandlesQuotedCommasAndHeaders()
    {
        var records = RecordParsers.ParseCsv(
            "id,name,email,amount\n1,\"Smith, John\",john@example.com,\"$1,200\"\n2,Jane,jane@example.com,300\n");
        Assert.Equal(2, records.Count);
        Assert.Equal("Smith, John", records[0]["name"]);
        Assert.Equal("$1,200", records[0]["amount"]);
    }

    [Fact]
    public void ParseJson_ArrayAndWrappedObject()
    {
        var fromArray = RecordParsers.ParseJson(
            "[{\"id\":\"1\",\"name\":\"Jane\",\"amount\":1200}]");
        Assert.Single(fromArray);
        Assert.Equal("1200", fromArray[0]["amount"]);

        var wrapped = RecordParsers.ParseJson("{\"customers\":[{\"id\":\"2\",\"name\":\"John\"}]}");
        Assert.Single(wrapped);
        Assert.Equal("John", wrapped[0]["name"]);
    }

    [Fact]
    public void ParseJson_InvalidPayloadThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => RecordParsers.ParseJson("{not json"));
        Assert.Throws<FormatException>(() => RecordParsers.ParseJson("{\"unexpected\":true}"));
    }
}
