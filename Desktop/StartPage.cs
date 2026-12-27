using System.Windows.Controls.Primitives;

namespace UltraFocus;

public partial class Shell
{
    sealed record Preset(string Name, int Minutes, int Rounds, int BreakMinutes);
    static string PresetFile => Path.Combine(Home,"presets.json");
    List<Preset> savedPresets = [];
    string rhythm = "Single round";
    string intention = "";
    bool editingMinutes;
    bool revealRules;
    Action? refreshSetup;

    void LoadPresets()
    {
        if (!File.Exists(PresetFile)) return;
        try { savedPresets = Json.Read<List<Preset>>(File.ReadAllText(PresetFile)); }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or InvalidDataException)
        {
            Notify("Presets unavailable","Could not read your saved presets. Built-in options are still available.");
        }
    }

    void StorePresets(List<Preset> next)
    {
        if (!preview)
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(PresetFile+".tmp",Json.Write(next));
            File.Move(PresetFile+".tmp",PresetFile,true);
        }
        savedPresets = next;
    }

    static string Greeting() => DateTime.Now.Hour switch
    {
        < 12 => "Good morning", < 18 => "Good afternoon", _ => "Good evening"
    };

    static string DurationText(int value) => value < 60 ? $"{value} min" :
        value % 60 == 0 ? $"{value/60}h" : $"{value/60}h {value%60}m";

    FrameworkElement StartPage(Profile profile)
    {
        var task = Input(intention,"What are you working on?");
        task.MaxLength = 120;
        task.FontSize = 16;
        task.TextAlignment = TextAlignment.Center;
        task.Background = B("Soft");
        task.BorderBrush = Brushes.Transparent;
        var placeholder = Center(Label("What are you working on? (optional)",15,"Muted"));
        placeholder.IsHitTestVisible = false;
        var taskBox = new Grid();
        taskBox.Children.Add(task);
        taskBox.Children.Add(placeholder);
        void Capture()
        {
            intention = task.Text;
            placeholder.Visibility = intention.Length==0 ? Visibility.Visible : Visibility.Collapsed;
        }
        task.TextChanged += (_,_)=>Capture();
        Capture();

        var duration = Center(Label("",72,"Ink",true));
        duration.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        var options = Center(Row());
        foreach (int value in new[]{15,25,50})
        {
            var preset = Button(value+" min",()=>
            {
                minutes = value;
                editingMinutes = false;
                if (rounds>1 || savedPresets.Any(p=>p.Name==rhythm)) rhythm="Custom";
                Draw();
            });
            if (!editingMinutes && minutes==value) { preset.Background=B("Tint"); preset.Foreground=B("Accent"); }
            options.Children.Add(Space(preset,right:7));
        }
        if (editingMinutes || (minutes is not (15 or 25 or 50) && (rhythm=="Custom" || rhythm=="Single round")))
        {
            var custom = Input(minutes.ToString(),"Focus minutes per round",65);
            custom.MaxLength=3;
            custom.TextAlignment=TextAlignment.Center;
            custom.TextChanged += (_,_) =>
            {
                int.TryParse(custom.Text,out minutes);
                refreshSetup?.Invoke();
            };
            custom.Loaded += (_,_)=>{if (!preview && editingMinutes) { custom.Focus(); custom.SelectAll(); }};
            options.Children.Add(custom);
            options.Children.Add(Space(Label("min",13,"Muted"),left:5));
        }
        else options.Children.Add(Button("Custom",()=>
        {
            editingMinutes=true;
            if (rhythm!="Single round") rhythm="Custom";
            Draw();
        }));

        var profiles = Combo(data.Profiles,"Name","Session profile",data.Profiles.FindIndex(p=>p.Id==profile.Id));
        profiles.SelectionChanged += (_,_) =>
        {
            if (profiles.SelectedItem is not Profile p || p.Id==selected) return;
            UseProfile(p);
            Draw();
        };
        List<Preset> choices = [new("Single round",profile.Minutes,1,5),new("Pomodoro",25,4,5),
            new("Deep work",50,2,10),..savedPresets,new("Custom",minutes,rounds,breakMinutes)];
        if (profile.Rounds>1)
            choices.Insert(0,new("Profile default",profile.Minutes,profile.Rounds,profile.BreakMinutes));
        var styles = Combo(choices,"Name","Session preset",choices.FindIndex(p=>p.Name==rhythm));
        styles.SelectionChanged += (_,_) =>
        {
            if (styles.SelectedItem is not Preset choice || choice.Name==rhythm) return;
            (rhythm,minutes,rounds,breakMinutes) = choice;
            editingMinutes = rhythm=="Custom";
            Draw();
        };
        var selectors = new UniformGrid {Columns=2};
        selectors.Children.Add(Space(Field("Profile",profiles),right:7));
        selectors.Children.Add(Space(Field("Session preset",styles),left:7));
        var main = Stack(taskBox,Space(duration,6,0,6),options,Space(selectors,top:23));

        var summary = Center(Label("",14,"Ink",true));
        summary.TextAlignment = TextAlignment.Center;
        if (rhythm=="Custom")
        {
            var fields = RoundFields(rounds,breakMinutes,(count,gap)=>
            {
                rounds=count; breakMinutes=gap; refreshSetup?.Invoke();
            });
            var name = Input("","New preset name");
            name.MaxLength=28;
            var save = Button("Save preset",()=>
            {
                var title = name.Text.Trim();
                if (title=="" || title.Equals("Profile default",StringComparison.OrdinalIgnoreCase) ||
                    choices.Any(x=>string.Equals(x.Name,title,StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Choose a unique preset name.");
                new RoundPlan(rounds,rounds==1?0:breakMinutes).TotalMinutes(minutes);
                StorePresets([..savedPresets,new(title,minutes,rounds,rounds==1?5:breakMinutes)]);
                rhythm=title; editingMinutes=false; Draw();
            });
            var hint = Space(Label("Name this preset (optional)",14,"Muted"),left:12);
            hint.IsHitTestVisible=false;
            name.TextChanged += (_,_)=>hint.Visibility=name.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
            var nameField=new Grid();
            nameField.Children.Add(name);
            nameField.Children.Add(hint);
            main.Children.Add(Space(fields,top:12,bottom:12));
            main.Children.Add(Pair(nameField,Space(save,left:8)));
        }
        else if (savedPresets.Any(p=>p.Name==rhythm))
        {
            main.Children.Add(Center(Space(Button("Remove preset",()=>
            {
                if (MessageBox.Show(this,$"Remove the preset “{rhythm}”?","UltraFocus",MessageBoxButton.YesNo,
                    MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                StorePresets(savedPresets.Where(p=>p.Name!=rhythm).ToList());
                rhythm="Custom"; Draw();
            }),bottom:12)));
        }

        var start = Button(data.Mode==Enforcement.Unconfigured?"Set up protection":"Start focus",()=>
        {
            if (data.Mode==Enforcement.Unconfigured) { page="Settings"; Draw(); return; }
            Send(new("start",profile.Id,minutes,Rounds:rounds,BreakMinutes:rounds>1?breakMinutes:0,
                Intention:intention),()=>intention="");
        },true);
        start.Height=51; start.FontSize=16;
        main.Children.Add(Space(summary,top:13));
        main.Children.Add(Space(start,top:16));
        main.Children.Add(Space(RulePreview(profile,null),top:10));
        main.MaxWidth=510;
        var today = Label("",17,"Ink",true);
        var totals = Stack(Row(Space(Icon("\uE916"),right:8),Label("Today",14,"Muted",true)),Space(today,top:8));
        var next = data.Upcoming(DateTimeOffset.UtcNow,TimeZoneInfo.Local).FirstOrDefault();
        var upcoming = next==null ? "Plan a session" :
            data.Profiles.Single(x=>x.Id==next.Rule.ProfileId).Name+" · "+next.Start.ToLocalTime().ToString("ddd, MMM d")+" · "+clockFormat.Local(next.Start);
        var schedule = Button("",()=>
        {
            var today = DateOnly.FromDateTime(DateTime.Today);
            var monday = today.AddDays(-((int)today.DayOfWeek+6)%7);
            week = next==null ? 0 : (DateOnly.FromDateTime(next.Start.LocalDateTime).DayNumber-monday.DayNumber)/7;
            page="Schedule";
            Draw();
        });
        schedule.Content=Pair(Stack(Row(Space(Icon("\uE787"),right:8),Label(next==null?"Schedule":"Up next",14,"Muted",true)),
            Space(Label(upcoming,16,"Ink",true),top:8)),Icon("\uE76C","Muted",14));
        schedule.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        schedule.Background=B("Surface"); schedule.BorderBrush=B("Line"); schedule.Padding=new Thickness(18);
        var footer = new UniformGrid {Columns=2};
        footer.Children.Add(Space(Card(totals,18,"Surface",11),right:7));
        footer.Children.Add(Space(schedule,left:7));
        DateTime lastDay = default;
        refreshSetup = () =>
        {
            var now = DateTimeOffset.Now;
            if (lastDay != now.Date)
            {
                lastDay=now.Date;
                int focused = (int)Math.Round(data.History.Sum(h=>h.FocusBetween(new DateTimeOffset(lastDay),now).TotalMinutes),
                    MidpointRounding.AwayFromZero);
                today.Text = focused==0 ? "0 min focused" : DurationText(focused)+" focused";
            }
            duration.Text=Countdown(TimeSpan.FromMinutes(Math.Clamp(minutes,0,720)));
            try
            {
                int total = new RoundPlan(rounds,rounds>1?breakMinutes:0).TotalMinutes(minutes);
                var finish = now.AddMinutes(total).ToLocalTime();
                string estimated = clockFormat.Local(finish)+(finish.Date>now.Date?" tomorrow":"");
                summary.Text=(rounds==1 ? DurationText(minutes)+" focus" :
                    $"{rounds} × {minutes} min  ·  {breakMinutes} min breaks  ·  {DurationText(total)} total")
                    +"  ·  Ends at "+estimated;
                summary.Foreground=B("Ink");
                start.IsEnabled=true;
            }
            catch (ArgumentException ex)
            {
                start.IsEnabled=false;
                summary.Text=ex.Message;
                summary.Foreground=B("Bad");
            }
            UpdateBrowserNote(profile);
        };
        refreshSetup();
        return Stack(Card(main,24),Space(footer,top:15));
    }
}
