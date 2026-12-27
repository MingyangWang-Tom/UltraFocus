using System.Windows.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace UltraFocus;

public partial class Shell : Window
{
    public static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "UltraFocus");
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(750) };
    readonly EventWaitHandle show = new(false, EventResetMode.AutoReset, @"Local\UltraFocus.Show");
    readonly Forms.NotifyIcon? tray;
    static readonly Uri AppIconUri=new("pack://application:,,,/UltraFocus.ico");
    static System.Drawing.Icon TrayIcon()
    {
        using var stream=Application.GetResourceStream(AppIconUri).Stream;
        return new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize);
    }
    readonly Guard? guard;
    readonly bool preview;
    State data = new();
    string page = "Focus";
    string[] connected = [];
    bool available, busy, quitting, polling;
    Guid selected;
    TextBlock banner = null!;
    TextBlock? digits, clockNote, browserNote;
    System.Windows.Shapes.Ellipse? ring;
    string? reminded;
    bool ready;
    public Shell(bool preview = false)
    {
        this.preview = preview;
        Width = 1120; Height = 760; MinWidth = 970; MinHeight = 655;
        Title = "UltraFocus"; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        // The first ICO frame is for the tray. Use the largest for in-app artwork.
        base.Icon=new IconBitmapDecoder(AppIconUri,BitmapCreateOptions.None,BitmapCacheOption.OnLoad)
            .Frames.MaxBy(f=>f.PixelWidth);
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;
        UseLayoutRounding = true;
        Theme(!preview && File.Exists(Path.Combine(Home,"dark")));
        if (preview) return;
        compact = File.Exists(TimerPreference);
        clockFormat = new(File.Exists(AmPmPreference));
        StateChanged += (_,_) => SyncTimerWindow();
        var trayIcon=TrayIcon();
        tray = new Forms.NotifyIcon { Text = "UltraFocus", Icon = trayIcon, Visible = true };
        tray.DoubleClick += (_, _) => Reveal();
        tray.BalloonTipClicked += (_, _) =>
        {
            if (data.Active!=null) return;
            if (page=="Complete") Reveal();
            else if (update!=null && !Snoozed) { page="Settings"; Draw(); Reveal(); }
        };
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open UltraFocus", null, (_, _) => Reveal());
        menu.Items.Add("Quit", null, (_, _) =>
        {
            if (data.Active != null || !ready) { Reveal(); return; }
            quitting = true;
            Close();
        });
        tray.ContextMenuStrip = menu;
        LoadTimings();
        InitializeUpdates();
        LoadTimerOptions();
        guard = new(Dispatcher);
        Closing += (_, e) => { if (!quitting) { e.Cancel = true; Hide(); } };
        Closed += (_, _) => { timer.Stop(); updatesLifetime.Cancel(); mini?.Close(); guard.Dispose(); tray.Dispose(); trayIcon.Dispose(); show.Dispose(); };
        Content = Center(Label("Connecting to UltraFocus…",18));
    }

    void Reveal() { Show(); WindowState = WindowState.Normal; Activate(); }
    void Notify(string title, string message) => tray?.ShowBalloonTip(5000,title,message,Forms.ToolTipIcon.Info);

    public void Connect()
    {
        timer.Tick += async (_, _) =>
        {
            if (show.WaitOne(0)) Reveal();
            UpdateClock();
            await Poll();
            TickUpdates();
        };
        timer.Start();
        _ = Poll();
    }
    async Task Poll()
    {
        if (busy || polling) return;
        polling = true;
        try
        {
            var result = await Pipe.Send(new("status"), 2500);
            if (!busy) Accept(result, !ready);
        }
        catch
        {
            if (busy) return;
            ready = false;
            connected = [];
            guard?.Update(data.Protection, []);
            if (Content is not DockPanel)
                Content = Center(Label("Waiting for the UltraFocus service. Check the installation or restart the service.",16));
            else Notice("Reconnecting to UltraFocus…");
        }
        finally { polling = false; }
    }

    async void Send(Request command, Action? after = null)
    {
        if (busy || preview) return;
        busy = true;
        try
        {
            var result = await Pipe.Send(command, 90000);
            if (result.Error != null) { Notice(result.Error); return; }
            after?.Invoke();
            Accept(result, true);
        }
        catch (Exception ex) { Notice("Could not save changes. " + ex.Message); }
        finally { busy = false; }
    }

    void Accept(Reply result, bool redraw)
    {
        var previous = data.Active;
        if (result.Data?.Warning != data.Warning || result.Data?.Mode != data.Mode ||
            result.PolicyAvailable != available && page == "Settings") redraw = true;
        var changed = !connected.SequenceEqual(result.Connected ?? []);
        data = result.Data ?? throw new InvalidOperationException(result.Error);
        SeedTimings();
        available = result.PolicyAvailable;
        connected = result.Connected ?? [];
        ready = true;
        guard?.Update(data.Protection, connected);
        if (previous?.Id != data.Active?.Id)
        {
            revealRules=false;
            page = "Focus";
            completed = null;
            redraw = true;
            if (data.Active != null) Notify(PhaseName(data.Active), data.Active.Profile.Name + " until " + clockFormat.Local(data.Active.Phase.End));
            else
            {
                if (previous != null && ShowCompletion && data.History.LastOrDefault() is { Outcome:"Completed" } last &&
                    last.Start==previous.Start && last.End==previous.End)
                {
                    completed = new(last,previous.Profile.Id,previous.Intention);
                    page = "Complete";
                }
                Notify("Session finished", data.Warning ?? "Your apps and sites are available again.");
            }
        }
        else if (data.Active is { } current && previous?.PhaseIndex != current.PhaseIndex)
        {
            redraw = true;
            Notify(PhaseName(current), (current.Phase.IsBreak ? "Focus resumes at " : "Focus until ") +
                clockFormat.Local(current.Phase.End));
        }
        else if (redraw && data.Warning != null) Notify("Protection needs attention", data.Warning);
        if (previous?.Passes.Count != data.Active?.Passes.Count || (changed && page == "Settings")) redraw = true;
        var next = data.Upcoming(DateTimeOffset.UtcNow, TimeZoneInfo.Local).FirstOrDefault();
        if (next != null && next.Key != reminded && next.Start <= DateTimeOffset.UtcNow.AddMinutes(1))
        {
            reminded = next.Key;
            Notify("Focus starts in a minute", "Save your work and open the apps you need.");
        }
        if (redraw && !(page == "End early" && data.Active != null)) Draw();
        if (previous?.Id != data.Active?.Id) PresentSession();
        UpdateClock();
    }

    static bool StartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        return key?.GetValue("UltraFocus") != null;
    }
    static void Startup(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enable) key.SetValue("UltraFocus", $"\"{Environment.ProcessPath}\" --tray");
        else key.DeleteValue("UltraFocus", false);
    }

    public static void RenderChecks()
    {
        Directory.CreateDirectory("artifacts");
        var shell = new Shell(true);
        if (TestBuild && Task.Run(()=>TrustedUpdate(Environment.ProcessPath!,Environment.ProcessPath!,CancellationToken.None))
            .GetAwaiter().GetResult())
            throw new InvalidOperationException("An untrusted test signature was accepted for in-app installation.");
        using var trayIcon=TrayIcon();
        if (trayIcon.Handle==IntPtr.Zero || !new IconBitmapDecoder(AppIconUri,BitmapCreateOptions.None,
                BitmapCacheOption.OnLoad).Frames.Select(f=>f.PixelWidth).Order().SequenceEqual([16,20,24,28,32,40,48,64,96,128,256]))
            throw new InvalidOperationException("The Windows icon is missing required resolutions.");
        shell.data.Mode = Enforcement.WindowGuard;
        shell.data.Profiles[0].Sites.Add(new("learn.microsoft.com"));
        shell.data.Profiles[0].Apps.Add(new("Notepad",Path.Combine(Environment.SystemDirectory,"notepad.exe")));
        shell.data.Profiles[1].Apps.Add(new("Terminal",Path.Combine(Environment.SystemDirectory,"cmd.exe")));
        shell.data.Profiles[1]=shell.data.Profiles[1] with {Minutes=50,Rounds=2,BreakMinutes=10};
        foreach (bool dark in new[]{false,true})
        {
            shell.Theme(dark);
            shell.timings=new([],[]);
            shell.SeedTimings();
            foreach (var name in new[] {"Focus","Profiles","Schedule","Settings","Active","Break","End early","Complete"})
            {
                void Click(string action)
                {
                    var button=Descendants((DockPanel)shell.Content).OfType<Button>().Single(x=>
                        System.Windows.Automation.AutomationProperties.GetName(x)==action || Equals(x.Content,action));
                    button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                }
                DockPanel Screen(string label)
                {
                    var setup=(DockPanel)shell.Content;
                    setup.Background=shell.Background;
                    Render(setup,label,1100,710);
                    return setup;
                }
                if (name=="Schedule")
                {
                    Schedule Example(int days,int hour,int minutes) => new(Guid.NewGuid(),shell.data.Profiles[0].Id,
                        DateOnly.FromDateTime(DateTime.Today),new(hour,0),days,minutes);
                    shell.data.Schedules = [Example(42,8,240) with {Intention="Research"},
                        Example(10,13,90) with {ProfileId=shell.data.Profiles[1].Id},
                        Example(16,23,120),Example(20,10,120) with {ProfileId=shell.data.Profiles[2].Id}];
                }
                if (name == "Active")
                {
                    new Focus(shell.data, TimeProvider.System).Start(shell.data.Profiles[0].Id,25,4,5,"Finish my research paper");
                    var session = shell.data.Active!;
                    shell.data.Active=session with { Start=session.Start.AddSeconds(-378), End=session.End.AddSeconds(-378) };
                }
                if (name == "Break" && shell.data.Active is { } first)
                    shell.data.Active = first with { Start=first.Start.AddMinutes(-20), End=first.End.AddMinutes(-20), PhaseIndex=1 };
                if (name=="Complete")
                {
                    var now=DateTimeOffset.UtcNow;
                    var active=shell.data.Active! with { Start=now.AddMinutes(-115), Joined=now.AddMinutes(-115), End=now };
                    void Finish(string outcome)
                    {
                        shell.data.Active=active;
                        var finished=Json.Copy(shell.data);
                        new Focus(finished,TimeProvider.System).Finish(outcome);
                        shell.Accept(new(finished),false);
                    }
                    Finish("Ended early");
                    if(shell.completed!=null || shell.page!="Focus")
                        throw new InvalidOperationException("Early exit must not display a completion summary.");
                    Finish("Completed");
                    if (shell.page!="Complete" || shell.completed?.Stats.CompletedRounds!=4)
                        throw new InvalidOperationException("Missed natural session completion.");
                }
                else
                {
                    shell.page = name is "Active" or "Break" ? "Focus" : name;
                    shell.Draw();
                }
                var panel = (DockPanel)shell.Content;
                panel.Background = shell.Background;
                Render(panel, name, 1100, 710);
                if (name=="Settings")
                {
                    void CheckProtection(string label,bool installed,bool verified,Enforcement mode,params string[] expected)
                    {
                        shell.data.Mode=mode;
                        shell.available=verified;
                        var card=shell.AppProtection(installed);
                        card.Measure(new Size(760,double.PositiveInfinity));
                        Render(card,label,760,(int)Math.Ceiling(card.DesiredSize.Height));
                        var actions=Descendants(card).OfType<Button>().Select(b=>b.Content as string);
                        if(!actions.SequenceEqual(expected))
                            throw new InvalidOperationException("Unexpected protection actions for "+label);
                    }
                    CheckProtection("FirstSetup",false,false,Enforcement.Unconfigured,"Use window blocking");
                    CheckProtection("ServiceSetup",true,false,Enforcement.Unconfigured,"Use window blocking");
                    CheckProtection("VerifiedSetup",true,true,Enforcement.WindowGuard,"Use launch prevention");
                    CheckProtection("LaunchProtection",true,true,Enforcement.WindowsPolicy,"Use window blocking");
                    shell.available=false;
                    shell.data.Mode=Enforcement.WindowGuard;
                    shell.canUpdate=true;
                    shell.automatic=true;
                    shell.update=new(new Version(1,1,0),new Uri(Release.Latest),512,"",TestBuild);
                    shell.updateStatus=TestBuild?"Testing release v1.1.0-test is available.":"Stable release v1.1.0 is available.";
                    shell.Draw();
                    var offer=Screen(TestBuild?"TestingUpdates":"Updates");
                    if(!Descendants(offer).OfType<Button>().Any(b=>Equals(b.Content,"View release")) ||
                        Descendants(offer).OfType<Button>().Any(b=>Equals(b.Content,"Install update") && b.Visibility==Visibility.Visible)==TestBuild)
                        throw new InvalidOperationException("Release actions do not match the signing channel.");
                    Click("Remind me later");
                    var savedReminder=Json.Write(shell.reminder!);
                    shell.reminder=Json.Read<Reminder>(savedReminder);
                    if(!shell.Snoozed || shell.updateBadge?.Visibility!=Visibility.Collapsed)
                        throw new InvalidOperationException("Saved update reminder failed to hide the badge.");
                    shell.update=shell.update with {Version=new Version(1,2,0)};
                    if(shell.Snoozed) throw new InvalidOperationException("Reminder hid a newer version.");
                    shell.reminder=null;
                    shell.canUpdate=false;
                    shell.update=null;
                    shell.updateStatus="";
                }
                if (name=="Complete")
                {
                    if (!Descendants(panel).OfType<TextBlock>().Any(x=>x.Text=="1h 40m") ||
                        !Descendants(panel).OfType<Button>().Any(x=>Equals(x.Content,"Start another session")))
                        throw new InvalidOperationException("Completion should exclude breaks and offer another session.");
                    Descendants(panel).OfType<Button>().Single(x=>Equals(x.Content,"Done"))
                        .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    shell.Accept(new(shell.data),false);
                    if(shell.page!="Focus" || shell.completed!=null)
                        throw new InvalidOperationException("Dismissed completion reappeared.");
                    shell.data.History.Clear();
                }
                if (name=="Profiles")
                {
                    var duplicate=Descendants(panel).OfType<Button>().Where(x=>Equals(x.Content,"Duplicate")).ElementAt(1);
                    duplicate.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    var form=(DockPanel)shell.Content;
                    form.Background=shell.Background;
                    Render(form,"ProfileEditor",1100,820);
                    if(shell.draft is not {Accent:1,Symbol:1,Rounds:1} || shell.data.Profiles.Any(p=>p.Id==shell.draft.Id) ||
                        shell.draft.Apps.Count!=1 || Descendants(form).OfType<TextBlock>().Any(x=>x.Text=="Minutes per round"))
                        throw new InvalidOperationException("Profile duplication did not create an independent draft.");
                    shell.draft=null;
                }
                if (name=="Focus")
                {
                    var study=shell.data.Profiles[0];
                    if (shell.timings.For(study.Id)!=Timings.Standard)
                        throw new InvalidOperationException("Initial timing not applied.");
                    Click("Timing Standard focus");
                    Screen("Timings");
                    Click("Select timing Pomodoro");
                    panel=Screen("Focus");
                    if(shell.timings.For(study.Id) is not {Rounds:4,BreakMinutes:5} ||
                        !Descendants(panel).OfType<TextBlock>().Any(x=>x.Text=="25:00"))
                        throw new InvalidOperationException("Pomodoro duration mismatch.");
                    Click("Profile Study");
                    Screen("ProfileChoice");
                    Click("Select profile Coding");
                    Screen("DeepWork");
                    if(shell.timings.For(shell.selected) is not { Minutes:50,Rounds:2,BreakMinutes:10 })
                        throw new InvalidOperationException("Coding timing not migrated.");
                    Click("Timing Deep work × 2");
                    Screen("CodingTimings");
                    Click("Edit Custom");
                    var setup=Screen("Custom");
                    TextBox InputNamed(string title) => Descendants(setup).OfType<TextBox>().Single(x=>
                        System.Windows.Automation.AutomationProperties.GetName(x)==title);
                    var minutes=InputNamed("Focus minutes per round");
                    minutes.Text="720";
                    if(Descendants(setup).OfType<Button>().Single(x=>Equals(x.Content,"Use timing")).IsEnabled)
                        throw new InvalidOperationException("Invalid timing allowed.");
                    minutes.Text="37";
                    InputNamed("New timing name").Text="Writing";
                    Click("Save and use timing");
                    Screen("SavedTiming");
                    if(shell.timings.Saved.Single()!=new Timing("Writing",37,2,10))
                        throw new InvalidOperationException("Custom timing not saved.");
                    Click("Profile Coding");
                    Screen("CodingProfiles");
                    Click("Select profile Study");
                    Screen("RestoredTiming");
                    if(shell.timings.For(shell.selected).Name!="Pomodoro")
                        throw new InvalidOperationException("Profile switch lost timing.");
                    Click("Timing Pomodoro");
                    Screen("SavedTimings");
                    Click("Edit Custom");
                    setup=Screen("EditPomodoro");
                    InputNamed("Focus minutes per round").Text="17";
                    Click("Back");
                    Screen("TimingBack");
                    Click("Cancel");
                    Screen("TimingCancel");
                    if(shell.picker!=Picker.None || shell.timings.For(study.Id).Name!="Pomodoro")
                        throw new InvalidOperationException("Cancelled edit changed selected timing.");
                    Click("Timing Pomodoro");
                    Screen("TimingReuse");
                    Click("Select timing Writing");
                    if(shell.timings.For(study.Id)!=shell.timings.Saved.Single())
                        throw new InvalidOperationException("Named timing unavailable across profiles.");
                    shell.page="Schedule";
                    shell.NewSlot(DateTime.Today.AddDays(1).AddHours(11));
                    if(shell.editingSchedule is not { Minutes:25,Rounds:1,BreakMinutes:0 })
                        throw new InvalidOperationException("Manual timing leaked into schedule.");
                    shell.editingSchedule=null;
                }
                if (name=="Schedule")
                {
                    var overnight=Descendants(panel).OfType<Button>().First(x=>x.ToolTip is string tip && tip.Contains("+1 day"));
                    overnight.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    var editor=(DockPanel)shell.Content;
                    editor.Background=shell.Background;
                    Render(editor,"EditSchedule",1100,790);
                    if(shell.editingSchedule!=shell.data.Schedules[2] with {Date=Monday(DateOnly.FromDateTime(DateTime.Today)).AddDays(3)} ||
                        !Descendants(editor).OfType<TextBox>().Any(x=>x.Text=="1:00"))
                        throw new InvalidOperationException("Overnight schedule did not open for editing.");
                    var format=Descendants(editor).OfType<ComboBox>().Single(x=>x.IsEnabled &&
                        System.Windows.Automation.AutomationProperties.GetName(x)=="Time format");
                    var from=Descendants(editor).OfType<TextBox>().Single(x=>
                        System.Windows.Automation.AutomationProperties.GetName(x)=="Start time");
                    var to=Descendants(editor).OfType<TextBox>().Single(x=>
                        System.Windows.Automation.AutomationProperties.GetName(x)=="End time");
                    from.Text="11:45";
                    to.Text="13:15";
                    format.SelectedIndex=1;
                    if(from.Text!="11:45 AM" || to.Text!="1:15 PM")
                        throw new InvalidOperationException("Clock format changed the draft schedule.");
                    Descendants(editor).OfType<Button>().Single(x=>Equals(x.Content,"Cancel"))
                        .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    if (shell.editingSchedule!=null || shell.data.Schedules.Count!=4)
                        throw new InvalidOperationException("Cancel modified the schedule.");
                    var calendar=(DockPanel)shell.Content;
                    calendar.Background=shell.Background;
                    Render(calendar,"Schedule-AMPM",1260,760);
                    if(!Descendants(calendar).OfType<TextBlock>().Any(t=>t.Text=="8:00 AM – 12:00 PM"))
                        throw new InvalidOperationException("AM/PM schedule did not update.");
                    Descendants(calendar).OfType<Button>().Single(x=>Equals(x.Content,"Agenda"))
                        .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    var list=(DockPanel)shell.Content;
                    list.Background=shell.Background;
                    Render(list,"Agenda",1100,770);
                    if(!shell.agenda) throw new InvalidOperationException("Agenda switch failed.");
                    Descendants(list).OfType<Button>().First(x=>Equals(x.Content,"+  Plan a session"))
                        .RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    if(shell.editingSchedule is not {Days:0,Time.Hour:9} slot || shell.data.Schedules.Any(s=>s.Id==slot.Id))
                        throw new InvalidOperationException("Agenda did not open a new one-time session.");
                    shell.editingSchedule=null;
                    shell.agenda=false;
                    shell.clockFormat=new(false);
                    shell.data.Schedules.Clear();
                }
                if (name is "Active" or "Break")
                {
                    // Exercise both buttons without writing preferences or touching other windows.
                    var session = shell.data.Active;
                    var actions = shell.TimerActions();
                    var buttons = actions.Children.OfType<Button>().ToArray();
                    if (buttons.Length != 2) throw new InvalidOperationException("Missing timer controls.");
                    foreach (var (button, small) in buttons.Zip(new[]{true,false}))
                    {
                        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                        if (shell.compact != small || shell.data.Active != session)
                            throw new InvalidOperationException("Switching timer views must preserve the active session.");
                    }
                    foreach (var size in Enum.GetValues<TimerSize>())
                    {
                        shell.ChangeTimer(new(Size:size));
                        var face = shell.TimerFace();
                        shell.UpdateMini();
                        face.Measure(new Size(TimerWidth(size),double.PositiveInfinity));
                        var label = name=="Active" ? "Timer" : "BreakTimer";
                        Render(face, size==TimerSize.Compact ? label : label+size, TimerWidth(size), (int)Math.Ceiling(face.DesiredSize.Height));
                    }
                    shell.ChangeTimer(new());
                    var options = new TimerOptions(TimerSize.Detailed,75,false,"Example",0.2,0.7);
                    if (Json.Copy(options)!=options) throw new InvalidOperationException("Timer settings did not round-trip.");
                    if (TimerOffset(15,500,20)!=0 || TimerOffset(488,500,20)!=500 || TimerOffset(160,500,20)!=160)
                        throw new InvalidOperationException("Timer snap boundary failed.");
                }
            }
            shell.data.Active = null;
            static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
            {
                for (int i=0; i<VisualTreeHelper.GetChildrenCount(parent); i++)
                {
                    var child = VisualTreeHelper.GetChild(parent,i);
                    yield return child;
                    foreach (var item in Descendants(child)) yield return item;
                }
            }
            void Render(FrameworkElement panel, string name, int width, int height)
            {
                panel.Measure(new Size(width,height));
                panel.Arrange(new Rect(0,0,width,height));
                panel.UpdateLayout();
                var image = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                image.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var file = File.Create($"artifacts/{name}-{dark}.png");
                encoder.Save(file);
            }
        }
    }
}
