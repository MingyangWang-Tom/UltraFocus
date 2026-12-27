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
        if (p.Id != selected || minutes == 0) minutes = p.Minutes;
        selected = p.Id;
        return p;
    }

    FrameworkElement FocusPage()
    {
        var p = Current();
        var active = data.Active;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1.25, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        var clock = new Grid { Width = 294, Height = 294 };
        clock.Children.Add(new Ellipse { Stroke=B("Tint"), StrokeThickness=10 });
        ring = new Ellipse { Stroke=B("Primary"), StrokeThickness=10, StrokeDashCap=PenLineCap.Round,
            RenderTransform = new RotateTransform(-90,147,147) };
        clock.Children.Add(ring);
        digits = Label("",62,"Ink",true);
        digits.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        clockNote = Label("",14,"Muted");
        var inside = Stack(Center(Space(Icon(active == null ? "\uE916" : "\uE72E", "Accent",23),bottom:4)),
            Center(digits), Center(Space(clockNote,top:4)));
        inside.VerticalAlignment = VerticalAlignment.Center;
        clock.Children.Add(inside);
        var timerPanel = Stack(Center(Pill(active == null ? "Ready to focus" : p.Name)),
            Center(Space(clock,26,0,26)));
        if (active == null)
        {
            var custom = Input(minutes.ToString(),"Custom duration in minutes",60);
            custom.TextAlignment = TextAlignment.Center;
            custom.TextChanged += (_,_) => { int.TryParse(custom.Text, out minutes); UpdateClock(); };
            var presets = Row();
            foreach (int n in new[]{ 15,25,50 })
            {
                var preset = Button(n + "m", () => { minutes = n; Draw(); });
                if (minutes == n) { preset.Background=B("Tint"); preset.Foreground=B("Accent"); }
                presets.Children.Add(Space(preset,right:6));
            }
            presets.Children.Add(custom);
            presets.Children.Add(Space(Label("min",13,"Muted"),left:5));
            timerPanel.Children.Add(Center(presets));
            var start = Button(data.Mode == Enforcement.Unconfigured ? "Set up protection" : "Start focus", () =>
            {
                if (data.Mode == Enforcement.Unconfigured) { page="Settings"; Draw(); }
                else Send(new("start", p.Id, minutes));
            }, true);
            start.Height = 52;
            start.FontSize = 16;
            timerPanel.Children.Add(Space(start,22,6,2,6));
        }
        else
        {
            timerPanel.Children.Add(Center(Label("Your allowlist is locked for this session.",14,"Muted")));
            timerPanel.Children.Add(Space(Button("End early", () => { page="End early"; Draw(); }),26,12,10,12));
        }
        grid.Children.Add(Card(timerPanel,24));
        var right = Stack();
        var items = Stack(Pair(Label("Session profile",18,"Ink",true), active == null ?
            Button("Edit", () => { page="Profiles"; Draw(); }) : Pill("Locked")));
        if (active == null)
        {
            var choose = Combo(data.Profiles, "Name","Session profile",data.Profiles.FindIndex(x => x.Id == p.Id));
            choose.SelectionChanged += (_,_) =>
            {
                if (choose.SelectedItem is Profile next && selected != next.Id)
                { selected=next.Id; minutes=next.Minutes; Draw(); }
            };
            items.Children.Add(Space(choose,14));
        }
        else items.Children.Add(Space(Label(p.Name,20,"Accent",true),top:14));
        void List(string title, string icon, IEnumerable<string> names)
        {
            var entries = names.ToList();
            items.Children.Add(Space(Pair(Row(Space(Icon(icon),right:10),Label(title,14,"Ink",true)),
                Label(entries.Count.ToString(),14,"Muted",true)),22,0,8));
            items.Children.Add(Label(entries.Count == 0 ? "None selected" : string.Join("   ·   ", entries),14,"Muted"));
        }
        List("Allowed apps", "\uECAA", p.Apps.Select(a=>a.Name));
        List("Allowed websites", "\uE774", p.Sites.Select(s => (s.Subdomains ? "*." : "") + s.Host));
        if (active?.Passes.Count > 0) List("Temporary access","\uE8AB",active.Passes);
        browserNote = Label("",13,"Bad");
        items.Children.Add(Space(browserNote,top:10));
        right.Children.Add(Card(items));
        var next = data.Upcoming(DateTimeOffset.UtcNow,TimeZoneInfo.Local).FirstOrDefault();
        var note = next == null ? "No upcoming sessions" :
            data.Profiles.Single(x => x.Id == next.Rule.ProfileId).Name + " · " + next.Start.ToLocalTime().ToString("ddd, MMM d · h:mm tt");
        var schedule = Stack(Row(Space(Icon("\uE787"),right:10),Label("Up next",16,"Ink",true)),
            Space(Label(note,14,"Muted"),top:12));
        if (active == null) schedule.Children.Add(Space(Button("View schedule", () => {page="Schedule";Draw();}),top:18));
        right.Children.Add(Space(Card(schedule),top:18));
        Grid.SetColumn(right,1);
        grid.Children.Add(Space(right,left:18));
        return grid;
    }

    void UpdateClock()
    {
        if (digits == null || ring == null || clockNote == null || page != "Focus") return;
        var active = data.Active;
        var left = active == null ? TimeSpan.FromMinutes(Math.Clamp(minutes,0,720)) :
            TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((active.End - DateTimeOffset.UtcNow).TotalSeconds)));
        digits.FontSize = left.TotalHours >= 1 ? 48 : 62;
        digits.Text = left.TotalHours >= 1 ? left.ToString(@"h\:mm\:ss") : left.ToString(@"mm\:ss");
        var fraction = active == null ? 1 : Math.Clamp(left.TotalSeconds/(active.End-active.Start).TotalSeconds,0,1);
        ring.StrokeDashArray = new DoubleCollection { Math.Max(.001,89.22 * fraction), 100 };
        clockNote.Text = active == null ? "Focus time" : "Until " + active.End.ToLocalTime().ToString("t");
        var missing = (active?.Profile ?? data.Profiles.FirstOrDefault(x=>x.Id == selected) ?? data.Profiles[0]).Apps.Select(a=>System.IO.Path.GetFileName(a.Identity).ToLowerInvariant())
            .Where(x=>x=="chrome.exe" && !connected.Contains("chrome") || x=="msedge.exe" && !connected.Contains("edge"))
            .Select(x=>x=="chrome.exe" ? "Chrome" : "Edge").ToList();
        browserNote!.Text = missing.Count == 0 ? "" : string.Join(" and ",missing) + " will stay minimized until the extension connects.";
        browserNote.Visibility = missing.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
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
        return Card(Stack(Label("Take a moment",22,"Ink",true,8),
            Label("Type this passage exactly to unlock your session. Pasting is disabled.",14,"Muted",false,20),
            Card(passage,16,"Soft"), Space(input,16,0,12), progress,
            Space(Pair(Button("Continue focusing",()=>{page="Focus";Draw();},true),Space(submit,left:14)),top:20)));
    }
}
