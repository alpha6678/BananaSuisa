using Ribanense.Solucoes.App.Scripts.Scripts.Catalog;
using Xunit;

namespace Ribanense.Solucoes.App.Scripts.Tests;

public class PowerShellCommandTests
{
    [Fact]
    public void Create_encodes_script_and_roundtrips()
    {
        var step = PowerShellCommand.Create("Teste", "Write-Output 'ola'", requiresElevation: true);

        Assert.Equal("powershell.exe", step.Executable);
        Assert.True(step.RequiresElevation);
        Assert.Contains("-EncodedCommand", step.Arguments);
        Assert.Equal("Write-Output 'ola'", PowerShellCommand.Decode(step));
    }

    [Fact]
    public void Create_throws_when_script_is_empty()
    {
        Assert.Throws<ArgumentException>(() => PowerShellCommand.Create("x", "  ", false));
    }
}
