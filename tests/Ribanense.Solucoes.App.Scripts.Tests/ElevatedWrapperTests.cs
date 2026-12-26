using Ribanense.Solucoes.App.Scripts.Scripts.Commands;
using Xunit;

namespace Ribanense.Solucoes.App.Scripts.Tests;

public class ElevatedWrapperTests
{
    [Fact]
    public void BuildElevatedWrapper_escapes_quotes_and_writes_log()
    {
        var step = new ShellCommandStep(
            "Teste",
            "cmd.exe",
            new[] { "/c", "echo ola" },
            RequiresElevation: true);

        string wrapper = CommandSequenceRunner.BuildElevatedWrapper(step, @"C:\Temp\o's.log");

        Assert.Contains("C:\\Temp\\o''s.log", wrapper);
        Assert.Contains("cmd.exe", wrapper);
        Assert.Contains("echo ola", wrapper);
        Assert.Contains("Add-Content", wrapper);
    }
}
