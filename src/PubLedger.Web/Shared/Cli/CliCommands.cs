using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PubLedger.Core.Shared;
using PubLedger.Web.Shared.Data;
using PubLedger.Web.Shared.Identity;

namespace PubLedger.Web.Shared.Cli;

/// <summary>Sunucuyu başlatmadan çalışan yönetim komutları (docs/development.md).</summary>
public static class CliCommands
{
    public const int Success = 0;
    public const int Failure = 1;

    private const int MaxDisplayNameLength = 100;
    private const string UnknownUser = "bu kullanıcı adı yok.";

    private static readonly string _usage = $"""
        Kullanım:
          migrate
          user add --username <ad> --name <görünen ad> --role <{string.Join('|', Roles.All)}>
          user reset-password --username <ad>
          user reset-two-factor --username <ad>
        """;

    public static bool IsCommand(string[] args) => args is ["migrate" or "user", ..];

    public static async Task<int> RunAsync(
        IServiceProvider services,
        string[] args,
        TextWriter output,
        TextWriter error,
        Func<string, string?> readPassword)
    {
        if (string.IsNullOrEmpty(services.GetRequiredService<IConfiguration>().GetConnectionString("PubLedger")))
        {
            await error.WriteLineAsync("Bağlantı ayarı eksik: ConnectionStrings:PubLedger (docs/development.md).");
            return Failure;
        }

        await using var scope = services.CreateAsyncScope();
        try
        {
            switch (args)
            {
                case ["migrate"]:
                    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
                    await output.WriteLineAsync("Veritabanı hazır.");
                    return Success;
                case ["user", "add", "--username", var userName, "--name", var displayName, "--role", var role]:
                    return await ReportAsync(
                        await AddUserAsync(
                            scope.ServiceProvider, userName.Trim(), displayName.Trim(), role, readPassword),
                        $"Hesap açıldı: {userName.Trim()} ({role})",
                        "Hesap açılmadı");
                case ["user", "reset-password", "--username", var userName]:
                    return await ReportAsync(
                        await ResetPasswordAsync(scope.ServiceProvider, userName.Trim(), readPassword),
                        $"Parola değiştirildi: {userName.Trim()}. Açık oturumlar kapatıldı.",
                        "Parola değiştirilmedi");
                case ["user", "reset-two-factor", "--username", var userName]:
                    return await ReportAsync(
                        await ResetTwoFactorAsync(scope.ServiceProvider, userName.Trim()),
                        $"İkinci adım sıfırlandı: {userName.Trim()}. Sonraki girişte yeniden kurulacak.",
                        "İkinci adım sıfırlanmadı");
                default:
                    await error.WriteLineAsync(_usage);
                    return Failure;
            }
        }
        catch (Exception exception) when (IsDatabaseFailure(exception))
        {
            await error.WriteLineAsync(
                "Veritabanı işlemi başarısız. Bağlantı ayarını ve 'migrate' komutunun çalıştırıldığını kontrol edin.");
            await error.WriteLineAsync(exception.GetBaseException().Message);
            return Failure;
        }

        async Task<int> ReportAsync(string? problem, string success, string failure)
        {
            if (problem is not null)
            {
                await error.WriteLineAsync($"{failure}: {problem}");
                return Failure;
            }

            await output.WriteLineAsync(success);
            return Success;
        }
    }

    /// <summary>Zaman aşımı ve kopan bağlantıda en içteki hata DbException değildir; zincirin tamamına bakılır.</summary>
    private static bool IsDatabaseFailure(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is DbException)
            {
                return true;
            }
        }

        return false;
    }

    /// <returns>Hesap açıldıysa null, açılmadıysa nedeni.</returns>
    private static async Task<string?> AddUserAsync(
        IServiceProvider services, string userName, string displayName, string role, Func<string, string?> readPassword)
    {
        if (!Roles.All.Contains(role))
        {
            return $"rol yalnız {string.Join(" veya ", Roles.All)} olabilir.";
        }

        if (userName.Length == 0 || !userName.All(IdentitySetup.AllowedUserNameCharacters.Contains))
        {
            return "kullanıcı adı yalnız İngilizce harf, rakam, nokta, alt çizgi ve tire içerebilir.";
        }

        if (displayName.Length is 0 or > MaxDisplayNameLength)
        {
            return $"görünen ad 1–{MaxDisplayNameLength} karakter olmalı.";
        }

        var users = services.GetRequiredService<UserManager<AppUser>>();
        if (await users.FindByNameAsync(userName) is not null)
        {
            return "bu kullanıcı adı zaten var.";
        }

        if (ReadNewPassword(readPassword, out var password) is { } passwordProblem)
        {
            return passwordProblem;
        }

        // Hesap ile rolü birlikte kaydedilir: rolsüz hesap kalmaz.
        await using var transaction = await services.GetRequiredService<AppDbContext>().Database.BeginTransactionAsync();
        var user = new AppUser { UserName = userName, DisplayName = displayName };
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, role);
        }

        if (!result.Succeeded)
        {
            return string.Join(" ", result.Errors.Select(identityError => identityError.Description));
        }

        await transaction.CommitAsync();
        return null;
    }

    private static async Task<string?> ResetPasswordAsync(
        IServiceProvider services, string userName, Func<string, string?> readPassword)
    {
        if (await services.GetRequiredService<UserManager<AppUser>>().FindByNameAsync(userName) is null)
        {
            return UnknownUser;
        }

        if (ReadNewPassword(readPassword, out var password) is { } problem)
        {
            return problem;
        }

        return await services.GetRequiredService<SignInService>().ResetPasswordAsync(userName, password)
            ? null
            : UnknownUser;
    }

    private static async Task<string?> ResetTwoFactorAsync(IServiceProvider services, string userName)
    {
        if (await services.GetRequiredService<UserManager<AppUser>>().FindByNameAsync(userName) is not { } user)
        {
            return UnknownUser;
        }

        if (!await services.GetRequiredService<AppDbContext>().IsOwnerAsync(user.Id))
        {
            return $"ikinci adım yalnız {Roles.Owner} hesabında vardır.";
        }

        return await services.GetRequiredService<TwoFactorService>().ResetAsync(user.Id)
            ? null
            : "bu hesapta ikinci adım kurulu değil.";
    }

    /// <returns>Parola uygunsa null, değilse nedeni.</returns>
    private static string? ReadNewPassword(Func<string, string?> readPassword, out string password)
    {
        password = readPassword("Parola: ") ?? "";
        if (string.IsNullOrWhiteSpace(password)
            || password.Length is < IdentitySetup.MinPasswordLength or > IdentitySetup.MaxPasswordLength)
        {
            return $"parola {IdentitySetup.MinPasswordLength}–{IdentitySetup.MaxPasswordLength} karakter olmalı.";
        }

        return readPassword("Parola (tekrar): ") == password ? null : "iki parola aynı değil.";
    }
}
