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
    private const string TemplateDatabase = "publedger_template";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private int _databaseCount;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        var template = await CreateDatabaseAsync($"CREATE DATABASE {TemplateDatabase}", TemplateDatabase);
        await using var app = new AppFactory(template);
        var exitCode = await app.RunCommandAsync("migrate");
        Assert.Equal(CliCommands.Success, exitCode.ExitCode);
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
