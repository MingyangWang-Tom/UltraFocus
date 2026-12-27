using System.Diagnostics;
using UltraFocus.Core;

sealed class Policy(string directory) : IPolicy
{
    readonly string script = Path.Combine(AppContext.BaseDirectory, "Policy.ps1");
    readonly string marker = Path.Combine(directory, "verified.sid");
    readonly string lease = Path.Combine(directory, "lease.json");
    Guid? installed;
    DateTime last;
    public bool Available => File.Exists(marker) && File.Exists(script) &&
        File.ReadAllText(marker).Trim() == File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"owner.sid")).Trim();

    public void Reconcile(Protection? active)
    {
        if (active == null)
        {
            if (installed != null || File.Exists(lease)) Run("Restore");
            installed = null;
            return;
        }
        if (!Available) throw new InvalidOperationException("Run the administrator diagnostic first.");
        if (installed == active.Id && File.Exists(lease))
        {
            if (DateTime.UtcNow - last > TimeSpan.FromSeconds(15))
            {
                File.SetLastWriteTimeUtc(lease, DateTime.UtcNow);
                last = DateTime.UtcNow;
            }
            return;
        }
        var file = Path.Combine(directory, "requested.json");
        File.WriteAllText(file, Json.Write(new { active.End, active.Profile.Apps }));
        try
        {
            Run("Apply");
            installed = active.Id;
            last = DateTime.UtcNow;
        }
        catch
        {
            Run("Restore");
            throw;
        }
        finally { File.Delete(file); }
    }

    void Run(string action)
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        };
        foreach (var arg in new[]{"-NoProfile","-NonInteractive","-ExecutionPolicy","Bypass","-File",script,"-Action",action})
            info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new InvalidOperationException("Policy helper could not start.");
        var error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(45000))
        {
            process.Kill(true);
            throw new TimeoutException("Policy helper timed out.");
        }
        if (process.ExitCode != 0)
            throw new InvalidOperationException(error.Result.Split('\n')[0]);
    }
}
