using System.Windows.Controls.Primitives;

namespace UltraFocus;

public partial class Shell
{
    string intention = "";
    bool revealRules;
    Action? refreshSetup;
    readonly TimingStore timingStore=new(Home);
    Timings timings=new([],[]);
    bool timingReadFailed;

    void LoadTimings()
    {
        try { timings=timingStore.Load(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException
            or InvalidDataException or ArgumentException)
        {
            timingReadFailed=true;
            Notify("Timings unavailable","Your saved timings could not be read. Changes will last until you quit.");
        }
    }

    void ApplyTimings(Timings next)
    {
        if (!preview && !timingReadFailed) timingStore.Write(next);
        timings=next;
    }

    void SeedTimings()
    {
        if (data.Profiles.All(p=>timings.Choices.ContainsKey(p.Id))) return;
        var seeded=timings.WithProfiles(data.Profiles);
        try { ApplyTimings(seeded); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            timings=seeded;
            Notify("Timings unavailable","Could not save timing preferences. Your original settings are unchanged.");
        }
    }

    static string Greeting() => DateTime.Now.Hour switch
    {
        < 12 => "Good morning", < 18 => "Good afternoon", _ => "Good evening"
    };

    static string DurationText(int value) => value < 60 ? $"{value} min" :
        value % 60 == 0 ? $"{value/60}h" : $"{value/60}h {value%60}m";

    FrameworkElement StartPage(Profile profile)
    {
        var choice=timings.For(profile.Id);
        if (picker!=Picker.None) return PickerPage(profile,choice);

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

        var duration = Center(Label(Countdown(TimeSpan.FromMinutes(choice.Minutes)),70,"Ink",true));
        duration.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        var unit=Center(Label(choice.Rounds>1?"Focus per round":"Focus time",13,"Muted",true));
        var selectors = new UniformGrid {Columns=2};
        selectors.Children.Add(Space(ChoiceCard("Profile",profile.Name,AccessCount(profile),ProfileIcon(profile),
            ()=>OpenPicker(Picker.Profile)),right:7));
        selectors.Children.Add(Space(ChoiceCard("Timing",choice.Name,TimingDetail(choice),TimingIcon(),
            ()=>OpenPicker(Picker.Timing)),left:7));
        var main = Stack(taskBox,Space(duration,8),unit,Space(selectors,top:21));
        var summary = Center(Label("",14,"Ink",true));
        summary.TextAlignment = TextAlignment.Center;

        var start = Button(data.Mode==Enforcement.Unconfigured?"Set up protection":"Start focus",()=>
        {
            if (data.Mode==Enforcement.Unconfigured) { page="Settings"; Draw(); return; }
            Send(new("start",profile.Id,choice.Minutes,Rounds:choice.Rounds,BreakMinutes:choice.BreakMinutes,
                Intention:intention),()=>intention="");
        },true);
        start.Height=51; start.FontSize=16;
        main.Children.Add(Space(summary,top:13));
        main.Children.Add(Space(start,top:16));
        main.Children.Add(Space(RulePreview(profile,null),top:10));
        main.MaxWidth=568;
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
            var finish = now.AddMinutes(choice.Total).ToLocalTime();
            string estimated = clockFormat.Local(finish)+(finish.Date>now.Date?" tomorrow":"");
            summary.Text=DurationText(choice.Total)+" total  ·  Ends at "+estimated;
            UpdateBrowserNote(profile);
        };
        refreshSetup();
        return Stack(Card(main,24),Space(footer,top:15));
    }
}
