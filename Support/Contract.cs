using System.Text.Json;

namespace QeShowcase.Support;

// Lightweight consumer-driven contract: the UI (consumer) declares the fields and types it relies on.
// The SAME contract is checked against our UI mocks and against the real API, so mocks can't drift.
// (Pact does this with a broker and provider verification; this is the same idea, small enough to read.)
public static class Contract
{
    public static Dictionary<string, string> Load(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Contracts", file);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("fields").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.GetString()!);
    }

    public static List<string> Violations(JsonElement item, Dictionary<string, string> fields)
    {
        var problems = new List<string>();
        foreach (var (name, type) in fields)
        {
            if (!item.TryGetProperty(name, out var v)) { problems.Add($"missing '{name}'"); continue; }
            var actual = v.ValueKind switch
            {
                JsonValueKind.Number => "number", JsonValueKind.String => "string",
                JsonValueKind.Array => "array", JsonValueKind.Object => "object",
                JsonValueKind.True or JsonValueKind.False => "boolean", _ => "null"
            };
            if (actual != type) problems.Add($"'{name}' is {actual}, contract says {type}");
        }
        return problems;
    }
}
