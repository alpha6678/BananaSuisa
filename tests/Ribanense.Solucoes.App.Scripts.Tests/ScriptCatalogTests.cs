using Ribanense.Solucoes.App.Scripts.Scripts.Catalog;
using Xunit;

namespace Ribanense.Solucoes.App.Scripts.Tests;

public class ScriptCatalogTests
{
    [Fact]
    public void Catalog_ids_are_unique_and_cover_both_waves()
    {
        var ids = ScriptCatalog.All.Select(s => s.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("com.ribanense.scripts.restore-point", ids);
        Assert.Contains("com.ribanense.scripts.repair-system-files", ids);
        Assert.Contains("com.ribanense.scripts.reset-windows-update", ids);
        Assert.Contains("com.ribanense.scripts.reset-network", ids);
        Assert.Contains("com.ribanense.scripts.com-ports", ids);
        Assert.Contains("com.ribanense.scripts.icon-cache", ids);
        Assert.Contains("com.ribanense.scripts.search-index", ids);
        Assert.Contains("com.ribanense.scripts.wmi", ids);
        Assert.Contains("com.ribanense.scripts.sleep-study", ids);
        Assert.True(ScriptCatalog.All.Count >= 29);
    }

    [Fact]
    public void Repair_system_files_runs_dism_before_sfc()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.repair-system-files");
        string text = Decode(script, "repair");

        int dism = text.IndexOf("RestoreHealth", StringComparison.OrdinalIgnoreCase);
        int sfc = text.IndexOf("sfc.exe /scannow", StringComparison.OrdinalIgnoreCase);
        Assert.True(dism >= 0);
        Assert.True(sfc > dism);
        Assert.DoesNotContain("/ResetBase", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Windows_update_reset_uses_timestamp_suffix_and_keeps_policies()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.reset-windows-update");
        string text = Decode(script, "reset");

        Assert.Contains("SoftwareDistribution.old_", text);
        Assert.Contains("catroot2.old_", text);
        Assert.DoesNotContain("Remove-ItemProperty", text);
        Assert.DoesNotContain(@"HKLM:\SOFTWARE\Policies", text);
    }

    [Fact]
    public void Network_reset_logs_ipconfig_before_winsock()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.reset-network");
        string text = Decode(script, "reset");

        int backup = text.IndexOf("ipconfig.exe /all", StringComparison.OrdinalIgnoreCase);
        int winsock = text.IndexOf("winsock reset", StringComparison.OrdinalIgnoreCase);
        Assert.True(backup >= 0);
        Assert.True(winsock > backup);
        Assert.True(script.RequiresRestart);
    }

    [Fact]
    public void Com_reset_is_opt_in_and_destructive()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.com-ports");
        var list = script.Actions.Single(a => a.Id == "list");
        var reset = script.Actions.Single(a => a.Id == "reset-comdb");

        Assert.False(list.RequiresConfirmation);
        Assert.True(reset.RequiresConfirmation);
        Assert.True(reset.IsDestructive);
        Assert.True(reset.RequiresRestart);
        Assert.Contains("ComDB", Decode(script, "reset-comdb"));
    }

    [Fact]
    public void Disk_scan_comes_before_scheduled_repair()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.disk-health");
        Assert.Equal("scan", script.Actions[0].Id);
        Assert.Contains("/scan", Decode(script, "scan"));
        Assert.Contains("chkdsk", Decode(script, "schedule"), StringComparison.OrdinalIgnoreCase);
        Assert.True(script.Actions.Single(a => a.Id == "schedule").RequiresConfirmation);
    }

    [Fact]
    public void Component_cleanup_does_not_reset_base()
    {
        string text = Decode(
            ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.winsxs"),
            "cleanup");
        Assert.Contains("StartComponentCleanup", text);
        Assert.DoesNotContain("/ResetBase", text);
    }

    [Fact]
    public void Search_index_details_mention_windows_family()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.search-index");
        Assert.Contains(WindowsEnvironment.SearchIndexFileName, script.Details);
        Assert.Contains(WindowsEnvironment.DisplayName, script.Details);
    }

    private static string Decode(CatalogScript script, string actionId)
    {
        var action = script.Actions.Single(a => a.Id == actionId);
        var steps = action.BuildSteps();
        return string.Join(Environment.NewLine, steps.Select(step =>
            step.Executable.Equals("powershell.exe", StringComparison.OrdinalIgnoreCase)
            && step.Arguments.Contains("-EncodedCommand")
                ? PowerShellCommand.Decode(step)
                : step.ToCommandText()));
    }
}
