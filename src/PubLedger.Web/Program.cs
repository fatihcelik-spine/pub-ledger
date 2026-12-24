using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Cli;
using PubLedger.Web.Shared.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<AppDbContext>(options => options
    .UseNpgsql(builder.Configuration.GetConnectionString("PubLedger"))
    .UseSnakeCaseNamingConvention());

var app = builder.Build();

if (CliCommands.IsCommand(args))
{
    return await CliCommands.RunAsync(app.Services, args, Console.Out, Console.Error);
}

await app.RunAsync();
return CliCommands.Success;
