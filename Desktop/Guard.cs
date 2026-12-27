using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace UltraFocus;

internal sealed class Guard : IDisposable
{
    delegate void EventProc(nint hook, uint type, nint hwnd, int obj, int child, uint thread, uint ms);
    delegate bool WindowProc(nint hwnd, nint param);
    [DllImport("user32")] static extern nint SetWinEventHook(uint min, uint max, nint module, EventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32")] static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32")] static extern bool EnumWindows(WindowProc callback, nint param);
    [DllImport("user32")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] static extern bool ShowWindowAsync(nint hwnd, int show);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetClassName(nint hwnd, StringBuilder name, int max);
    [DllImport("kernel32", CharSet=CharSet.Unicode)] static extern int GetPackageFamilyName(nint process, ref uint len, StringBuilder name);
    [DllImport("kernel32")] static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32")] static extern bool CloseHandle(nint handle);
    [DllImport("kernel32", CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder path, ref int size);
    static readonly string[] Essentials = ["shellexperiencehost.exe","startmenuexperiencehost.exe","searchhost.exe",
        "textinputhost.exe","lockapp.exe","taskmgr.exe","narrator.exe","magnify.exe","osk.exe","consent.exe",
        "securityhealthsystray.exe","sihost.exe","ctfmon.exe","applicationframehost.exe","shellhost.exe"];
    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
    readonly EventProc callback;
    readonly nint hook;
    Protection? active;
    string[] connected = [];

    public Guard(Dispatcher dispatcher)
    {
        callback = (_, _, handle, _, _, _, _) =>
        {
            if (active != null) dispatcher.BeginInvoke(() => Inspect(handle));
        };
        hook = SetWinEventHook(3, 3, 0, callback, 0, 0, 2);
    }

    public static AppRule? Identify(int pid)
    {
        var process = OpenProcess(0x1000, false, pid);
        if (process == 0) return null;
        try
        {
            int size = 32768;
            var path = new StringBuilder(size);
            if (!QueryFullProcessImageName(process, 0, path, ref size)) return null;
            uint length = 256;
            var family = new StringBuilder((int)length);
            bool packaged = GetPackageFamilyName(process, ref length, family) == 0;
            return new(Path.GetFileNameWithoutExtension(path.ToString()), packaged ? family.ToString() : path.ToString(), packaged);
        }
        finally { CloseHandle(process); }
    }

    public void Update(Protection? session, string[] browsers)
    {
        active = session;
        connected = browsers;
        if (session != null) EnumWindows((hwnd, _) => { Inspect(hwnd); return true; }, 0);
    }

    void Inspect(nint hwnd)
    {
        if (active == null || active.End <= DateTimeOffset.UtcNow || !IsWindowVisible(hwnd) || IsIconic(hwnd)) return;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == Environment.ProcessId || pid <= 4) return;
        var name = new StringBuilder(256);
        GetClassName(hwnd, name, 256);
        var cls = name.ToString();
        if (cls is "#32768" or "tooltips_class32" or "IME" or "MSCTFIME UI") return;
        var app = Identify(pid);
        if (app == null) return;
        var exe = app.Name.ToLowerInvariant() + ".exe";
        if (app.Identity.StartsWith(Windows, StringComparison.OrdinalIgnoreCase) || app.Packaged && app.Identity.EndsWith("_cw5n1h2txyewy"))
        {
            if (Essentials.Contains(exe)) return;
            if (exe == "explorer.exe" && cls != "CabinetWClass") return;
        }
        bool allowed = active.Profile.Apps.Any(a => a.Identity.Equals(app.Identity, StringComparison.OrdinalIgnoreCase));
        if (exe == "chrome.exe") allowed &= connected.Contains("chrome");
        if (exe == "msedge.exe") allowed &= connected.Contains("edge");
        if (!allowed) ShowWindowAsync(hwnd, 6);
    }

    public void Dispose() { if (hook != 0) UnhookWinEvent(hook); }
}
