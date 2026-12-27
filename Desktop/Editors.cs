using System.Diagnostics;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace UltraFocus;

public partial class Shell
{
    Profile? draft;
    FrameworkElement Profiles()
    {
        if (draft==null) return ProfileGallery();
        var p=draft;
        bool existing=data.Profiles.Any(x=>x.Id==p.Id);
        var name=Input(p.Name,"Profile name");
        var duration=Input(p.Minutes.ToString(),"Minutes per round",138);
        var appearance=StylePicker(p,(color,symbol)=>p=p with {Accent=color,Symbol=symbol});
        var timing=RoundFields(p.Rounds,p.Rounds==1?5:p.BreakMinutes,(count,gap)=>
            p=p with {Rounds=count,BreakMinutes=count==1?0:gap});
        var apps=Stack();
        var sites=Stack();
        var results=Stack();
        var search=Input("","Search installed or running apps");
        var catalog=new List<AppRule>();
        bool loading=!preview;
        void ShowResults()
        {
            results.Children.Clear();
            var query=search.Text.Trim();
            if(query=="") return;
            var matches=catalog.Where(x=>x.Name.Contains(query,StringComparison.OrdinalIgnoreCase)
                && !p.Apps.Any(a=>a.Identity.Equals(x.Identity,StringComparison.OrdinalIgnoreCase))).Take(10);
            foreach(var app in matches)
            {
                var add=Button("Add "+app.Name,()=>{AddApp(app);search.Clear();});
                add.Content=Pair(Row(Space(AppImage(app,20),right:10),Label(app.Name)),Label("+  Add",13,"Accent",true));
                add.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                add.ToolTip=app.Identity;
                results.Children.Add(Space(add,top:4));
            }
            if (results.Children.Count==0)
                results.Children.Add(Space(Label(loading?"Looking for apps…":"No other matches. Try Browse to select an executable.",13,"Muted"),top:6));
        }
        void ReloadLists()
        {
            apps.Children.Clear();sites.Children.Clear();
            foreach(var app in p.Apps)
            {
                var label=Row(Space(AppImage(app,22),right:11),Label(app.Name));
                label.ToolTip=app.Identity;
                apps.Children.Add(Space(Pair(label,Button("Remove",()=>{p.Apps.Remove(app);ReloadLists();})),top:6));
            }
            foreach(var site in p.Sites)
            {
                var label=Row(Space(SiteImage(site),right:11),Label(site.Host+(site.Subdomains?"  + subdomains":"")));
                var actions=Row();
                if(!localIcons.ContainsKey(site.Host))
                    actions.Children.Add(Space(Button("Load icon",()=>_ = FetchSiteIcon(site,ReloadLists)),right:6));
                actions.Children.Add(Button("Remove",()=>{p.Sites.Remove(site);ReloadLists();}));
                sites.Children.Add(Space(Pair(label,actions),top:6));
            }
            ShowResults();
        }
        void AddApp(AppRule app)
        {
            if(!p.Apps.Any(x=>x.Identity.Equals(app.Identity,StringComparison.OrdinalIgnoreCase))) p.Apps.Add(app);
            ReloadLists();
        }
        search.TextChanged+=(_,_)=>ShowResults();
        async Task LoadCatalog()
        {
            try { catalog=await Populate(); }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException
                or System.ComponentModel.Win32Exception or InvalidOperationException) { /* Browse remains available. */ }
            loading=false;
            if(draft!=null && draft.Id==p.Id) ShowResults();
        }
        if(!preview) _=LoadCatalog();
        ReloadLists();
        var browse=Button("Browse…",()=>
        {
            var dialog=new OpenFileDialog {Filter="Applications|*.exe",Multiselect=true};
            if(dialog.ShowDialog(this)==true)
                foreach(var path in dialog.FileNames) AddApp(new(Path.GetFileNameWithoutExtension(path),path));
        });
        var host=Input("","Website domains or URLs");
        host.AcceptsReturn=true;
        host.TextWrapping=TextWrapping.Wrap;
        host.MaxHeight=92;
        host.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        var sub=new CheckBox {Content="Include subdomains"};
        var addSite=Button("Add sites",()=>
        {
            foreach(var site in Site.ParseList(host.Text,sub.IsChecked==true))
            {
                p.Sites.RemoveAll(x=>x.Host==site.Host);
                p.Sites.Add(site);
            }
            host.Clear();ReloadLists();Notice("");
        });
        var save=Button("Save profile",()=>
        {
            if(!int.TryParse(duration.Text,out int mins)) throw new ArgumentException("Enter minutes per round.");
            if (!string.IsNullOrWhiteSpace(host.Text)) throw new ArgumentException("Click Add sites or clear the website field before saving.");
            var updated=p with {Name=name.Text,Minutes=mins};
            Send(new("profile",Profile:updated),()=>{draft=null;UseProfile(updated);});
        },true);
        var remove=Button("Delete",()=>
        {
            if(MessageBox.Show(this,"Delete this profile?","UltraFocus",MessageBoxButton.YesNo,
                MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                Send(new("deleteProfile",p.Id),()=>draft=null);
        });
        remove.Visibility=existing?Visibility.Visible:Visibility.Collapsed;
        remove.IsEnabled=data.Profiles.Count>1;
        var actions=Pair(remove,Row(Space(Button("Cancel",()=>EditProfile(null)),right:8),save));
        return Stack(Card(Stack(Label(existing?"Edit profile":"New profile",19,"Ink",true,15),
            Pair(Field("Name",name),Space(Field("Minutes per round",duration),left:14)),
            appearance,timing)),
            Space(Card(Stack(Label("Allowed apps",17,"Ink",true,5),
                Label("Search installed or running apps. Include Chrome or Edge to browse with the extension.",13,"Muted",false,10),
                Pair(search,Space(browse,left:8)),results,apps)),top:13),
            Space(Card(Stack(Label("Allowed websites",17,"Ink",true,5),
                Label("Paste domains or URLs separated by commas, spaces or new lines.",13,"Muted",false,10),
                Pair(host,Space(addSite,left:8)),sub,sites)),top:13),
            Space(actions,top:15));
    }

    static async Task<List<AppRule>> Populate()
    {
        var list = await Task.Run(() =>
        {
            List<AppRule> apps = [];
            try
            {
                var type=Type.GetTypeFromProgID("Shell.Application");
                if (type!=null)
                {
                    dynamic shell=Activator.CreateInstance(type)!;
                    foreach(dynamic entry in shell.NameSpace("shell:AppsFolder").Items())
                    {
                        string path=entry.Path;
                        if(string.IsNullOrEmpty(path) || !path.Contains('!') || path.Contains('\\')) continue;
                        string family=path.Split('!')[0];
                        if (System.Text.RegularExpressions.Regex.IsMatch(family,@"^[a-zA-Z0-9.-]+_[a-zA-Z0-9]+$"))
                            apps.Add(new((string)entry.Name,family,true,path));
                    }
                }
            }
            catch(Exception ex) when (ex is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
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
        return list;
    }

    int week;
    Schedule? editingSchedule;
    void EditSchedule(Schedule? entry)
    {
        editingSchedule = entry;
        Draw();
    }
    static string AmPmPreference => Path.Combine(Home, "clock-am-pm");
    ClockFormat clockFormat;
    string TimeRange(Schedule entry) =>
        clockFormat.Range(entry) + (entry.EndTime < entry.Time ? " (+1 day)" : "");

    ComboBox ClockChoice(Action<ClockFormat>? refresh = null)
    {
        var choose = Combo(new[] {new {Name="24-hour"},new {Name="AM/PM"}},
            "Name","Time format",clockFormat.UseAmPm ? 1 : 0);
        choose.SelectionChanged += (_,_) => Safe(()=>
        {
            var previous = clockFormat;
            var next = new ClockFormat(choose.SelectedIndex == 1);
            if (next == previous) return;
            try
            {
                if (!preview)
                {
                    Directory.CreateDirectory(Home);
                    if (next.UseAmPm) File.WriteAllText(AmPmPreference,"1");
                    else File.Delete(AmPmPreference);
                }
            }
            catch
            {
                choose.SelectedIndex = previous.UseAmPm ? 1 : 0;
                throw;
            }
            clockFormat = next;
            refresh?.Invoke(previous);
        });
        return choose;
    }

    FrameworkElement WeekOverview(DateOnly monday)
    {
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        var calendar = new UniformGrid { Columns = clockFormat.UseAmPm ? 4 : 7 };
        // Wrap the week on narrow screens instead of breaking a single time range.
        calendar.SizeChanged += (_,e) =>
            calendar.Columns = e.NewSize.Width >= 7 * (clockFormat.UseAmPm ? 158 : 104) ? 7 : 4;
        for (int i=0;i<7;i++)
        {
            var date = monday.AddDays(i);
            var column = Stack(Center(Space(Label(date.ToString("ddd"),13,"Muted",true),top:5)),
                Center(Label(date.Day.ToString(),21,date==today?"Accent":"Ink",true,3)));
            column.MinHeight=78;
            foreach (var entry in data.Schedules.Where(x=>x.On(date)).OrderBy(x=>x.Time))
            {
                var text = Label(clockFormat.Range(entry),13,"Accent",true);
                text.TextWrapping = TextWrapping.NoWrap;
                var line = Stack(Center(text));
                if (entry.EndTime < entry.Time) line.Children.Add(Center(Label("+1 day",11,"Muted")));
                var eventCard = Button("Edit",()=>EditSchedule(entry));
                eventCard.Content = line;
                eventCard.Background = B("Surface");
                eventCard.BorderBrush = B("Line");
                eventCard.Padding = new Thickness(0,5,0,5);
                eventCard.ToolTip = "Edit " + data.Profiles.Single(x=>x.Id==entry.ProfileId).Name+" · "+TimeRange(entry);
                System.Windows.Automation.AutomationProperties.SetName(eventCard, (string)eventCard.ToolTip);
                column.Children.Add(Space(eventCard,top:4));
            }
            calendar.Children.Add(Space(Card(column,4,date==today?"Tint":"Soft",11),right:4,bottom:4));
        }
        var items = Stack();
        foreach (var s in data.Schedules.OrderBy(x=>x.Time))
        {
            string days = s.Days==0 ? s.Date.ToString("MMM d, yyyy") :
                string.Join(", ",Enumerable.Range(0,7).Where(i=>(s.Days & 1<<i)!=0).Select(i=>((DayOfWeek)i).ToString()[..3]));
            string profile = data.Profiles.Single(x=>x.Id==s.ProfileId).Name;
            var details = s.Rounds == 1 ? days : days + "   ·   " + Breakdown(new(s.Rounds,s.BreakMinutes),s.Minutes);
            items.Children.Add(Space(Pair(Stack(Label($"{profile}  ·  {TimeRange(s)}",15,"Ink",true),
                Label(details,13,"Muted")),Row(Button("Edit",()=>EditSchedule(s)),
                Space(Button("Remove",()=>
                {
                    if (MessageBox.Show(this,$"Remove {profile} · {TimeRange(s)} for {days}?", "Remove schedule",
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
                        Send(new("deleteSchedule",s.Id));
                }),left:8))),top:15));
        }
        return Stack(Space(calendar,top:15),items);
    }

    FrameworkElement SchedulePage()
    {
        var edit = editingSchedule;
        var profileBox = Combo(data.Profiles,"Name","Scheduled profile",
            edit==null ? 0 : data.Profiles.FindIndex(p=>p.Id==edit.ProfileId));
        var now = DateTime.Now;
        var start = now.Date.AddMinutes(15 * (1 + (int)now.TimeOfDay.TotalMinutes / 15));
        var dateBox = new DatePicker {SelectedDate=edit?.Date.ToDateTime(TimeOnly.MinValue) ?? start.Date, MinWidth=140, VerticalContentAlignment=VerticalAlignment.Center,
            Foreground=Brushes.Black,Background=Brushes.White};
        var time = Input(clockFormat.Format(edit?.Time ?? TimeOnly.FromDateTime(start)),"Start time",110);
        var end = Input(clockFormat.Format(edit?.EndTime ?? TimeOnly.FromDateTime(start.AddMinutes(data.Profiles[0].Minutes))),"End time",110);
        var intention = Input(edit?.Intention ?? "","Scheduled intention");
        intention.MaxLength = 120;
        var overview = new Border();
        var dates = Label("",18,"Ink",true);
        var summary = Label("",14,"Accent",true);
        var plan = new RoundPlan(edit?.Rounds ?? 1, edit?.BreakMinutes ?? 0);
        void ShowWeek(int offset)
        {
            week = offset;
            var today = DateOnly.FromDateTime(DateTime.Today);
            var monday = today.AddDays(week*7-((int)today.DayOfWeek+6)%7);
            dates.Text = $"{monday:MMM d} – {monday.AddDays(6):MMM d, yyyy}";
            overview.Child = WeekOverview(monday);
        }
        if (edit == null) ShowWeek(week);
        var format = ClockChoice(previous =>
        {
            foreach (var box in new[]{time,end})
            {
                if (previous.TryParse(box.Text, out var parsed)) box.Text = clockFormat.Format(parsed);
            }
            if (edit == null) ShowWeek(week);
            PreviewSchedule();
        });
        var fields = RoundFields(plan.Rounds,plan.Rounds==1 ? 5 : plan.BreakMinutes,(count,gap)=>
        {
            plan = new(count,count>1 ? gap : 0);
            PreviewSchedule();
        });
        void PreviewSchedule()
        {
            try
            {
                var from = clockFormat.Parse(time.Text);
                var to = clockFormat.Parse(end.Text);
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
        int mask=edit?.Days ?? 0;
        dateBox.IsEnabled=mask==0;
        foreach (int day in new[]{1,2,3,4,5,6,0})
        {
            var box = new CheckBox {Content=((DayOfWeek)day).ToString()[..3],IsChecked=(mask & 1<<day)!=0};
            box.Click += (_,_)=>{mask ^= 1<<day;dateBox.IsEnabled=mask==0;};
            weekDays.Children.Add(box);
        }
        var create = Button(edit==null ? "Add schedule" : "Save changes",()=>
        {
            var local = clockFormat.Parse(time.Text);
            int mins = Schedule.SpanMinutes(local, clockFormat.Parse(end.Text));
            if (mask == 0 && dateBox.SelectedDate == null) throw new ArgumentException("Choose a date.");
            Send(new("schedule",Schedule:new(edit?.Id ?? Guid.NewGuid(),((Profile)profileBox.SelectedItem).Id,
                DateOnly.FromDateTime(dateBox.SelectedDate ?? now),local,mask,mins,plan.Rounds,plan.BreakMinutes,intention.Text)),
                ()=>editingSchedule=null);
        },true);
        var buttons = Row();
        if (edit != null) buttons.Children.Add(Space(Button("Cancel",()=>EditSchedule(null)),right:8));
        buttons.Children.Add(create);
        var heading = Label(edit==null ? "Schedule a session" : edit.Days==0 ? "Edit session" : "Edit weekly schedule",18,"Ink",true);
        var form = Card(Stack(Space(edit==null ? (FrameworkElement)heading : Pair(heading,format),bottom:15),
                Pair(Field("Profile",profileBox),Row(Space(Field("Date",dateBox),left:12),
                    Space(Field("Start",time),left:12),Space(Field("End",end),left:12))),
                Field("What are you working on? (optional)",intention),
                Space(fields,bottom:16),
                Label("Repeat weekly  ·  Leave unchecked for a one-time session",13,"Muted",true),
                weekDays,Space(Pair(summary,buttons),top:14)));
        if (edit != null) return form;
        var title = Pair(dates, Row(Space(format,right:14), Button("‹",()=>ShowWeek(week-1)),
            Space(Button("Today",()=>ShowWeek(0)),left:5), Space(Button("›",()=>ShowWeek(week+1)),left:5)));
        return Stack(Card(Stack(title,overview)),Space(form,top:16));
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
            Space(Card(Stack(Label("Preferences",18,"Ink",true,8),Field("Time format",ClockChoice()),darkBox,startup)),top:15));
    }
}
