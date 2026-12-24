using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PubLedger.Web.Shared.Cli;
using PubLedger.Web.Shared.Data;
using Xunit;

namespace PubLedger.Web.Tests;

[Collection(PostgresGroup.Name)]
[Trait("Category", "Integration")]
public class UserCommandTests(PostgresFixture postgres)
{
    private const string ValidPassword = "dogru at pil zimba";

    [Theory]
    [InlineData("Sahip", 12)]
    [InlineData("Müdür", 128)]
    public async Task UserAdd_WithValidInput_CreatesAccountWithItsSingleRole(string role, int passwordLength)
    {
        await using var app = await CreateAppAsync();
        var password = new string('a', passwordLength);

        var result = await app.AddUserAsync("ayse", "Ayşe Yılmaz", role, password);

        Assert.Equal(CliCommands.Success, result.ExitCode);
        Assert.DoesNotContain(password, result.Output + result.Error, StringComparison.Ordinal);
        await using var scope = app.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByNameAsync("ayse");
        Assert.NotNull(user);
        Assert.Equal("Ayşe Yılmaz", user.DisplayName);
        Assert.Equal([role], await users.GetRolesAsync(user));
        Assert.True(await users.CheckPasswordAsync(user, password));
    }

    [Theory]
    [InlineData("ayse", "Garson", ValidPassword, ValidPassword, "rol yalnız")]
    [InlineData("ayse", "sahip", ValidPassword, ValidPassword, "rol yalnız")]
    [InlineData("ayşe", "Sahip", ValidPassword, ValidPassword, "kullanıcı adı yalnız")]
    [InlineData("", "Sahip", ValidPassword, ValidPassword, "kullanıcı adı yalnız")]
    [InlineData("ayse", "Sahip", "onbirkarakt", "onbirkarakt", "12–128 karakter")]
    [InlineData("ayse", "Sahip", "             ", "             ", "12–128 karakter")]
    [InlineData("ayse", "Sahip", ValidPassword, "baska bir parola", "iki parola aynı değil")]
    public async Task UserAdd_WithInvalidInput_FailsAndCreatesNothing(
        string userName, string role, string password, string repeated, string expectedError)
    {
        await using var app = await CreateAppAsync();

        var result = await app.RunCommandAsync(
            [password, repeated], ["user", "add", "--username", userName, "--name", "Ayşe", "--role", role]);

        await AssertRejectedAsync(app, result, expectedError, expectedUserCount: 0);
        Assert.DoesNotContain(password, result.Output + result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UserAdd_With129CharacterPassword_FailsAndCreatesNothing()
    {
        await using var app = await CreateAppAsync();

        var result = await app.AddUserAsync("ayse", "Ayşe", "Sahip", new string('a', 129));

        await AssertRejectedAsync(app, result, "12–128 karakter", expectedUserCount: 0);
    }

    [Theory]
    [InlineData("idil")]
    [InlineData("IDIL")]
    public async Task UserAdd_WhenUserNameExistsInAnyCase_Fails(string secondName)
    {
        await using var app = await CreateAppAsync();
        Assert.Equal(CliCommands.Success, (await app.AddUserAsync("idil", "İdil", "Sahip", ValidPassword)).ExitCode);

        var result = await app.AddUserAsync(secondName, "Başka", "Müdür", ValidPassword);

        await AssertRejectedAsync(app, result, "zaten var", expectedUserCount: 1);
    }

    [Fact]
    public async Task User_WithUnknownArguments_ShowsUsageAndFails()
    {
        await using var app = await CreateAppAsync();

        var result = await app.RunCommandAsync("user", "add", "ayse");

        await AssertRejectedAsync(app, result, "Kullanım:", expectedUserCount: 0);
    }

    private static async Task AssertRejectedAsync(
        AppFactory app, CommandResult result, string expectedError, int expectedUserCount)
    {
        Assert.Equal(CliCommands.Failure, result.ExitCode);
        Assert.Contains(expectedError, result.Error, StringComparison.Ordinal);
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(expectedUserCount, await db.Users.CountAsync(TestContext.Current.CancellationToken));
    }

    private async Task<AppFactory> CreateAppAsync() => new(await postgres.CreateMigratedDatabaseAsync());
}
