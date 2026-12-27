using System.Windows.Input;

namespace UltraFocus;

public partial class Shell
{
    static string TimerPreference => Path.Combine(Home, "compact-timer");
    bool compact;
    Window? mini;
    TextBlock? miniTime, miniLabel;

    void SaveTimerPreference(bool showTimer)
    {
        if (!preview)
        {
            Directory.CreateDirectory(Home);
            if (showTimer) File.WriteAllText(TimerPreference, "1");
            else File.Delete(TimerPreference);
        }
        compact = showTimer;
    }

    StackPanel TimerActions()
    {
        Button Minimize(string label, string glyph, bool showTimer)
        {
            var action = Button(label, () =>
            {
                SaveTimerPreference(showTimer);
                PresentSession();
            });
            action.Content = Row(Space(Icon(glyph,"Accent",15),right:8),Label(label,14,"Ink",true));
            action.Background = B("Surface");
            action.BorderBrush = B("Line");
            action.ToolTip = "Minimize now and remember this choice for future sessions.";
            System.Windows.Automation.AutomationProperties.SetName(action, "Minimize to " + label);
            return action;
        }
        return Row(Space(Label("Minimize to",13,"Muted"),right:10),
            Minimize("Small timer","\uE8A7",true),Space(Minimize("Taskbar","\uE921",false),left:8));
    }

    FrameworkElement TimerPreferences()
    {
        var choose = Combo(new[] { new { Name = "Minimize to taskbar" }, new { Name = "Show a small timer" } },
            "Name", "When focus starts", compact ? 1 : 0);
        choose.SelectionChanged += (_,_) => Safe(() => SaveTimerPreference(choose.SelectedIndex == 1));
        return Stack(Label("When focus starts",14,"Ink",true,8),choose,
            Space(Label("You can switch this choice during a session. Drag the small timer to move it or select Open to return.",13,"Muted"),8,0,14));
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
        if (preview) return;
        if (data.Active == null) { mini?.Close(); return; }
        // Keep the main window available in the taskbar, even for a tray launch.
        WindowState = WindowState.Minimized;
        if (!IsVisible)
        {
            ShowActivated = false;
            Show();
            ShowActivated = true;
        }
        SyncTimerWindow();
    }

    void SyncTimerWindow()
    {
        if (!compact || data.Active == null || WindowState != WindowState.Minimized || !IsVisible)
        {
            mini?.Close();
            return;
        }
        if (mini != null) return;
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
