using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace UltraFocus;

public partial class Shell
{
    readonly Dictionary<string,ImageSource> localIcons = new(StringComparer.OrdinalIgnoreCase);
    static readonly HttpClient iconsClient = new(new HttpClientHandler
    {
        AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
    }) { Timeout=TimeSpan.FromSeconds(5), MaxResponseContentBufferSize=256*1024 };

    [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory
    {
        [PreserveSig] int GetImage(System.Drawing.Size size,uint flags,out nint bitmap);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string name,nint context,ref Guid id,out IShellItemImageFactory item);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint obj);

    static BitmapSource? ExtractAppImage(AppRule app)
    {
        string source=app.Identity;
        if (app.Packaged)
        {
            var id=app.AppId ?? app.Identity+"!App";
            if (!id.StartsWith(app.Identity+"!",StringComparison.OrdinalIgnoreCase) ||
                id.IndexOfAny(['\\','/',':'])>=0) return null;
            source=@"shell:AppsFolder\"+id;
        }
        else if (!Path.IsPathFullyQualified(source) || source.StartsWith(@"\\") ||
            !source.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ||
            new DriveInfo(Path.GetPathRoot(source)!).DriveType!=DriveType.Fixed || !File.Exists(source)) return null;
        var iid=typeof(IShellItemImageFactory).GUID;
        if (SHCreateItemFromParsingName(source,0,ref iid,out var factory)!=0) return null;
        try
        {
            if (factory.GetImage(new System.Drawing.Size(32,32),4,out var bitmap)!=0 || bitmap==0) return null;
            try
            {
                var icon=Imaging.CreateBitmapSourceFromHBitmap(bitmap,0,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                icon.Freeze();
                return icon;
            }
            finally { DeleteObject(bitmap); }
        }
        finally { Marshal.ReleaseComObject(factory); }
    }

    Border AppImage(AppRule app,int size)
    {
        var box=new Border {Width=size,Height=size,ToolTip=app.Name,Child=Center(Icon("\uECAA","Muted",size-3))};
        void Set(ImageSource image)=>box.Child=new Image { Source=image, Width=size,Height=size };
        if(localIcons.TryGetValue(app.Identity,out var icon)) Set(icon);
        else if(preview)
        {
            if(ExtractAppImage(app) is { } sample) Set(sample);
        }
        else box.Loaded+=async (_,_) =>
        {
            try
            {
                if (!localIcons.TryGetValue(app.Identity,out var source))
                {
                    source=await Task.Run(()=>ExtractAppImage(app));
                    if (source==null) return;
                    localIcons[app.Identity]=source;
                }
                Set(source);
            }
            catch(Exception ex) when (ex is IOException or COMException or UnauthorizedAccessException or
                NotSupportedException or ArgumentException or InvalidOperationException) { /* Use the app glyph. */ }
        };
        return box;
    }

    Border SiteImage(Site site)
    {
        var icon=new Border {Width=22,Height=22,Background=B("Tint"),CornerRadius=new CornerRadius(6),ToolTip=site.Host};
        icon.Child=localIcons.TryGetValue(site.Host,out var image) ? new Image {Source=image} :
            Center(Label(site.Host[..1].ToUpperInvariant(),12,"Accent",true));
        return icon;
    }

    // Only a deliberate click in the editor may contact the selected site.
    async Task FetchSiteIcon(Site site,Action redraw)
    {
        if (preview || MessageBox.Show(this,$"Contact {site.Host} over HTTPS to load its icon? This only lasts until UltraFocus closes.",
            "Load website icon",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
        try
        {
            var uri=new UriBuilder(Uri.UriSchemeHttps,site.Host,443,"/favicon.ico").Uri;
            var bytes=await iconsClient.GetByteArrayAsync(uri);
            using var input=new MemoryStream(bytes);
            var decoder=BitmapDecoder.Create(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
            var frame=decoder.Frames.OrderBy(f=>Math.Abs(32-f.PixelWidth)).First();
            frame.Freeze();
            localIcons[site.Host]=frame;
            if (page=="Profiles") redraw();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or
            NotSupportedException or ArgumentException or InvalidOperationException or FormatException or COMException)
        { if(page=="Profiles") Notice("Couldn't load that icon. The website is still on your list."); }
    }
}
