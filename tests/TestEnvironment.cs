using System.Globalization;
using System.Runtime.CompilerServices;
using Xunit;

namespace PubLedger.Tests;

/// <summary>
/// Testler her makinede aynı kültür ve saat diliminde koşar (docs/testing.md, Determinizm).
/// İki test projesine bağlantılı dosyadır.
/// </summary>
public class TestEnvironment
{
    private const string Culture = "tr-TR";
    private const string TimeZone = "Europe/Istanbul";

    [ModuleInitializer]
    internal static void Pin()
    {
        var culture = CultureInfo.GetCultureInfo(Culture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = culture;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        Environment.SetEnvironmentVariable("TZ", TimeZone);
        TimeZoneInfo.ClearCachedData();
    }

    [Fact]
    public void Tests_Always_RunInTurkishCultureAndIstanbulTime()
    {
        Assert.Equal(Culture, CultureInfo.CurrentCulture.Name);
        Assert.Equal(TimeZone, TimeZoneInfo.Local.Id);
    }
}
