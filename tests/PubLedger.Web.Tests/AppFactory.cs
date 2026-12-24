using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using PubLedger.Web.Shared.Cli;

namespace PubLedger.Web.Tests;

/// <summary>Uygulamanın bir örneği: verilen veritabanına bağlı, saati testin elinde.</summary>
public sealed class AppFactory(string connectionString) : WebApplicationFactory<Program>
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 17, 20, 0, 0, TimeSpan.Zero));

    public Task<CommandResult> RunCommandAsync(params string[] args) => RunCommandAsync([], args);

    /// <param name="passwords">Komutun sorduğu parolalara sırayla verilecek yanıtlar.</param>
    public async Task<CommandResult> RunCommandAsync(string[] passwords, string[] args)
    {
        var answers = new Queue<string>(passwords);
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var exitCode = await CliCommands.RunAsync(Services, args, output, error, _ => answers.TryDequeue(out var answer) ? answer : null);
        return new CommandResult(exitCode, output.ToString(), error.ToString());
    }

    public Task<CommandResult> AddUserAsync(string userName, string displayName, string role, string password) =>
        RunCommandAsync(
            [password, password],
            ["user", "add", "--username", userName, "--name", displayName, "--role", role]);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:PubLedger", connectionString);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
        });
    }
}

public sealed record CommandResult(int ExitCode, string Output, string Error);
