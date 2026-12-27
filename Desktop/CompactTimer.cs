using System.Windows.Input;

namespace UltraFocus;

public partial class Shell
{
    static string TimerPreference => Path.Combine(Home, "compact-timer");
    bool compact;
    Window? mini;
    TextBlock? miniTime, miniLabel;

    FrameworkElement TimerPreferences()
    {
        var choose = Combo(new[] { new { Name = "Minimize to taskbar" }, new { Name = "Show a small timer" } },
            "Name", "When focus starts", compact ? 1 : 0);
        choose.SelectionChanged += (_,_) => Safe(() =>
        {
            Directory.CreateDirectory(Home);
            bool showTimer = choose.SelectedIndex == 1;
            if (showTimer) File.WriteAllText(TimerPreference, "1");
            else File.Delete(TimerPreference);
            compact = showTimer;
        });
        return Stack(Label("When focus starts",14,"Ink",true,8),choose,
            Space(Label("The small timer stays on top. Drag it to move it or select Open to return.",13,"Muted"),8,0,14));
    }

    static string Countdown(TimeSpan remaining) => remaining.ToString(
        remaining.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss");

    static TimeSpan Remaining(Session active) => TimeSpan.FromSeconds(
        Math.Max(0, Math.Ceiling((active.Phase.End - DateTimeOffset.UtcNow).TotalSeconds)));

    Border TimerFace()
    {
        miniLabel = Label("Focus",13,"Accent",true);
        miniTime = Label("",26,"Ink",true);
        var open = Button("Open", Reveal);
        open.VerticalAlignment = VerticalAlignment.Center;
        var grip = Row(Space(Icon("\uE700","Muted",14),right:13), Stack(miniLabel,miniTime));
        grip.Cursor = Cursors.SizeAll;
        grip.MouseLeftButtonDown += (_,e) =>
        {
            if (e.ClickCount == 2) Reveal();
            else if (e.LeftButton == MouseButtonState.Pressed) mini?.DragMove();
        };
        var face = Card(Pair(grip,open),13,"Surface",16);
        face.Width = 265;
        return face;
    }

    void UpdateMini()
    {
        var active = data.Active;
        if (active == null) { Title = "UltraFocus"; return; }
        string time = Countdown(Remaining(active));
        Title = $"{time} · {PhaseName(active)} · UltraFocus";
        if (miniLabel != null)
        {
            miniLabel.Text = PhaseName(active);
            miniLabel.Foreground = B(active.Phase.IsBreak ? "Good" : "Accent");
        }
        if (miniTime != null) miniTime.Text = time;
    }

    void PresentSession()
    {
        mini?.Close();
        if (data.Active == null || preview) return;
        // Keep the main window available in the taskbar, even for a tray launch.
        WindowState = WindowState.Minimized;
        if (!IsVisible)
        {
            ShowActivated = false;
            Show();
            ShowActivated = true;
        }
        if (!compact) return;
        var area = SystemParameters.WorkArea;
        mini = new Window
        {
            Title = "UltraFocus timer", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
            ShowInTaskbar = false, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight,
            Left = area.Right - 285, Top = area.Top + 20, Content = TimerFace(),
            FontFamily = FontFamily, FontSize = FontSize
        };
        mini.Closed += (_,_) => { mini = null; miniTime = miniLabel = null; };
        UpdateMini();
        mini.Show();
    }
}
