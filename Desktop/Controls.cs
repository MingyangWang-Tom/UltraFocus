using System.Windows.Automation;
using System.Windows.Media.Animation;
using System.Windows.Input;

namespace UltraFocus;

public partial class Shell
{
    static SolidColorBrush ColorOf(string value) => new((Color)ColorConverter.ConvertFromString(value));
    static Brush B(string key) => (Brush)Application.Current.Resources[key];
    bool dark;
    void Theme(bool night)
    {
        dark = night;
        foreach (var (key, day, evening) in new[] {
            ("Base","#F5F6FB","#14151F"), ("Surface","#FFFFFF","#1E2030"), ("Soft","#F1F2F8","#2B2E42"),
            ("Ink","#202239","#F3F3FC"), ("Muted","#646981","#B3B7CE"), ("Line","#E1E3EF","#35384E"),
            ("Accent","#5D50CC","#B1A6FF"), ("Primary","#5C50CF","#6457D5"), ("Tint","#EEECFE","#353157"),
            ("Good","#187A65","#64DBBD"), ("Bad","#B13E53","#FF94A3") })
            Application.Current.Resources[key] = ColorOf(night ? evening : day);
        Background = B("Base");
        Foreground = B("Ink");
    }

    static TextBlock Label(string text, double size = 14, string color = "Ink", bool bold = false, double bottom = 0) =>
        new() { Text = text, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Margin = new Thickness(0,0,0,bottom), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    new static TextBlock Icon(string symbol, string color = "Accent", double size = 18)
    {
        var icon = Label(symbol, size, color);
        icon.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        return icon;
    }
    static T Space<T>(T el, double top = 0, double right = 0, double bottom = 0, double left = 0) where T : FrameworkElement
    {
        el.Margin = new Thickness(left,top,right,bottom);
        return el;
    }
    static StackPanel Stack(params UIElement[] elements)
    {
        var panel = new StackPanel();
        foreach (var element in elements) panel.Children.Add(element);
        return panel;
    }
    static StackPanel Row(params UIElement[] elements)
    {
        var panel = Stack(elements);
        panel.Orientation = Orientation.Horizontal;
        return panel;
    }
    static DockPanel Pair(UIElement content, UIElement end)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(end, Dock.Right);
        panel.Children.Add(end);
        panel.Children.Add(content);
        return panel;
    }
    static Border Card(UIElement content, double padding = 22, string fill = "Surface", double radius = 19) =>
        new() { Background = B(fill), BorderBrush = B(fill == "Surface" ? "Line" : fill),
            BorderThickness = new Thickness(1), Padding = new Thickness(padding), CornerRadius = new CornerRadius(radius), Child = content };
    Button Button(string text, Action click, bool primary = false)
    {
        var button = new Button { Content = text };
        if (primary) { button.Background = B("Primary"); button.Foreground = Brushes.White; }
        button.Click += (_, _) => Safe(click);
        return button;
    }
    void Safe(Action action)
    {
        try { action(); }
        catch (Exception ex) { Notice(ex.Message); }
    }
    static TextBox Input(string value, string name, double width = double.NaN)
    {
        var box = new TextBox { Text = value, Width = width, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(box, name);
        return box;
    }
    static ComboBox Combo<T>(IEnumerable<T> items, string field, string name, int index = 0)
    {
        var box = new ComboBox { ItemsSource = items.ToList(), DisplayMemberPath = field, SelectedIndex = index };
        AutomationProperties.SetName(box, name);
        return box;
    }
    static StackPanel Field(string name, FrameworkElement content) =>
        Space(Stack(Label(name, 13, "Muted", true, 7), content), bottom: 16);
    static Border Pill(string label, string color = "Accent") => new()
    {
        Background = B("Tint"), Padding = new Thickness(12,6,12,6), CornerRadius = new CornerRadius(16),
        Child = Label(label, 12, color, true), VerticalAlignment = VerticalAlignment.Center
    };
    static T Center<T>(T el) where T: FrameworkElement { el.HorizontalAlignment = HorizontalAlignment.Center; return el; }

    void Notice(string message)
    {
        banner.Text = message;
        banner.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }
    void Draw()
    {
        refreshSetup = null;
        refreshUpdates = null;
        refreshNow = null;
        if (data.Active != null && page != "End early") page = "Focus";
        if (page!="Focus" || data.Active!=null) picker=Picker.None;
        if (page != "Profiles") draft = null;
        if (page != "Schedule") editingSchedule = null;
        var side = new DockPanel { Width = 194, Background = B("Surface"), LastChildFill = true };
        StackPanel Logo()
        {
            var mark = new Image { Source=base.Icon, Width=42, Height=42 };
            RenderOptions.SetBitmapScalingMode(mark,BitmapScalingMode.HighQuality);
            return Row(mark, Space(Label("UltraFocus",19,"Ink",true),left:10));
        }
        var nav = Stack(Space(Logo(),28,0,38,17));
        foreach (var (text, glyph) in new[] { ("Focus","\uE916"), ("Profiles","\uE8FD"), ("Schedule","\uE787"), ("Settings","\uE713") })
        {
            bool selected = text == page || page == "End early" && text == "Focus";
            var button = Button(text, () => { page = text; picker=Picker.None; Draw(); });
            button.IsEnabled = data.Active == null || text == "Focus";
            button.Content = Row(Space(Icon(glyph, selected ? "Accent" : "Muted"),right:13),
                Label(text,15,selected ? "Accent" : "Muted",true));
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.Background = selected ? B("Tint") : Brushes.Transparent;
            button.Padding = new Thickness(16,13,16,13);
            nav.Children.Add(Space(button,0,13,5,13));
        }
        var status = Stack(Label("Protection",12,"Muted",true,5),
            Label(ModeName(),13, data.Mode == Enforcement.Unconfigured ? "Muted" : "Good", true));
        DockPanel.SetDock(status, Dock.Bottom);
        side.Children.Add(Space(status,0,10,27,26));
        side.Children.Add(nav);
        var shell = new DockPanel();
        if (data.Active==null && page!="Complete") shell.Children.Add(side);
        var main = new DockPanel { Margin = new Thickness(30,28,30,20) };
        FrameworkElement title = Label(page=="Focus" ? Greeting() : page,29,"Ink",true);
        if (page=="Complete") title=Logo();
        if (page=="Focus" && data.Active is { } session)
        {
            var label=Label(session.Profile.Name,17,"Ink",true);
            label.TextTrimming=TextTrimming.CharacterEllipsis;
            label.TextWrapping=TextWrapping.NoWrap;
            label.MaxWidth=360;
            title=Row(Space(Icon("\uE916","Accent",21),right:10),label);
        }
        updateBadge=Button("Updates",()=>{ page="Settings"; picker=Picker.None; Draw(); });
        updateBadge.Foreground=B("Accent");
        updateBadge.Background=B("Tint");
        RefreshUpdates();
        var heading = Pair(title, data.Active == null
            ? Row(Space(updateBadge,right:8),Pill(DateTime.Now.ToString("dddd, MMM d"))) : TimerActions());
        banner = Label("",14,"Bad",true,14);
        var top = Stack(Space(heading,bottom:24), banner);
        DockPanel.SetDock(top, Dock.Top);
        main.Children.Add(top);
        Notice(data.Warning ?? "");
        var pane = page switch
        {
            "Profiles" => Profiles(), "Schedule" => SchedulePage(), "Settings" => Settings(),
            "End early" => Challenge(), "Complete" => CompletionPage(), _ => FocusPage()
        };
        main.Children.Add(new ScrollViewer { Content = pane, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0,0,6,6) });
        shell.Children.Add(main);
        Content = shell;
        if (SystemParameters.ClientAreaAnimation && IsVisible)
            pane.BeginAnimation(OpacityProperty, new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(160)));
        UpdateClock();
    }
    string ModeName() => data.Mode switch
    {
        Enforcement.WindowGuard => "Window blocking",
        Enforcement.WindowsPolicy => "Launch prevention",
        _ => "Setup needed"
    };
}
