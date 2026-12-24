using PubLedger.Core.Shared;
using Xunit;

namespace PubLedger.Core.Tests;

public class RolesTests
{
    [Fact]
    public void All_ContainsExactlyOwnerAndManager()
    {
        Assert.Equal(["Sahip", "Müdür"], Roles.All);
    }
}
