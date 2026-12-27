using System.Diagnostics;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace UltraFocus;

public partial class Shell
{
    Profile? draft;
    FrameworkElement Profiles()
    {
        var p = draft ??= Json.Copy(Current());
        var chooser = Combo(data.Profiles, "Name", "Edit profile",data.Profiles.FindIndex(x=>x.Id==p.Id));
        chooser.SelectionChanged += (_,_) =>
        {
            if (chooser.SelectedItem is Profile next && next.Id != p.Id)
            { draft = Json.Copy(next); selected=next.Id; minutes=next.Minutes; Draw(); }
        };
        var newProfile = Button("+  New profile",()=>{draft=Profile.New();Draw();});
        var name = Input(p.Name,"Profile name");
        var duration = Input(p.Minutes.ToString(),"Default minutes",122);
        var appList = Stack();
        var siteList = Stack();
        var picker = new ComboBox { DisplayMemberPath="Name", IsEditable=true, IsTextSearchEnabled=true, Padding=new Thickness(10) };
        System.Windows.Automation.AutomationProperties.SetName(picker,"Pick an application");
        void ReloadLists()
        {
            appList.Children.Clear(); siteList.Children.Clear();
            foreach (var item in p.Apps)
            {
                var label = Label(item.Name);
                label.ToolTip = item.Identity;
                appList.Children.Add(Space(Pair(label, Button("Remove", ()=>{p.Apps.Remove(item); ReloadLists();})),top:5));
            }
            foreach (var item in p.Sites)
                siteList.Children.Add(Space(Pair(Label(item.Host + (item.Subdomains ? "  + subdomains" : "")),
                    Button("Remove", ()=>{p.Sites.Remove(item);ReloadLists();})),top:5));
        }
        void AddApp(AppRule app)
        {
            if (!p.Apps.Any(a=>string.Equals(a.Identity,app.Identity,StringComparison.OrdinalIgnoreCase))) p.Apps.Add(app);
            ReloadLists();
        }
        ReloadLists();
        var browse = Button("Browse…",()=>
        {
            var dialog = new OpenFileDialog { Filter="Applications|*.exe",Multiselect=true };
            if (dialog.ShowDialog(this)==true)
                foreach (var path in dialog.FileNames) AddApp(new(Path.GetFileNameWithoutExtension(path),path));
        });
        var add = Button("Add",()=>
        {
            if (picker.SelectedItem is AppRule app) AddApp(app);
            else Notice("Pick an application from the list or browse to an executable.");
        });
        if (!preview) _ = Populate(picker);
        var host = Input("","Domain or website address");
        var sub = new CheckBox { Content="Include subdomains" };
        var addSite = Button("Add site",()=>
        {
            var site = new Site(Site.Normalize(host.Text),sub.IsChecked==true);
            p.Sites.RemoveAll(x=>x.Host==site.Host);
            p.Sites.Add(site); host.Clear(); ReloadLists();
        });
        var save = Button("Save profile",()=>
        {
            if (!int.TryParse(duration.Text,out var mins)) throw new ArgumentException("Enter a duration in minutes.");
            Send(new("profile",Profile:p with {Name=name.Text, Minutes=mins}),
                ()=>{draft=null;selected=p.Id;minutes=mins;page="Focus";});
        },true);
        var remove = Button("Delete",()=>
        {
            if (MessageBox.Show(this,"Delete this profile?","UltraFocus",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                Send(new("deleteProfile",p.Id),()=>draft=null);
        });
        remove.IsEnabled=chooser.SelectedIndex>=0 && data.Profiles.Count>1;
        return Stack(Pair(chooser,Space(newProfile,left:12)),
            Space(Card(Stack(Pair(Field("Profile name",name),Space(Field("Default minutes",duration),left:15)),
                Label("Allowed apps",17,"Ink",true,6),
                Label("Choose installed or running apps. Add Chrome or Edge to browse with the extension.",14,"Muted",false,12),
                Pair(picker,Row(Space(add,left:10),Space(browse,left:8))),appList,
                Space(Label("Allowed websites",17,"Ink",true),22,0,8),
                Pair(host,Space(addSite,left:10)),sub,siteList,
                Space(Pair(Row(remove, Space(Button("Cancel",()=>{draft=null; page="Focus"; Draw();}),left:10)),save),top:20))),top:16));
    }

    static async Task Populate(ComboBox picker)
    {
        var list = await Task.Run(() =>
        {
            List<AppRule> apps = [];
            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    try { if (process.MainWindowHandle != 0 && Guard.Identify(process.Id) is { } app) apps.Add(app); }
                    catch (InvalidOperationException) { }
                }
            }
            foreach (var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms})
            {
                try
                {
                    var options = new EnumerationOptions { RecurseSubdirectories=true, IgnoreInaccessible=true, AttributesToSkip=FileAttributes.ReparsePoint };
                    var type = Type.GetTypeFromProgID("WScript.Shell");
                    if (type==null) continue;
                    dynamic shell = Activator.CreateInstance(type)!;
                    foreach (var file in Directory.EnumerateFiles(Environment.GetFolderPath(folder),"*.lnk",options))
                    {
                        string path = shell.CreateShortcut(file).TargetPath;
                        if (path.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                            apps.Add(new(Path.GetFileNameWithoutExtension(file),path));
                    }
                }
                catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or IOException or UnauthorizedAccessException) { }
            }
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\ActivatableClasses\Package");
                foreach (var full in key?.GetSubKeyNames() ?? [])
                {
                    string[] parts = full.Split('_');
                    if (parts.Length==5 && !parts[0].Contains("Framework"))
                        apps.Add(new(parts[0],parts[0]+"_"+parts[^1],true));
                }
            }
            catch (UnauthorizedAccessException) { }
            return apps.DistinctBy(x=>x.Identity,StringComparer.OrdinalIgnoreCase).OrderBy(x=>x.Name).ToList();
        });
        picker.ItemsSource=list;
    }

    int week;
    static string TimeRange(Schedule entry) =>
        $"{entry.Time:HH:mm} – {entry.EndTime:HH:mm}" + (entry.EndTime < entry.Time ? " (+1 day)" : "");

    static TimeOnly ParseTime(string value)
    {
        if (TimeOnly.TryParseExact(value.Trim(), "H:mm", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var time)) return time;
        throw new ArgumentException("Use 24-hour times, for example 09:00 and 10:30.");
    }

    FrameworkElement SchedulePage()
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var monday = today.AddDays(week*7-((int)today.DayOfWeek+6)%7);
        var calendar = new UniformGrid { Columns=7 };
        for (int i=0;i<7;i++)
        {
            var date = monday.AddDays(i);
            var column = Stack(Center(Label(date.ToString("ddd"),13,"Muted",true)),Center(Label(date.Day.ToString(),21,date==today?"Accent":"Ink",true,7)));
            column.MinHeight=78;
            foreach (var entry in data.Schedules.Where(x=>x.On(date)).OrderBy(x=>x.Time))
            {
                var text = Label($"{entry.Time:HH:mm}\n{entry.EndTime:HH:mm}",13,"Accent",true);
                text.ToolTip=data.Profiles.Single(x=>x.Id==entry.ProfileId).Name+" · "+TimeRange(entry);
                column.Children.Add(Center(text));
            }
            calendar.Children.Add(Space(Card(column,9,date==today?"Tint":"Soft",11),right:4));
        }
        var title = Pair(Label($"{monday:MMM d} – {monday.AddDays(6):MMM d, yyyy}",18,"Ink",true),
            Row(Button("‹",()=>{week--;Draw();}),Space(Button("Today",()=>{week=0; Draw();}),left:5),
                Space(Button("›",()=>{week++;Draw();}),left:5)));
        var items = Stack();
        foreach (var s in data.Schedules.OrderBy(x=>x.Time))
        {
            string days = s.Days==0 ? s.Date.ToString("MMM d, yyyy") :
                string.Join(", ",Enumerable.Range(0,7).Where(i=>(s.Days & 1<<i)!=0).Select(i=>((DayOfWeek)i).ToString()[..3]));
            string profile = data.Profiles.Single(x=>x.Id==s.ProfileId).Name;
            var details = s.Rounds == 1 ? days : days + "   ·   " + Breakdown(new(s.Rounds,s.BreakMinutes),s.Minutes);
            items.Children.Add(Space(Pair(Stack(Label($"{profile}  ·  {TimeRange(s)}",15,"Ink",true),
                Label(details,13,"Muted")),Button("Remove",()=>Send(new("deleteSchedule",s.Id)))),top:15));
        }
        var profileBox = Combo(data.Profiles,"Name","Scheduled profile");
        var now = DateTime.Now;
        var start = now.Date.AddMinutes(15 * (1 + (int)now.TimeOfDay.TotalMinutes / 15));
        var dateBox = new DatePicker {SelectedDate=start.Date, MinWidth=140, VerticalContentAlignment=VerticalAlignment.Center,
            Foreground=Brushes.Black,Background=Brushes.White};
        var time = Input(start.ToString("HH':'mm"),"Start time",94);
        var end = Input(start.AddMinutes(data.Profiles[0].Minutes).ToString("HH':'mm"),"End time",94);
        var summary = Label("",14,"Accent",true);
        var plan = new RoundPlan(1,0);
        var fields = RoundFields(1,5,(count,gap)=>
        {
            plan = new(count,count>1 ? gap : 0);
            PreviewSchedule();
        });
        void PreviewSchedule()
        {
            try
            {
                var from = ParseTime(time.Text);
                var to = ParseTime(end.Text);
                int span = Schedule.SpanMinutes(from,to);
                summary.Text = Breakdown(plan,span) + (to < from ? " · Ends the following day" : "");
                summary.Foreground = B("Accent");
            }
            catch (ArgumentException ex) { summary.Text=ex.Message; summary.Foreground=B("Bad"); }
        }
        time.TextChanged += (_,_)=>PreviewSchedule();
        end.TextChanged += (_,_)=>PreviewSchedule();
        PreviewSchedule();
        var weekDays = new WrapPanel();
        int mask=0;
        foreach (int day in new[]{1,2,3,4,5,6,0})
        {
            var box = new CheckBox {Content=((DayOfWeek)day).ToString()[..3]};
            box.Click += (_,_)=>{mask ^= 1<<day;dateBox.IsEnabled=mask==0;};
            weekDays.Children.Add(box);
        }
        var create = Button("Add schedule",()=>
        {
            var local = ParseTime(time.Text);
            int mins = Schedule.SpanMinutes(local, ParseTime(end.Text));
            if (mask == 0 && dateBox.SelectedDate == null) throw new ArgumentException("Choose a date.");
            Send(new("schedule",Schedule:new(Guid.NewGuid(),((Profile)profileBox.SelectedItem).Id,
                DateOnly.FromDateTime(dateBox.SelectedDate ?? now),local,mask,mins,plan.Rounds,plan.BreakMinutes)));
        },true);
        return Stack(Card(Stack(title,Space(calendar,top:15),items)),
            Space(Card(Stack(Label("Schedule a session",18,"Ink",true,15),
                Pair(Field("Profile",profileBox),Row(Space(Field("Date",dateBox),left:12),
                    Space(Field("Start · 24h",time),left:12),Space(Field("End · 24h",end),left:12))),
                Space(fields,bottom:16),
                Label("Repeat weekly  ·  Leave unchecked for a one-time session",13,"Muted",true),
                weekDays,Space(Pair(summary,create),top:14))),top:16));
    }

    FrameworkElement Settings()
    {
        var darkBox = new CheckBox { Content="Dark appearance",IsChecked=dark };
        darkBox.Click += (_,_)=>Safe(()=>
        {
            Directory.CreateDirectory(Home);
            var file=Path.Combine(Home,"dark");
            if (darkBox.IsChecked==true) File.WriteAllText(file,"1"); else if(File.Exists(file)) File.Delete(file);
            Theme(darkBox.IsChecked==true); Draw();
        });
        var startup = new CheckBox {Content="Open in the tray when I sign in",IsChecked=!preview && StartupEnabled()};
        startup.Click += (_,_)=>Safe(()=>Startup(startup.IsChecked==true));
        var policy = Button("Use launch prevention",()=> Send(new("configure",Mode:Enforcement.WindowsPolicy),()=>page="Focus"),available);
        policy.IsEnabled=available;
        var fallback = Button("Use window blocking",()=>Send(new("configure",Mode:Enforcement.WindowGuard),()=>page="Focus"),!available);
        var details = available ? "Windows will block new launches. Already open apps will be minimized." :
            "Launch prevention needs a compatible AppLocker setup and the installed service. It is unavailable here.";
        var instructions = Label("Load the Extension folder in Chrome or Edge through Manage extensions → Developer mode → Load unpacked. Enable private browsing access separately. Only connected profiles are filtered.",14,"Muted");
        var open = Button("Open extension folder",()=>
        {
            var packaged=Path.Combine(AppContext.BaseDirectory,"Extension");
            var path=Directory.Exists(packaged)?packaged:Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,@"..\..\..\..\Extension"));
            System.Diagnostics.Process.Start(new ProcessStartInfo(path) {UseShellExecute=true});
        });
        return Stack(Card(TimerPreferences()),Space(Card(Stack(Pair(Label("App protection",18,"Ink",true),Pill(ModeName())),
            Space(Label(details,14,"Muted"),12,0,10),policy,
            Space(Label("Window blocking lets apps launch, then minimizes their windows. Unsaved work stays open. An app may appear briefly.",14,"Muted"),17,0,10),
            fallback)),top:15),Space(Card(Stack(Label("Browser connections",18,"Ink",true,10),
                Row(Pill(connected.Contains("chrome")?"Chrome connected":"Chrome offline"),
                    Space(Pill(connected.Contains("edge")?"Edge connected":"Edge offline"),left:10)),
                Space(instructions,12,0,14),open)),top:15),
            Space(Card(Stack(Label("Preferences",18,"Ink",true,8),darkBox,startup)),top:15));
    }
}
