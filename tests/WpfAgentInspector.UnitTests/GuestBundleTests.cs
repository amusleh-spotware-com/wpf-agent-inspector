using System.IO;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Remote;

namespace WpfAgentInspector.UnitTests;

public sealed class GuestBundleTests
{
    [Fact]
    public async Task CreateAsync_IntoTheToolsOwnFolder_IsRefusedInsteadOfCopyingItselfForever()
    {
        var inside = Path.Combine(AppContext.BaseDirectory, "bundle-here");

        if (Directory.Exists(inside))
            Directory.Delete(inside, recursive: true);

        var refusal = await Assert.ThrowsAsync<ServerException>(() => GuestBundle.CreateAsync(inside, TestContext.Current.CancellationToken));

        Assert.Equal("InvalidArgument", refusal.Code);
        Assert.False(Directory.Exists(inside));
    }
}
