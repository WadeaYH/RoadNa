using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace RoadNa.Tests.Scripts;

/// <summary>Runs map-groups.test.mjs with Node, so `dotnet test` also checks the rule that groups the reports on the maps. Skipped where Node is not installed.</summary>
public class MapGroupsTests
{
    [NodeFact]
    public async Task The_grouping_rule_of_the_maps_holds()
    {
        using var node = Process.Start(NodeFactAttribute.Node("--test", Path.Combine(Folder(), "map-groups.test.mjs")))!;
        var output = node.StandardOutput.ReadToEndAsync();
        var errors = node.StandardError.ReadToEndAsync();
        await node.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromMinutes(1)).Token);
        Assert.True(node.ExitCode == 0, await output + await errors);
    }

    private static string Folder([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;
}

public sealed class NodeFactAttribute : FactAttribute
{
    public NodeFactAttribute()
    {
        try
        {
            using var node = Process.Start(Node("--version"))!;
            node.WaitForExit(10_000);
        }
        catch (Win32Exception) { Skip = "Node is not installed, so the script tests did not run."; }
    }

    public static ProcessStartInfo Node(params string[] arguments) =>
        new("node", arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
}
