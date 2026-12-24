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

    public async Task<CommandResult> RunCommandAsync(params string[] args)
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var exitCode = await CliCommands.RunAsync(Services, args, output, error);
        return new CommandResult(exitCode, output.ToString(), error.ToString());
    }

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
