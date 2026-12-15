using Npgsql;
using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace QeShowcase.Tests;

// Release safety: apply the next release's migration to a database that already holds data,
// and prove nothing is lost, totals are unchanged, new columns are filled, and rollback works.
[TestFixture, Category("docker"), Category("migration")]
public class MigrationTests
{
    private PostgreSqlContainer? _db;
    private string Sql(string file) => File.ReadAllText(Path.Combine(
        TestContext.CurrentContext.TestDirectory, "..", "..", "..", "db", "migrations", file));

    [SetUp]
    public async Task FreshDatabase()
    {
        try
        {
            _db = new PostgreSqlBuilder("postgres:17-alpine").Build();
            await _db.StartAsync();
        }
        catch (Exception e) { Assert.Ignore($"Docker is not running ({e.GetType().Name})."); }
    }

    [TearDown] public async Task Drop() { if (_db != null) await _db.DisposeAsync(); }

    private async Task<NpgsqlConnection> Open()
    {
        var c = new NpgsqlConnection(_db!.GetConnectionString());
        await c.OpenAsync();
        return c;
    }

    private static async Task Exec(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection c, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, c);
        return (T)(await cmd.ExecuteScalarAsync())!;
    }

    private async Task SeedV1(NpgsqlConnection c, int rowsPerTenant)
    {
        await Exec(c, Sql("V1__initial.sql"));
        foreach (var t in new[] { "acme", "globex", "initech" })
            await Exec(c, $"""
                INSERT INTO invoices (tenant, customer, subtotal, gst, total, created_utc)
                SELECT '{t}', 'Customer ' || g, g * 10.00, g * 1.00, g * 11.00, now() - (g || ' days')::interval
                FROM generate_series(1, {rowsPerTenant}) AS g;
                """);
    }

    [Test, Category("regression")]
    public async Task V2_KeepsAllDataAndTotals_AndFillsNewColumns()
    {
        await using var c = await Open();
        await SeedV1(c, 500);
        var countBefore = await Scalar<long>(c, "SELECT count(*) FROM invoices");
        var sumBefore = await Scalar<decimal>(c, "SELECT sum(total) FROM invoices");
        var perTenantBefore = await Scalar<long>(c, "SELECT count(*) FROM invoices WHERE tenant = 'globex'");

        await Exec(c, Sql("V2__status_and_due_date.sql"));

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await Scalar<long>(c, "SELECT count(*) FROM invoices"), Is.EqualTo(countBefore), "rows lost");
            Assert.That(await Scalar<decimal>(c, "SELECT sum(total) FROM invoices"), Is.EqualTo(sumBefore), "totals changed");
            Assert.That(await Scalar<long>(c, "SELECT count(*) FROM invoices WHERE tenant = 'globex'"), Is.EqualTo(perTenantBefore), "tenant data moved");
            Assert.That(await Scalar<long>(c, "SELECT count(*) FROM invoices WHERE status <> 'Issued'"), Is.EqualTo(0));
            Assert.That(await Scalar<long>(c, "SELECT count(*) FROM invoices WHERE due_date <> (created_utc AT TIME ZONE 'UTC')::date + 30"), Is.EqualTo(0));
        });
    }

    [Test, Category("regression")]
    public async Task V2_RejectsInvalidStatus()
    {
        await using var c = await Open();
        await SeedV1(c, 1);
        await Exec(c, Sql("V2__status_and_due_date.sql"));
        Assert.ThrowsAsync<PostgresException>(() =>
            Exec(c, "UPDATE invoices SET status = 'Deleted' WHERE id = 1"));
    }

    [Test, Category("regression")]
    public async Task V2_Rollback_RestoresV1Schema_WithoutDataLoss()
    {
        await using var c = await Open();
        await SeedV1(c, 200);
        var sumBefore = await Scalar<decimal>(c, "SELECT sum(total) FROM invoices");

        await Exec(c, Sql("V2__status_and_due_date.sql"));
        await Exec(c, Sql("V2__status_and_due_date.down.sql"));

        var columns = await Scalar<long>(c,
            "SELECT count(*) FROM information_schema.columns WHERE table_name = 'invoices' AND column_name IN ('status','due_date')");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(columns, Is.EqualTo(0), "rollback left V2 columns behind");
            Assert.That(await Scalar<decimal>(c, "SELECT sum(total) FROM invoices"), Is.EqualTo(sumBefore));
        });
    }

    [Test, Category("performance")]
    public async Task V2_OnLargeTable_FinishesWithinMaintenanceWindow()
    {
        await using var c = await Open();
        await SeedV1(c, 100_000);   // 300,000 invoices
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await Exec(c, Sql("V2__status_and_due_date.sql"));
        sw.Stop();
        TestContext.Progress.WriteLine($"[migration] V2 on 300,000 rows took {sw.Elapsed.TotalSeconds:F1}s");
        Assert.That(sw.Elapsed, Is.LessThan(TimeSpan.FromSeconds(60)));
    }
}
