using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;

namespace UltraFocus;

public partial class Shell
{
    static readonly Version AppVersion=new(typeof(Shell).Assembly.GetName().Version!.ToString(3));
    static readonly bool TestBuild=typeof(Shell).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion.Contains("-localtest",StringComparison.Ordinal)==true;
    static readonly HttpClient releaseClient=new(new HttpClientHandler {UseCookies=false,UseDefaultCredentials=false})
    {
        Timeout=TimeSpan.FromSeconds(20), MaxResponseContentBufferSize=2*1024*1024,
        DefaultRequestHeaders={UserAgent={new System.Net.Http.Headers.ProductInfoHeaderValue("UltraFocus",AppVersion.ToString())}}
    };
    static string SkipChecks => Path.Combine(Home,"no-update-checks");
    static string UpdateFolder => Path.Combine(Home,"Updates");
    static string LastCheck => Path.Combine(Home,TestBuild?"last-test-update-check":"last-update-check");
    static string ReminderFile => Path.Combine(Home,"update-reminder.json");
    sealed record Reminder(string Tag,DateTimeOffset Until);
    Reminder? reminder;
    bool Snoozed => reminder!=null && update?.Tag==reminder.Tag && reminder.Until>DateTimeOffset.UtcNow;
    readonly CancellationTokenSource updatesLifetime=new();
    DateTime nextCheck;
    bool canUpdate,automatic,checking,downloading,announced;
    Release? update;
    string updateStatus="";
    Action? refreshUpdates;
    Button? updateBadge;

    void InitializeUpdates()
    {
        canUpdate=File.Exists(Path.Combine(AppContext.BaseDirectory,"unins000.exe")) &&
            !File.Exists(Path.Combine(AppContext.BaseDirectory,"owner.sid"));
        if(!canUpdate) return;
        automatic=!File.Exists(SkipChecks);
        try
        {
            if(File.Exists(LastCheck)) nextCheck=File.GetLastWriteTimeUtc(LastCheck).AddDays(1);
            if(nextCheck>DateTime.UtcNow.AddDays(1)) nextCheck=default;
            if (File.Exists(ReminderFile)) reminder=Json.Read<Reminder>(File.ReadAllText(ReminderFile));
            if (reminder!=null && nextCheck>reminder.Until) nextCheck=reminder.Until.UtcDateTime;
            var previousInstaller=Path.Combine(UpdateFolder,"UltraFocus-Setup.exe");
            if(File.Exists(previousInstaller)) File.Delete(previousInstaller);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException) { }
    }

    void RemindLater()
    {
        if(update==null) return;
        var next=new Reminder(update.Tag,DateTimeOffset.UtcNow.AddDays(1));
        if(!preview) File.WriteAllText(ReminderFile,Json.Write(next));
        reminder=next;
        announced=false;
        RefreshUpdates();
    }

    void TickUpdates()
    {
        if(preview || !canUpdate || !ready || busy || data.Active!=null || downloading || checking) return;
        if(automatic && DateTime.UtcNow>=nextCheck) { _=CheckUpdates(); return; }
        if(update!=null && !announced && !Snoozed)
        {
            announced=true;
            RefreshUpdates();
            Notify($"UltraFocus {update.Tag} available",TestBuild?"Open Settings to review the release on GitHub. Installation is manual.":
                "Open Settings to review the update.");
        }
    }

    void RefreshUpdates()
    {
        if(updateBadge!=null)
        {
            updateBadge.Content=downloading?"Downloading…":$"Update {update?.Tag}";
            updateBadge.Visibility=update==null || Snoozed?Visibility.Collapsed:Visibility.Visible;
        }
        refreshUpdates?.Invoke();
    }

    async Task CheckUpdates()
    {
        if(preview || checking || downloading || !canUpdate) return;
        checking=true;
        updateStatus="Checking GitHub Releases…";
        nextCheck=DateTime.UtcNow.AddDays(1);
        RefreshUpdates();
        try
        {
            var latest=await Release.Check(releaseClient,AppVersion,updatesLifetime.Token,TestBuild);
            if(latest?.Tag!=update?.Tag) announced=false;
            update=latest;
            updateStatus=update==null?"You’re up to date.":$"{(update.IsTest?"Testing":"Stable")} release {update.Tag} is available.";
            try { File.WriteAllText(LastCheck,""); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
        }
        catch(Exception ex) when(ex is HttpRequestException or IOException or OperationCanceledException or
            InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            nextCheck=DateTime.UtcNow.AddHours(1);
            updateStatus="Couldn’t check GitHub Releases. Try again later.";
        }
        finally { checking=false; RefreshUpdates(); }
    }

    FrameworkElement UpdateSettings()
    {
        var title=Pair(Label("Updates",18,"Ink",true),Pill("v"+AppVersion+(TestBuild?" · Testing":" · Stable")));
        if(!canUpdate) return Card(Stack(title,Space(Label("Automatic updates require the standard Windows installer. Service and ZIP installations are updated manually.",14,"Muted"),top:10)));
        var auto=new CheckBox {Content="Check GitHub Releases daily",IsChecked=automatic};
        auto.Click+=(_,_)=>Safe(()=>
        {
            try
            {
                if(auto.IsChecked==true) File.Delete(SkipChecks); else File.WriteAllText(SkipChecks,"1");
                automatic=auto.IsChecked==true;
            }
            finally { auto.IsChecked=automatic; }
        });
        var status=Label("",14,"Muted");
        var check=Button("Check for updates",()=>_=CheckUpdates());
        var install=Button("Install update",()=>_=InstallUpdate(),true);
        var later=Button("Remind me later",RemindLater);
        later.ToolTip="Hide the badge and pause reminders for this release for 24 hours.";
        var view=Button("View release",()=>
        {
            if(update!=null) Process.Start(new ProcessStartInfo(update.Page) {UseShellExecute=true});
        });
        refreshUpdates=()=>
        {
            status.Text=updateStatus+(Snoozed?"  ·  Reminder set for "+reminder!.Until.ToLocalTime().ToString("g"):"");
            status.Visibility=updateStatus.Length==0?Visibility.Collapsed:Visibility.Visible;
            check.IsEnabled=!checking && !downloading;
            view.Visibility=update==null?Visibility.Collapsed:Visibility.Visible;
            later.Visibility=update==null || Snoozed?Visibility.Collapsed:Visibility.Visible;
            later.IsEnabled=check.IsEnabled;
            install.Visibility=update?.AllowsInstall(TestBuild)==true?Visibility.Visible:Visibility.Collapsed;
            install.IsEnabled=check.IsEnabled;
        };
        refreshUpdates();
        var detail=TestBuild?"Get notices for test and stable releases. Download and install manually from GitHub. Windows can’t verify the publisher of test builds.":
            "You choose when to install. Updates wait until you’re between sessions.";
        return Card(Stack(title,auto,Label(detail,13,"Muted"),Space(status,top:10),
            Space(new WrapPanel { Children={check,Space(view,left:8),Space(install,left:8),Space(later,left:8)} },top:12)));
    }

    // Both files must be trusted by Windows and signed by the same certificate.
    // A publisher key change requires an explicit manual upgrade.
    internal static async Task<bool> TrustedUpdate(string current,string installer,CancellationToken token)
    {
        var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"))
            {UseShellExecute=false,CreateNoWindow=true};
        info.Environment["UF_CURRENT"]=current;
        info.Environment["UF_NEXT"]=installer;
        foreach(var arg in new[]{"-NoLogo","-NoProfile","-NonInteractive","-Command",
            """
            $ErrorActionPreference='Stop'
            $a=Get-AuthenticodeSignature -LiteralPath $env:UF_CURRENT
            $b=Get-AuthenticodeSignature -LiteralPath $env:UF_NEXT
            if ($a.Status -eq 'Valid' -and $b.Status -eq 'Valid' -and $b.TimeStamperCertificate -and
                $a.SignerCertificate.Thumbprint -eq $b.SignerCertificate.Thumbprint) { exit 0 }
            exit 1
            """}) info.ArgumentList.Add(arg);
        using var process=Process.Start(info) ?? throw new IOException("Signature verification unavailable.");
        await process.WaitForExitAsync(token);
        return process.ExitCode==0;
    }

    async Task InstallUpdate()
    {
        if(preview || update is not { } release || !release.AllowsInstall(TestBuild) || !canUpdate || downloading || checking) return;
        if(!ready || busy || !Release.CanInstall(data,DateTimeOffset.UtcNow,TimeZoneInfo.Local))
        {
            updateStatus="Wait until you’re connected and have five minutes free between sessions.";
            RefreshUpdates();
            return;
        }
        if(MessageBox.Show(this,$"Download version {release.Version}, close UltraFocus and open Setup? Save any edits first.",
            "Update UltraFocus",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        downloading=true;
        updateStatus="Downloading and verifying the installer…";
        RefreshUpdates();
        string path=Path.Combine(UpdateFolder,"UltraFocus-Setup.exe");
        bool created=false,started=false;
        try
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(updatesLifetime.Token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var token=timeout.Token;
            Directory.CreateDirectory(UpdateFolder);
            using(var response=await releaseClient.GetAsync(release.Download,HttpCompletionOption.ResponseHeadersRead,token))
            {
                response.EnsureSuccessStatusCode();
                await using var source=await response.Content.ReadAsStreamAsync(token);
                await using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
                created=true;
                await release.CopyVerified(source,file,token);
            }
            using var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            var digest=Convert.ToHexString(await SHA256.HashDataAsync(locked,token));
            var version=FileVersionInfo.GetVersionInfo(path);
            if(!digest.Equals(release.Digest,StringComparison.OrdinalIgnoreCase) ||
                new Version(version.FileMajorPart,version.FileMinorPart,version.FileBuildPart)!=release.Version ||
                !await TrustedUpdate(Environment.ProcessPath!,path,token))
                throw new InvalidDataException("The installer didn’t pass publisher or version checks. Review the release manually.");
            // The user can start another session, or a schedule can begin during download.
            var status=await Pipe.Send(new("status"));
            token.ThrowIfCancellationRequested();
            if(!ready || busy || data.Active!=null || status.Data==null ||
                !Release.CanInstall(status.Data,DateTimeOffset.UtcNow,TimeZoneInfo.Local))
            {
                updateStatus="Update postponed. Try again between sessions.";
                return;
            }
            using var setup=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,WorkingDirectory=UpdateFolder})
                ?? throw new IOException("Could not open Setup.");
            started=true;
            quitting=true;
            Close();
        }
        catch(InvalidDataException ex) { updateStatus=ex.Message; }
        catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException or TimeoutException or
            System.ComponentModel.Win32Exception or UnauthorizedAccessException or InvalidOperationException or System.Text.Json.JsonException)
        { updateStatus="Couldn’t install the update. UltraFocus hasn’t changed. Try again or view the release."; }
        finally
        {
            if(created && !started)
                try { File.Delete(path); } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) { }
            downloading=false;
            RefreshUpdates();
        }
    }
}
