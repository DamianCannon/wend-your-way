using System.Diagnostics;

namespace WendYourWay.Launching;

/// <summary>How the launcher knows the app has stopped (T214).</summary>
public static class Stopping
{
    /// <summary>
    /// Whether the process exits within the time given: the process itself, not its output as well, as
    /// <see cref="Process.WaitForExitAsync"/> waits for, which a job it started may hold open long after.
    /// </summary>
    public static async Task<bool> ExitedWithinAsync(Process process, TimeSpan within)
    {
        ArgumentNullException.ThrowIfNull(process);
        var until = Stopwatch.StartNew();
        while (!process.HasExited)
        {
            if (until.Elapsed >= within) return false;
            await Task.Delay(100);
        }
        return true;
    }
}
