using System.Diagnostics;
using WendYourWay.Launching;

namespace WendYourWay.Core.Specs.Launching;

/// <summary>
/// Closed while a map update runs (T214, #218; user: "now there's a dialog saying 'Stopping Wend Your Way' ... the dialog is
/// just sitting there"): the app stopped at once, but the update it had started held the app's output open, and the
/// launcher waited on that, its full 3½ minutes. Stopped is the app's process exited, whatever else holds its output.
/// </summary>
[Platform("Win")]
public class ClosingWhileAJobRuns
{
    private Process _app = null!;

    [SetUp]
    public void StartAnAppThatLeavesAJobRunning()
    {
        // Exits at once, leaving a ping of some 5 s holding its output, as the update held the app's.
        var start = new ProcessStartInfo("cmd.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in new[] { "/c", "start", "", "/b", "ping", "-n", "6", "127.0.0.1" }) start.ArgumentList.Add(argument);
        _app = Process.Start(start)!;
        _app.OutputDataReceived += (_, _) => { };
        _app.ErrorDataReceived += (_, _) => { };
        _app.BeginOutputReadLine();
        _app.BeginErrorReadLine();
    }

    [TearDown]
    public void Dispose() => _app.Dispose();

    [Test]
    public async Task It_has_stopped_once_its_process_has_exited() =>
        Assert.That(await Stopping.ExitedWithinAsync(_app, TimeSpan.FromSeconds(3)), Is.True);

    //  One that hasn't exited is still waited for, up to the time given.
    [Test]
    public async Task One_still_running_hasnt()
    {
        using var running = Process.Start(new ProcessStartInfo("ping") { ArgumentList = { "-n", "3", "127.0.0.1" }, UseShellExecute = false, CreateNoWindow = true })!;
        Assert.That(await Stopping.ExitedWithinAsync(running, TimeSpan.FromMilliseconds(300)), Is.False);
    }
}
