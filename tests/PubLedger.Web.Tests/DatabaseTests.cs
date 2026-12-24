using System.Net;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PubLedger.Web.Shared.Cli;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class DatabaseTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migrate_OnEmptyDatabase_CreatesExactlyTheTwoRoles()
    {
        await using var app = new AppFactory(await postgres.CreateEmptyDatabaseAsync());

        var result = await app.RunCommandAsync("migrate");

        Assert.Equal(CliCommands.Success, result.ExitCode);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(
            ["Müdür", "Sahip"],
            await db.Roles.OrderBy(role => role.Name).Select(role => role.Name!).ToListAsync(TestContext.Current.CancellationToken));
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Migrate_WhenRunTwice_Succeeds()
    {
        await using var app = new AppFactory(await postgres.CreateMigratedDatabaseAsync());

        var result = await app.RunCommandAsync("migrate");

        Assert.Equal(CliCommands.Success, result.ExitCode);
    }

    [Fact]
    public async Task Migrate_WhenDatabaseIsUnreachable_FailsWithMessage()
    {
        await using var app = new AppFactory("Host=127.0.0.1;Port=1;Database=x;Username=x;Password=gizli-parola;Timeout=2");

        var result = await app.RunCommandAsync("migrate");

        Assert.Equal(CliCommands.Failure, result.ExitCode);
        Assert.Contains("Veritabanı işlemi başarısız", result.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("gizli-parola", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Account_AfterMigrateAndRestart_CanStillLogIn()
    {
        var database = await postgres.CreateEmptyDatabaseAsync();
        await using (var first = new AppFactory(database))
        {
            Assert.Equal(CliCommands.Success, (await first.RunCommandAsync("migrate")).ExitCode);
            Assert.Equal(
                CliCommands.Success,
                (await first.AddUserAsync("mert", "Mert", "Müdür", PostgresFixture.Password)).ExitCode);
        }

        await using var restarted = new AppFactory(database);
        using var browser = restarted.CreateBrowser();
        await browser.LogInAsync("mert", PostgresFixture.Password);

        Assert.True(await browser.IsLoggedInAsync());
    }

    [Fact]
    public async Task Migrate_WhenDatabaseDoesNotAnswer_FailsWithMessage()
    {
        using var silentServer = new TcpListener(IPAddress.Loopback, 0);
        silentServer.Start();
        var port = ((IPEndPoint)silentServer.LocalEndpoint).Port;
        await using var app = new AppFactory($"Host=127.0.0.1;Port={port};Database=x;Username=x;Password=x;Timeout=1");

        var result = await app.RunCommandAsync("migrate");

        Assert.Equal(CliCommands.Failure, result.ExitCode);
        Assert.Contains("Veritabanı işlemi başarısız", result.Error, StringComparison.Ordinal);
    }
}
