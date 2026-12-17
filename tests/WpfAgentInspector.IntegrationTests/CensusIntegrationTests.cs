using System.IO;
using System.Text.RegularExpressions;
using WpfAgentInspector.Agent.Hosting;

namespace WpfAgentInspector.IntegrationTests;

public sealed class CensusIntegrationTests
{
    [Fact]
    public void EveryAgentCommand_IsCalledByAnIntegrationTest()
    {
        var sources = string.Join('\n', Directory.EnumerateFiles(Path.Combine(Root(), "tests", "WpfAgentInspector.IntegrationTests"), "*.cs", SearchOption.AllDirectories).Select(File.ReadAllText));
        var uncalled = CommandRouter.Create().Names.Where(name => !Regex.IsMatch(sources, @"(TextAsync|SendAsync)\(""" + Regex.Escape(name) + "\"")).ToList();

        Assert.True(uncalled.Count is 0, "agent commands no integration test calls: " + string.Join(", ", uncalled));
    }

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "WpfAgentInspector.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("WpfAgentInspector.slnx not found above the test binaries");
    }
}
