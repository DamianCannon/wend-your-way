using System.Diagnostics;
using System.IO.Pipes;
using WendYourWay.Web.Planning;

namespace WendYourWay.Web.Specs;

/// <summary>
/// A job started from the app (T214, #218): a map update held the app's output open, so the launcher, closing the app,
/// waited on the update. A job takes none of the app's handles: here a pipe, held as the launcher's pipe to the app was.
/// </summary>
[Platform("Win")]
public class StartingAJobOnItsOwn
{
    private AnonymousPipeServerStream _output = null!;
    private Process? _job;

    [SetUp]
    public void StartAJobWithAPipeOpen()
    {
        _output = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        _job = WendLauncher.StartOnItsOwn("ping", ["-n", "6", "127.0.0.1"], Path.GetTempPath());
        // The app's own end let go: if the job took a copy, the pipe stays open while it runs.
        _output.DisposeLocalCopyOfClientHandle();
    }

    [TearDown]
    public void Dispose()
    {
        _output.Dispose();
        if (_job is { HasExited: false }) _job.Kill();
        _job?.Dispose();
    }

    [Test]
    public void It_starts() => Assert.That(_job, Is.Not.Null);

    [Test]
    public async Task It_holds_none_of_the_apps_handles()
    {
        // Ended at once, read to its end, unless the job holds it.
        var read = _output.ReadAsync(new byte[1]).AsTask();
        Assert.That(await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(3))), Is.SameAs(read));
    }

    //  Its arguments arrive whole, as the connection string must, with its spaces and semicolons.
    [Test]
    public void Its_arguments_arrive_whole()
    {
        var folder = Directory.CreateTempSubdirectory("cutthrough-job-").FullName;
        try
        {
            var made = Path.Combine(folder, "Host=localhost; Database=a b.txt");
            using var job = WendLauncher.StartOnItsOwn("cmd.exe", ["/c", "copy", "nul", made], folder)!;
            job.WaitForExit(TimeSpan.FromSeconds(10));
            Assert.That((job.ExitCode, File.Exists(made)), Is.EqualTo((0, true)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    //  One that stops at once is known to have, as a bad option or an unreachable database is said.
    [Test]
    public void One_that_fails_says_so()
    {
        using var job = WendLauncher.StartOnItsOwn("cmd.exe", ["/c", "exit", "3"], Path.GetTempPath())!;
        job.WaitForExit(TimeSpan.FromSeconds(10));
        Assert.That(job.ExitCode, Is.EqualTo(3));
    }
}
