namespace ClientOps.Infrastructure;

/// <summary>
/// Deterministic messy client dataset used for the demo seed, the sample
/// connector and the simulated REST pull. It intentionally contains the
/// problems found in real client exports: duplicate emails with different
/// casing, missing/invalid emails, bad dates, mixed currency formats,
/// inconsistent name casing, unknown statuses and amount outliers.
/// </summary>
public static class SampleData
{
    private static readonly (string Name, string City, string Country)[] People =
    {
        ("Aarav Sharma", "Bengaluru", "India"), ("Priya Nair", "Kochi", "India"),
        ("Rohan Mehta", "Mumbai", "India"), ("Sneha Kulkarni", "Pune", "India"),
        ("James Carter", "Austin", "USA"), ("Emily Nguyen", "Seattle", "United States"),
        ("Liam O'Brien", "Dublin", "Ireland"), ("Sofia Rossi", "Milan", "Italy"),
        ("Hans Mueller", "Berlin", "Germany"), ("Marie Dubois", "Paris", "France"),
        ("Kenji Tanaka", "Tokyo", "Japan"), ("Aisha Khan", "Dubai", "UAE"),
        ("Lucas Silva", "Sao Paulo", "Brazil"), ("Emma Wilson", "London", "UK"),
        ("Noah Brown", "Toronto", "Canada"), ("Mia Garcia", "Madrid", "Spain"),
        ("Vikram Reddy", "Hyderabad", "India"), ("Ananya Iyer", "Chennai", "India"),
        ("Oliver Smith", "Sydney", "Australia"), ("Isabella Conti", "Rome", "Italy"),
        ("Ethan Hunt", "Denver", "US"), ("Ava Thompson", "Chicago", "United States"),
        ("Kabir Malhotra", "Delhi", "India"), ("Divya Menon", "Kochi", "India"),
        ("Finn Murphy", "Cork", "Ireland"), ("Lena Fischer", "Munich", "Deutschland"),
        ("Hugo Laurent", "Lyon", "France"), ("Yuki Sato", "Osaka", "Japan"),
        ("Omar Farouk", "Abu Dhabi", "UAE"), ("Chloe Martin", "Bristol", "United Kingdom"),
        ("Arjun Patel", "Ahmedabad", "India"), ("Kavya Rao", "Bengaluru", "India"),
        ("Ben Carter", "Nashville", "USA"), ("Grace Lee", "Singapore", "Singapore"),
        ("Tom Becker", "Hamburg", "Germany"), ("Nina Petrova", "Sofia", "Bulgaria"),
        ("Raj Verma", "Jaipur", "India"), ("Sara Ali", "Sharjah", "UAE"),
        ("Paul Novak", "Prague", "Czechia"), ("Ivy Chen", "Vancouver", "Canada"),
    };

    private static readonly string[] Statuses =
        { "active", "ACTIVE", "Active", "pending", "trial", "completed", "churned", "inactive" };

    public static List<Dictionary<string, string?>> Generate()
    {
        var records = new List<Dictionary<string, string?>>();
        for (var i = 0; i < People.Length; i++)
        {
            var (name, city, country) = People[i];
            var slug = name.ToLowerInvariant().Replace(" ", ".").Replace("'", "");
            records.Add(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["id"] = $"CUST-{1000 + i}",
                // Every fifth name arrives with messy casing/spacing.
                ["name"] = i % 5 == 0 ? $"  {name.ToUpperInvariant()}  " : name,
                ["email"] = i % 7 == 0 ? $"{slug.ToUpperInvariant()}@Example.COM" : $"{slug}@example.com",
                ["phone"] = $"+91-98{10000000 + i * 137}",
                ["city"] = i % 6 == 0 ? city.ToLowerInvariant() : city,
                ["country"] = country,
                ["status"] = Statuses[i % Statuses.Length],
                ["amount"] = (i % 4) switch
                {
                    0 => $"${1200 + i * 37:N2}",
                    1 => $"{950 + i * 41} USD",
                    2 => $"€{800 + i * 29}",
                    _ => (1500 + i * 53).ToString(),
                },
                ["order_date"] = (i % 3) switch
                {
                    0 => $"2026-{(i % 12) + 1:D2}-{(i % 27) + 1:D2}",
                    1 => $"{(i % 27) + 1:D2}/{(i % 12) + 1:D2}/2026",
                    _ => $"{(i % 27) + 1:D2}-Jan-2026",
                },
            });
        }

        // Duplicates: same email, different casing and id (dedupe must drop these).
        for (var i = 0; i < 8; i++)
        {
            var copy = new Dictionary<string, string?>(records[i * 3], StringComparer.OrdinalIgnoreCase);
            copy["id"] = $"CUST-DUP-{i}";
            copy["email"] = copy["email"]!.ToUpperInvariant();
            copy["name"] = copy["name"]!.Trim().ToLowerInvariant();
            records.Add(copy);
        }

        // Missing and invalid emails.
        records.Add(Row("CUST-2001", "Meera Joshi", "", "Nagpur", "India", "active", "$640", "2026-02-11"));
        records.Add(Row("CUST-2002", "Diego Santos", null, "Lisbon", "Portugal", "pending", "€720", "2026-02-14"));
        records.Add(Row("CUST-2003", "Fatima Noor", "fatima-at-example.com", "Doha", "Qatar", "active", "AED 2,400", "2026-03-01"));
        records.Add(Row("CUST-2004", "Ivan Petrov", "ivan@nodot", "Warsaw", "Poland", "trial", "$310", "2026-03-05"));

        // Bad dates.
        records.Add(Row("CUST-2010", "Hana Kim", "hana.kim@example.com", "Seoul", "South Korea", "active", "$980", "2026-13-45"));
        records.Add(Row("CUST-2011", "Peter Lang", "peter.lang@example.com", "Vienna", "Austria", "active", "€1,150", "not-a-date"));
        records.Add(Row("CUST-2012", "Ruth Ade", "ruth.ade@example.com", "Lagos", "Nigeria", "pending", "$430", "32/01/2026"));

        // Outliers and odd amounts.
        records.Add(Row("CUST-2020", "Mega Corp Buyer", "buyer@megacorp.example.com", "New York", "USA", "active", "$9,999,999", "2026-04-01"));
        records.Add(Row("CUST-2021", "Refund Case", "refund@example.com", "Leeds", "UK", "cancelled", "(450)", "2026-04-03"));
        records.Add(Row("CUST-2022", "Rupee Client", "rupee.client@example.in", "Indore", "India", "active", "₹85,000", "2026-04-06"));
        records.Add(Row("CUST-2023", "No Amount Ltd", "no.amount@example.com", "Perth", "Australia", "active", "", "2026-04-08"));

        // Unknown status, missing id, missing name (kept via email), unidentifiable (rejected).
        records.Add(Row("CUST-2030", "Zoe Laurent", "zoe.laurent@example.com", "Nice", "France", "VIP-GOLD", "€2,050", "2026-05-02"));
        records.Add(Row("", "No Id Person", "no.id@example.com", "Oslo", "Norway", "active", "$515", "2026-05-04"));
        records.Add(Row("CUST-2032", "", "nameless.person@example.com", "Porto", "Portugal", "active", "€610", "2026-05-06"));
        records.Add(Row("", "", "", "", "", "", "", ""));
        records.Add(Row("CUST-2034", "", "also-not-an-email", "", "", "???", "abc", "whenever"));

        return records;
    }

    private static Dictionary<string, string?> Row(
        string id, string name, string? email, string city, string country,
        string status, string amount, string date) =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = id, ["name"] = name, ["email"] = email, ["phone"] = null,
            ["city"] = city, ["country"] = country, ["status"] = status,
            ["amount"] = amount, ["order_date"] = date,
        };
}
