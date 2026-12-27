using System.Windows.Controls.Primitives;

namespace UltraFocus;

public partial class Shell
{
    sealed record Completion(History Stats, Guid ProfileId, string? Intention);
    Completion? completed;
    static string SkipSummaryFile => Path.Combine(Home,"skip-summary");
    bool ShowCompletion => preview || !File.Exists(SkipSummaryFile);

    CheckBox CompletionPreference()
    {
        var check = new CheckBox {Content="Show a summary after sessions finish",IsChecked=ShowCompletion};
        check.Click += (_,_) => Safe(() =>
        {
            if (preview) return;
            try
            {
                Directory.CreateDirectory(Home);
                if (check.IsChecked==true) File.Delete(SkipSummaryFile);
                else File.WriteAllText(SkipSummaryFile,"1");
            }
            finally { check.IsChecked=ShowCompletion; }
        });
        return check;
    }

    FrameworkElement CompletionPage()
    {
        var result = completed!;
        var record = result.Stats;
        var duration = record.FocusBetween(record.Start,record.End);
        int focusedMinutes = (int)Math.Round(duration.TotalMinutes,MidpointRounding.AwayFromZero);
        var focus = focusedMinutes==0 ? "< 1 min" : DurationText(focusedMinutes);
        int count = record.CompletedRounds;
        var stats = new UniformGrid {Columns=2};
        StackPanel Metric(string value,string caption) =>
            Stack(Center(Label(value,28,"Ink",true,3)),Center(Label(caption,14,"Muted")));
        stats.Children.Add(Metric(focus,"Focus time"));
        stats.Children.Add(new Border {Child=Metric(count.ToString(),count==1?"Round completed":"Rounds completed"),
            BorderBrush=B("Line"),BorderThickness=new Thickness(1,0,0,0)});

        var mark = Center(Card(Icon("\uE73E","Good",34),20,"Soft",50));
        var heading = Center(Label("Session complete",32,"Ink",true,7));
        var range = clockFormat.Local(record.Start)+" – "+clockFormat.Local(record.End);
        if (record.End.LocalDateTime.Date>record.Start.LocalDateTime.Date) range+=" (+1 day)";
        var subtitle = Center(Label(record.Profile+"   ·   "+range,15,"Muted"));
        subtitle.TextAlignment=TextAlignment.Center;
        var content = Stack(Space(mark,bottom:15),heading,subtitle);
        if (result.Intention is { } intention)
        {
            var goal=Center(Label(intention,17,"Ink",true));
            goal.TextAlignment=TextAlignment.Center;
            content.Children.Add(Space(goal,top:18));
        }
        content.Children.Add(Space(Card(stats,19,"Soft",14),top:26,bottom:26));

        void Done()
        {
            completed=null;
            page="Focus";
            Draw();
        }
        var profile=data.Profiles.FirstOrDefault(p=>p.Id==result.ProfileId);
        int total=(int)(record.End-record.Start).TotalMinutes;
        int work=total-(record.Rounds-1)*record.BreakMinutes;
        // Scheduled rounds can have fractional minutes or run across a clock change.
        // Manual sessions can only repeat a plan with whole minutes per round.
        if (profile!=null && total<=720 && work>=record.Rounds && work%record.Rounds==0)
        {
            var repeat=Button("Start another session",()=>
                Send(new("start",profile.Id,work/record.Rounds,Rounds:record.Rounds,BreakMinutes:record.BreakMinutes)),true);
            content.Children.Add(Center(Row(Space(Button("Done",Done),right:10),repeat)));
            content.Children.Add(Center(Space(Label($"Same profile and timing   ·   {DurationText(total)} total",13,"Muted"),top:12)));
        }
        else
        {
            var setup=Button("Set up another session",()=>
            {
                if (profile!=null) UseProfile(profile);
                Done();
            },true);
            setup.ToolTip="Review the last timing selected for this profile.";
            content.Children.Add(Center(Row(Space(Button("Done",Done),right:10),setup)));
        }
        var card=Center(Card(content,38));
        card.VerticalAlignment=VerticalAlignment.Center;
        card.Width=552;
        return Space(card,bottom:30);
    }
}
