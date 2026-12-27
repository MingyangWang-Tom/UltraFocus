using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace UltraFocus;

public partial class Shell
{
    enum TimerSize { Minimal, Compact, Detailed }
    sealed record TimerOptions(TimerSize Size=TimerSize.Compact, int Opacity=100, bool Pin=true,
        string? Display=null, double X=1, double Y=0);
    TimerOptions timerOptions=new();
    static string TimerOptionsFile=>Path.Combine(Home,"timer-options.json");

    void LoadTimerOptions()
    {
        try
        {
            if (!File.Exists(TimerOptionsFile)) return;
            var options=Json.Read<TimerOptions>(File.ReadAllText(TimerOptionsFile));
            if (Enum.IsDefined(options.Size) && options.Opacity is >=40 and <=100 &&
                options.X is >=0 and <=1 && options.Y is >=0 and <=1) timerOptions=options;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException)
        {
            Notify("Small timer","Using default display settings.");
        }
    }

    void ChangeTimer(TimerOptions next)
    {
        if (next==timerOptions) return;
        if (!preview)
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(TimerOptionsFile+".tmp",Json.Write(next));
            File.Move(TimerOptionsFile+".tmp",TimerOptionsFile,true);
        }
        bool resize=next.Size!=timerOptions.Size;
        timerOptions=next;
        if (mini==null) return;
        mini.Topmost=next.Pin;
        mini.Opacity=next.Opacity/100d;
        if (resize)
        {
            mini.Content=TimerFace();
            UpdateMini();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,()=>PlaceTimer(false));
        }
    }

    FrameworkElement TimerOptionsEditor()
    {
        var sizes=Combo(Enum.GetValues<TimerSize>().Select(s=>new {Name=s.ToString()}),
            "Name","Timer size",(int)timerOptions.Size);
        sizes.SelectionChanged+=(_,_)=>Safe(()=>ChangeTimer(timerOptions with {Size=(TimerSize)sizes.SelectedIndex}));
        var pin=new CheckBox {Content="Always on top",IsChecked=timerOptions.Pin,VerticalAlignment=VerticalAlignment.Center};
        pin.Click+=(_,_)=>Safe(()=>ChangeTimer(timerOptions with {Pin=pin.IsChecked==true}));
        var opacity=new Slider {Minimum=40,Maximum=100,TickFrequency=5,IsSnapToTickEnabled=true,
            Value=timerOptions.Opacity,VerticalAlignment=VerticalAlignment.Center,MinWidth=110};
        AutomationProperties.SetName(opacity,"Timer opacity");
        var value=Label($"{timerOptions.Opacity}%",13,"Muted",true);
        value.Width=42;
        opacity.ValueChanged+=(_,_)=>Safe(()=>
        {
            value.Text=$"{opacity.Value:0}%";
            ChangeTimer(timerOptions with {Opacity=(int)opacity.Value});
        });
        var grid=new System.Windows.Controls.Primitives.UniformGrid { Columns=2 };
        grid.Children.Add(Space(Field("Small timer size",sizes),right:15));
        grid.Children.Add(Field("Opacity",Pair(opacity,Space(value,left:10))));
        var reset=Button("Reset position",()=>ChangeTimer(timerOptions with {Display=null,X=1,Y=0}));
        reset.ToolTip="Start at the top right of the primary display.";
        return Stack(grid,Pair(pin,reset));
    }

    ContextMenu TimerMenu()
    {
        var menu=new ContextMenu();
        void Item(string text, Action action, bool selected=false)
        {
            var item=new MenuItem {Header=text,IsChecked=selected};
            item.Click+=(_,_)=>Safe(action);
            menu.Items.Add(item);
        }
        foreach (var size in Enum.GetValues<TimerSize>())
            Item(size.ToString(),()=>ChangeTimer(timerOptions with {Size=size}),timerOptions.Size==size);
        menu.Items.Add(new Separator());
        Item("Always on top",()=>ChangeTimer(timerOptions with {Pin=!timerOptions.Pin}),timerOptions.Pin);
        var opacity = new MenuItem {Header=$"Opacity · {timerOptions.Opacity}%"};
        foreach (var percent in new[]{40,55,70,85,100})
        {
            var choice=new MenuItem {Header=percent+"%",IsChecked=percent==timerOptions.Opacity};
            choice.Click+=(_,_)=>Safe(()=>ChangeTimer(timerOptions with {Opacity=percent}));
            opacity.Items.Add(choice);
        }
        menu.Items.Add(opacity);
        menu.Items.Add(new Separator());
        Item("Open UltraFocus",Reveal);
        Item("Minimize to taskbar",()=>{SaveTimerPreference(false);SyncTimerWindow();});
        return menu;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint hwnd,out NativeRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);

    // Use work-area pixels on the destination monitor. Relative positions survive resolution changes.
    static int TimerOffset(int current,int available,int snap)
    {
        if (current<=snap) return 0;
        if (current>=available-snap) return available;
        return current;
    }

    void PlaceTimer(bool fromDrag)
    {
        if (mini is not { IsVisible:true } window) return;
        var handle=new WindowInteropHelper(window).Handle;
        if (!GetWindowRect(handle,out var bounds)) return;
        var screen=fromDrag ? Forms.Screen.FromHandle(handle) :
            Forms.Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==timerOptions.Display) ??
            Forms.Screen.PrimaryScreen ?? Forms.Screen.FromHandle(handle);
        var area=screen.WorkingArea;
        double scale=VisualTreeHelper.GetDpi(window).DpiScaleX;
        int inset=(int)Math.Round(10*scale);
        int maxX=Math.Max(0, area.Width-(bounds.Right-bounds.Left)-2*inset);
        int maxY=Math.Max(0, area.Height-(bounds.Bottom-bounds.Top)-2*inset);
        int x=fromDrag ? TimerOffset(bounds.Left-area.Left-inset,maxX,2*inset) : (int)Math.Round(timerOptions.X*maxX);
        int y=fromDrag ? TimerOffset(bounds.Top-area.Top-inset,maxY,2*inset) : (int)Math.Round(timerOptions.Y*maxY);
        // SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE
        SetWindowPos(handle,0,area.Left+inset+x,area.Top+inset+y,0,0,0x15);
        if (fromDrag)
            Safe(()=>ChangeTimer(timerOptions with {Display=screen.DeviceName,X=x/(double)Math.Max(1,maxX),Y=y/(double)Math.Max(1,maxY)}));
    }
}
