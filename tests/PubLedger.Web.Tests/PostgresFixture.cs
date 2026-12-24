using Npgsql;
using PubLedger.Web.Shared.Cli;
using Testcontainers.PostgreSql;
using Xunit;

namespace PubLedger.Web.Tests;

/// <summary>
/// Entegrasyon testlerinin ortak PostgreSQL container'ı: her çalıştırmada taze açılır, sonunda kapanır.
/// Her test, migration'ı uygulanmış bir şablondan kopyalanan kendi veritabanını alır.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    /// <summary>CreateAppWithAccountsAsync hesaplarının parolası.</summary>
    public const string Password = "dogru at pil zimba";

    private const string TemplateDatabase = "publedger_template";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private int _databaseCount;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var template = await CreateDatabaseAsync($"CREATE DATABASE {TemplateDatabase}", TemplateDatabase);
        await using var app = new AppFactory(template);
        var result = await app.RunCommandAsync("migrate");
        Assert.Equal(CliCommands.Success, result.ExitCode);
    }

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public Task<string> CreateEmptyDatabaseAsync()
    {
        var name = NextName();
        return CreateDatabaseAsync($"CREATE DATABASE {name}", name);
    }

    public Task<string> CreateMigratedDatabaseAsync()
    {
        var name = NextName();
        return CreateDatabaseAsync($"CREATE DATABASE {name} TEMPLATE {TemplateDatabase}", name);
    }

    /// <summary>Migration'ı uygulanmış ve hesapları açılmış bir veritabanına bağlı uygulama.</summary>
    public async Task<AppFactory> CreateAppWithAccountsAsync()
    {
        var app = new AppFactory(await CreateMigratedDatabaseAsync());
        Assert.Equal(CliCommands.Success, (await app.AddUserAsync("idil", "İdil Sahip", "Sahip", Password)).ExitCode);
        Assert.Equal(CliCommands.Success, (await app.AddUserAsync("mert", "Mert Müdür", "Müdür", Password)).ExitCode);
        return app;
    }

    /// <summary>Aynı uygulama, Sahip'in ikinci adımı kurulmuş olarak.</summary>
    public async Task<(AppFactory App, Owner Owner)> CreateAppWithOwnerAsync()
    {
        var app = await CreateAppWithAccountsAsync();
        using var browser = app.CreateBrowser();
        return (app, await browser.SetUpOwnerAsync(app.Clock));
    }

    public async Task DropDatabaseAsync(string connectionString)
    {
        var name = new NpgsqlConnectionStringBuilder(connectionString).Database;
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"DROP DATABASE {name} WITH (FORCE)", connection);
        await command.ExecuteNonQueryAsync();
    }

    private string NextName() => $"test_{Interlocked.Increment(ref _databaseCount)}";

    private async Task<string> CreateDatabaseAsync(string sql, string name)
    {
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();

        // Havuz kapalı: açık kalan bağlantı şablonun kopyalanmasını engeller.
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString())
        {
            Database = name,
            Pooling = false,
        }.ConnectionString;
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresGroup : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
