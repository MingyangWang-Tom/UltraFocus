using System.Windows.Input;

namespace UltraFocus;

public partial class Shell
{
    static string TimerPreference => Path.Combine(Home, "compact-timer");
    bool compact;
    Window? mini;
    bool draggingTimer;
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
            Space(Label("Drag the timer to move it, double-click to open UltraFocus or right-click for options.",13,"Muted"),8,0,14),
            TimerOptionsEditor());
    }

    static string Countdown(TimeSpan remaining) => remaining.ToString(
        remaining.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss");

    static TimeSpan Remaining(Session active) => TimeSpan.FromSeconds(
        Math.Max(0, Math.Ceiling((active.Phase.End - DateTimeOffset.UtcNow).TotalSeconds)));

    TextBlock? miniTask, miniNext, miniIcon;
    Border? miniProgress;
    static int TimerWidth(TimerSize size) => size switch
    {
        TimerSize.Minimal=>188, TimerSize.Compact=>238, _=>314
    };

    Border TimerFace()
    {
        bool minimal=timerOptions.Size==TimerSize.Minimal;
        bool detailed=timerOptions.Size==TimerSize.Detailed;
        miniLabel = minimal ? null : Label("",13,"Accent",true);
        miniTime = Label("",minimal?21:28,"Ink",true);
        miniIcon = Icon("\uE916","Accent",minimal?15:18);
        var clock=Stack();
        if (miniLabel!=null) clock.Children.Add(miniLabel);
        clock.Children.Add(miniTime);
        var grip=Row(Space(miniIcon,right:minimal?7:11),clock);
        var controls=Row();
        void Control(string text,string glyph,Action action)
        {
            var b=Button("",action);
            b.Content=Icon(glyph,"Ink",13);
            b.Width=27; b.Height=27; b.Padding=new Thickness(0);
            b.ToolTip=text;
            System.Windows.Automation.AutomationProperties.SetName(b,text);
            controls.Children.Add(Space(b,left:4));
        }
        Control("Open UltraFocus","\uE8A7",Reveal);
        Control("Timer options","\uE712",()=>
        {
            var menu=TimerMenu();
            menu.PlacementTarget=controls;
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen=true;
        });
        var top=new Grid();
        controls.HorizontalAlignment=HorizontalAlignment.Right;
        top.Children.Add(grip);
        top.Children.Add(controls);
        var body=Stack(top);
        miniTask=miniNext=null;
        if (detailed)
        {
            miniTask=Label("",15,"Ink",true);
            miniTask.TextWrapping=TextWrapping.NoWrap;
            miniTask.TextTrimming=TextTrimming.CharacterEllipsis;
            miniNext=Label("",13,"Muted");
            body.Children.Add(Space(miniTask,top:7));
            body.Children.Add(Space(miniNext,top:3));
        }
        miniProgress=new Border {Background=B("Primary"),CornerRadius=new CornerRadius(2)};
        var progress=new Border {Child=miniProgress,Height=3,CornerRadius=new CornerRadius(2),Background=B("Line")};
        body.Children.Add(Space(progress,top:minimal?5:9));
        var face=Card(body,minimal?9:13,"Surface",minimal?13:17);
        face.Width=TimerWidth(timerOptions.Size);
        face.Cursor=Cursors.SizeAll;
        void Hover()
        {
            bool visible=face.IsMouseOver || face.IsKeyboardFocusWithin;
            controls.Opacity=visible ? 1 : 0;
            grip.HorizontalAlignment=visible || detailed ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        }
        face.MouseEnter+=(_,_)=>Hover();
        face.MouseLeave+=(_,_)=>Hover();
        face.IsKeyboardFocusWithinChanged+=(_,_)=>Hover();
        Hover();
        face.MouseRightButtonUp+=(_,e)=>
        {
            var menu=TimerMenu();
            menu.PlacementTarget=face;
            menu.Placement=System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen=true;
            e.Handled=true;
        };
        Point? origin=null;
        face.MouseLeftButtonDown+=(_,e)=>
        {
            if (e.ClickCount==2) { Reveal(); return; }
            origin=e.GetPosition(face);
            face.CaptureMouse();
        };
        face.LostMouseCapture+=(_,_)=>origin=null;
        face.MouseLeftButtonUp+=(_,_)=>face.ReleaseMouseCapture();
        face.MouseMove+=(_,e)=>
        {
            if (origin is not { } start || e.LeftButton!=MouseButtonState.Pressed || mini==null) return;
            var delta=e.GetPosition(face)-start;
            if (Math.Abs(delta.X)<SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y)<SystemParameters.MinimumVerticalDragDistance) return;
            origin=null;
            face.ReleaseMouseCapture();
            draggingTimer=true;
            try { mini.DragMove(); }
            finally
            {
                draggingTimer=false;
                PlaceTimer(true);
            }
        };
        return face;
    }

    void UpdateMini()
    {
        var active=data.Active;
        if (active==null) { Title="UltraFocus"; return; }
        var time=Countdown(Remaining(active));
        Title=$"{time} · {PhaseName(active)} · UltraFocus";
        if (miniTime==null) return;
        var phase=active.Phase;
        var accent=B(phase.IsBreak?"Good":"Accent");
        if (miniLabel!=null)
        {
            miniLabel.Text=PhaseName(active);
            miniLabel.Foreground=accent;
        }
        miniTime.Text=time;
        miniTime.FontSize=timerOptions.Size==TimerSize.Minimal ? (time.Length>5?17:21) : (time.Length>5?24:28);
        miniIcon!.Text=phase.IsBreak?"\uE785":"\uE916";
        miniIcon.Foreground=accent;
        if (miniTask!=null && miniNext!=null)
        {
            miniTask.Text=active.Intention ?? active.Profile.Name;
            miniTask.ToolTip=miniTask.Text;
            string next=phase.IsBreak?"Focus resumes at ":phase.Round<active.Rounds?"Break starts at ":"Session ends at ";
            miniNext.Text=next+clockFormat.Local(phase.End);
        }
        double fraction=(DateTimeOffset.UtcNow-phase.Start).TotalSeconds/(phase.End-phase.Start).TotalSeconds;
        miniProgress!.Background=accent;
        miniProgress.RenderTransform=new ScaleTransform(Math.Clamp(fraction,0,1),1);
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
            Title = "UltraFocus timer", Icon=base.Icon, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true, Background = Brushes.Transparent, Topmost = timerOptions.Pin,
            Opacity = timerOptions.Opacity/100d,
            ShowInTaskbar = false, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight,
            Left = area.Right - TimerWidth(timerOptions.Size) - 10, Top = area.Top + 10, Content = TimerFace(),
            FontFamily = FontFamily, FontSize = FontSize
        };
        mini.SourceInitialized += (_,_) => Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>PlaceTimer(false));
        mini.DpiChanged += (_,_) =>
        {
            if (!draggingTimer)
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>PlaceTimer(false));
        };
        mini.Closed += (_,_) =>
        {
            mini = null; miniTime = miniLabel = miniTask = miniNext = miniIcon = null;
            miniProgress = null;
        };
        UpdateMini();
        mini.Show();
    }
}
