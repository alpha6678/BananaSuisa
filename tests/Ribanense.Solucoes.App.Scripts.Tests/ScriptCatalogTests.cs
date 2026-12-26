using Ribanense.Solucoes.App.Scripts.Scripts.Catalog;
using Xunit;

namespace Ribanense.Solucoes.App.Scripts.Tests;

public class ScriptCatalogTests
{
    [Fact]
    public void Catalog_ids_are_unique_and_grouped_by_problem()
    {
        var ids = ScriptCatalog.All.Select(s => s.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains("com.ribanense.scripts.prepare", ids);
        Assert.Contains("com.ribanense.scripts.repair-system-files", ids);
        Assert.Contains("com.ribanense.scripts.reset-windows-update", ids);
        Assert.Contains("com.ribanense.scripts.network", ids);
        Assert.Contains("com.ribanense.scripts.disk-health", ids);
        Assert.Contains("com.ribanense.scripts.com-ports", ids);
        Assert.Contains("com.ribanense.scripts.start-menu", ids);
        Assert.Contains("com.ribanense.scripts.wmi", ids);
        Assert.Contains("com.ribanense.scripts.energy", ids);
        Assert.Contains("com.ribanense.scripts.rdp-files", ids);
        Assert.Equal(12, ScriptCatalog.All.Count);
        Assert.All(ScriptCatalog.All, script =>
        {
            Assert.Contains("Quando usar:", script.Details);
            Assert.True(script.Actions.Count >= 1);
        });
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
        Assert.Contains("permissions", script.Actions.Select(a => a.Id));
    }

    [Fact]
    public void Network_reset_logs_ipconfig_before_winsock()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.network");
        string text = Decode(script, "reset");

        int backup = text.IndexOf("ipconfig.exe /all", StringComparison.OrdinalIgnoreCase);
        int winsock = text.IndexOf("winsock reset", StringComparison.OrdinalIgnoreCase);
        Assert.True(backup >= 0);
        Assert.True(winsock > backup);
        Assert.True(script.Actions.Single(a => a.Id == "reset").RequiresRestart);
        Assert.Contains("flush", script.Actions.Select(a => a.Id));
        Assert.Contains("renew", script.Actions.Select(a => a.Id));
        Assert.Contains("sync", script.Actions.Select(a => a.Id));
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
        var ids = script.Actions.Select(a => a.Id).ToList();
        Assert.True(ids.IndexOf("scan") < ids.IndexOf("schedule"));
        Assert.Contains("/scan", Decode(script, "scan"));
        Assert.Contains("chkdsk", Decode(script, "schedule"), StringComparison.OrdinalIgnoreCase);
        Assert.True(script.Actions.Single(a => a.Id == "schedule").RequiresConfirmation);
    }

    [Fact]
    public void Component_cleanup_does_not_reset_base()
    {
        string text = Decode(
            ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.disk-health"),
            "winsxs");
        Assert.Contains("StartComponentCleanup", text);
        Assert.DoesNotContain("/ResetBase", text);
    }

    [Fact]
    public void Start_menu_repair_reregisters_host_and_restarts_explorer()
    {
        string text = Decode(
            ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.start-menu"),
            "repair");
        Assert.Contains("StartMenuExperienceHost", text);
        Assert.Contains("Add-AppxPackage", text);
        Assert.Contains("Start-Process explorer.exe", text);
    }

    [Fact]
    public void Rdp_file_transfer_restarts_rdpclip_and_checks_drive_policy()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.rdp-files");
        string diagnose = Decode(script, "diagnose");
        string restart = Decode(script, "restart-clip");
        var allow = script.Actions.Single(a => a.Id == "allow-files");

        Assert.Contains("rdpclip", diagnose, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("fDisableCdm", diagnose);
        Assert.Contains("2 GB", diagnose);
        Assert.Contains("rdpclip.exe", restart);
        Assert.True(allow.RequiresConfirmation);
        Assert.Contains("fDisableCdm", Decode(script, "allow-files"));
    }

    [Fact]
    public void Search_index_details_mention_windows_family()
    {
        var script = ScriptCatalog.All.Single(s => s.Id == "com.ribanense.scripts.start-menu");
        var search = script.Actions.Single(a => a.Id == "search");
        Assert.Contains(WindowsEnvironment.SearchIndexFileName, search.Description);
        Assert.Contains(WindowsEnvironment.DisplayName, search.Description);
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
