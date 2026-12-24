using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using PubLedger.Web.Shared.Data;

namespace PubLedger.Web.Shared.Cli;

/// <summary>Sunucuyu başlatmadan çalışan yönetim komutları (docs/development.md).</summary>
public static class CliCommands
{
    public const int Success = 0;
    public const int Failure = 1;

    public static bool IsCommand(string[] args) => args is ["migrate", ..];

    public static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextWriter output, TextWriter error)
    {
        await using var scope = services.CreateAsyncScope();
        try
        {
            return await MigrateAsync(scope.ServiceProvider, output);
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException { InnerException: DbException })
        {
            await error.WriteLineAsync(
                "Veritabanı işlemi başarısız. Bağlantı ayarını ve 'migrate' komutunun çalıştırıldığını kontrol edin.");
            await error.WriteLineAsync(exception.GetBaseException().Message);
            return Failure;
        }
    }

    private static async Task<int> MigrateAsync(IServiceProvider services, TextWriter output)
    {
        await services.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        await output.WriteLineAsync("Veritabanı hazır.");
        return Success;
    }
}
