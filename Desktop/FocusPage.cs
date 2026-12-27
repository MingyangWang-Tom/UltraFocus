using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace UltraFocus;

public partial class Shell
{
    Profile Current()
    {
        if (data.Active is { } active) return active.Profile;
        var p = data.Profiles.FirstOrDefault(x => x.Id == selected) ?? data.Profiles[0];
        if (p.Id!=selected && (rhythm=="Single round" || rhythm=="Profile default")) UseProfile(p);
        if (rhythm=="Single round" && minutes==0) minutes = p.Minutes;
        selected = p.Id;
        return p;
    }

    FrameworkElement RulePreview(Profile profile, Session? active)
    {
        var details = Stack();
        void Resources(string title, IEnumerable<string> items)
        {
            var values = items.ToArray();
            details.Children.Add(Space(Label(title,13,"Muted",true),top:8,bottom:3));
            details.Children.Add(Label(values.Length==0 ? "None selected" : string.Join("   ·   ",values)));
        }
        Resources("Allowed apps",profile.Apps.Select(a=>a.Name));
        Resources("Allowed websites",profile.Sites.Select(s=>(s.Subdomains?"*.":"")+s.Host));
        if (active?.Passes.Count>0) Resources("Temporary access",active.Passes);
        if (active==null)
            details.Children.Add(Space(Button("Edit profile",()=>{page="Profiles";draft=Json.Copy(profile);Draw();}),top:12));
        details.MaxWidth=500;
        browserNote = Label("",13,"Bad");
        browserNote.TextAlignment=TextAlignment.Center;
        var toggle = new Button();
        toggle.Background=Brushes.Transparent;
        void ShowRules()
        {
            details.Visibility=revealRules ? Visibility.Visible : Visibility.Collapsed;
            bool resting=active?.Phase.IsBreak==true;
            int apps=profile.Apps.Count, sites=profile.Sites.Count;
            string title = active==null
                ? $"{apps} allowed app{(apps==1?"":"s")}  ·  {sites} website{(sites==1?"":"s")}"
                : resting ? "Restrictions off during break" : ModeName()+" active";
            toggle.Content=Row(Space(Icon(resting?"\uE785":"\uE72E",resting?"Good":"Accent",14),right:8),
                Label(title,13,"Muted",true),Space(Icon(revealRules?"\uE70E":"\uE70D","Muted",11),left:9));
            System.Windows.Automation.AutomationProperties.SetName(toggle,title+" · View allowlist");
        }
        toggle.Click += (_,_)=>{ revealRules=!revealRules; ShowRules(); };
        ShowRules();
        return Stack(Center(toggle),browserNote,details);
    }

    void UpdateBrowserNote(Profile profile)
    {
        if (browserNote==null) return;
        var missing = profile.Apps.Select(a=>System.IO.Path.GetFileName(a.Identity).ToLowerInvariant())
            .Where(x=>x=="chrome.exe" && !connected.Contains("chrome") || x=="msedge.exe" && !connected.Contains("edge"))
            .Select(x=>x=="chrome.exe" ? "Chrome" : "Edge").Distinct().ToList();
        browserNote.Text=missing.Count==0 ? "" : string.Join(" and ",missing)+" will stay minimized during focus until the extension connects.";
        browserNote.Visibility=missing.Count==0 ? Visibility.Collapsed : Visibility.Visible;
    }

    FrameworkElement FocusPage()
    {
        if (data.Active is not { } active) return StartPage(Current());
        var phase = active.Phase;
        var accent = phase.IsBreak ? "Good" : "Accent";
        var heading = Center(Label(phase.IsBreak?"Take a breather":active.Intention ?? active.Profile.Name,27,"Ink",true));
        heading.TextAlignment = TextAlignment.Center;
        heading.MaxWidth = 720;
        var clock = new Grid {Width=278,Height=278};
        clock.Children.Add(new Ellipse {Stroke=B("Soft"),StrokeThickness=8});
        ring = new Ellipse {Stroke=B(phase.IsBreak?"Good":"Primary"),StrokeThickness=8,StrokeDashCap=PenLineCap.Round,
            RenderTransform=new RotateTransform(-90,139,139)};
        clock.Children.Add(ring);
        digits=Label("",62,"Ink",true);
        digits.FontFamily=new FontFamily("Segoe UI Variable Display, Segoe UI");
        clockNote=Label("",14,"Muted");
        var inside=Stack(Center(Label(phase.IsBreak?"BREAK":"FOCUS",13,accent,true)),
            Center(digits),Center(Space(clockNote,top:4)));
        inside.VerticalAlignment=VerticalAlignment.Center;
        clock.Children.Add(inside);

        var dots=Center(Row());
        if (active.Rounds>1)
        {
            // Keep the current round visible even on very long sessions.
            int first=Math.Clamp(phase.Round-5,1,Math.Max(1,active.Rounds-10));
            if(first>1) dots.Children.Add(Label("…",13,"Muted"));
            for(int i=first;i<=Math.Min(active.Rounds,first+10);i++)
            {
                bool done=i<phase.Round || phase.IsBreak && i==phase.Round;
                dots.Children.Add(Space(new Ellipse {Width=11, Height=11,
                    Fill=B(done ? accent : "Soft"), Stroke=B(i<=phase.Round ? accent : "Line"),
                    StrokeThickness=2, VerticalAlignment=VerticalAlignment.Center},right:4,left:4));
            }
            if(first+10<active.Rounds) dots.Children.Add(Label("…",13,"Muted"));
            dots.Children.Add(Space(Label($"Round {phase.Round} of {active.Rounds}",14,"Muted",true),left:11));
        }
        string next=phase.IsBreak ? "Focus resumes at " : phase.Round<active.Rounds ? "Break starts at " : "Session ends at ";
        var nextLine=next+clockFormat.Local(phase.End);
        if (phase.End!=active.End) nextLine+="   ·   Session ends at "+clockFormat.Local(active.End);
        var exit=Button("End early",()=>{page="End early";Draw();});
        exit.Background=Brushes.Transparent;
        exit.Foreground=B("Muted");
        var rules=RulePreview(active.Profile,active);
        rules.MaxWidth=540;
        var main=Stack(heading,Center(Space(clock,20,0,18)),dots,
            Center(Space(Label(nextLine,15,"Ink",true),top:12)),Space(rules,top:9),Center(Space(exit,top:8)));
        main.VerticalAlignment=VerticalAlignment.Center;
        return main;
    }

    void UpdateClock()
    {
        UpdateMini();
        refreshNow?.Invoke();
        if (page!="Focus") return;
        if (data.Active is not { } active) { refreshSetup?.Invoke(); return; }
        if (digits==null || ring==null || clockNote==null) return;
        var left=Remaining(active);
        digits.FontSize=left.TotalHours>=1?47:62;
        digits.Text=Countdown(left);
        var phase=active.Phase;
        double fraction=Math.Clamp(left.TotalSeconds/(phase.End-phase.Start).TotalSeconds,0,1);
        ring.StrokeDashArray=new DoubleCollection {Math.Max(.001,Math.PI*270/8*fraction),110};
        clockNote.Text=phase.IsBreak ? "until next round" : active.Rounds==1 ? "remaining" : "left in this round";
        UpdateBrowserNote(active.Profile);
    }

    FrameworkElement Challenge()
    {
        var session = data.Active!;
        var input = Input("","Type the passage");
        input.TextWrapping = TextWrapping.Wrap;
        input.MinHeight=130;
        input.AllowDrop=false;
        input.ContextMenu=null;
        input.IsUndoEnabled=false;
        DataObject.AddPastingHandler(input, (_,e) => e.CancelCommand());
        CommandManager.AddPreviewExecutedHandler(input, (_,e) => { if (e.Command == ApplicationCommands.Paste) e.Handled = true; });
        var progress = Label("Begin when you are ready.",14,"Muted");
        var passage = Label("",17);
        passage.LineHeight=28;
        var submit = Button("End session", () => Send(new("end",session.Id,Text:input.Text),()=>page="Focus"));
        void Refresh()
        {
            string expected = session.Passage;
            int good = 0;
            while (good < Math.Min(expected.Length,input.Text.Length) && input.Text[good]==expected[good]) good++;
            passage.Inlines.Clear();
            passage.Inlines.Add(new Run(expected[..good]) {Foreground=B("Good")});
            if (good < input.Text.Length && good < expected.Length)
                passage.Inlines.Add(new Run(expected[good].ToString()) { Background=B("Bad"), Foreground=Brushes.White });
            passage.Inlines.Add(new Run(expected[(good < input.Text.Length && good < expected.Length ? good+1 : good)..]));
            progress.Text = good < input.Text.Length ? $"Check character {good+1}." : $"{good} of {expected.Length} characters";
            progress.Foreground=B(good<input.Text.Length ? "Bad" : "Muted");
            submit.IsEnabled = input.Text == expected;
        }
        input.TextChanged += (_,_)=>Refresh();
        Refresh();
        var card = Card(Stack(Label("Take a moment",22,"Ink",true,8),
            Label("Type this passage exactly to unlock your session. Pasting is disabled.",14,"Muted",false,20),
            Card(passage,16,"Soft"), Space(input,16,0,12), progress,
            Space(Pair(Button("Continue focusing",()=>{page="Focus";Draw();},true),Space(submit,left:14)),top:20)));
        card.MaxWidth=820;
        return card;
    }
}
