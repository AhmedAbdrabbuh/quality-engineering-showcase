using Microsoft.Extensions.Configuration;

namespace QeShowcase.Support;

// Picks settings and test data for the environment named in TEST_ENV (default: dev).
// Local:  TEST_ENV=staging dotnet test
// CI:     the pipeline sets TEST_ENV and injects secrets as environment variables.
public static class TestEnv
{
    public static readonly string Name =
        Environment.GetEnvironmentVariable("TEST_ENV") ?? "dev";

    private static readonly IConfiguration Config = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("Config/appsettings.json")
        .AddJsonFile($"Config/appsettings.{Name}.json", optional: true)
        .AddEnvironmentVariables()   // CI secrets override files
        .Build();

    public static string BaseUrl => Config["BaseUrl"]!;

    // Real systems: TEST_PASSWORD comes only from CI secrets.
    // saucedemo publishes its demo password, so it falls back to the config file here.
    public static string Password => Config["TEST_PASSWORD"] ?? Config["DemoPassword"]!;

    // Unique per run, so parallel runs and environments never clash on data.
    public static readonly string RunId =
        $"{Config["RunPrefix"] ?? Name}-{Environment.GetEnvironmentVariable("GITHUB_RUN_ID") ?? DateTime.UtcNow.ToString("yyyyMMddHHmmss")}";

    public static string DataPath(string file) =>
        Path.Combine(AppContext.BaseDirectory, "TestData", Name, file);
}
