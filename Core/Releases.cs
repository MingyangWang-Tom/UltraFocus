using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace UltraFocus.Core;

public sealed record Release(Version Version,Uri Download,long Size,string Digest)
{
    public const string Repo="MingyangWang-Tom/UltraFocus";
    public const string Latest="https://api.github.com/repos/"+Repo+"/releases/latest";
    public string Page => $"https://github.com/{Repo}/releases/tag/v{Version}";

    public static Release? Parse(string json,Version installed)
    {
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean()) return null;
        string tag=root.GetProperty("tag_name").GetString() ?? "";
        if (!tag.StartsWith('v') || !Version.TryParse(tag.AsSpan(1),out var v) ||
            v.Build<0 || v.Revision!=-1 || tag!="v"+v || v<=installed) return null;
        var name=$"UltraFocus-Setup-{v}.exe";
        var url=$"https://github.com/{Repo}/releases/download/{tag}/{name}";
        foreach(var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString()!=name ||
                asset.GetProperty("browser_download_url").GetString()!=url) continue;
            long bytes=asset.GetProperty("size").GetInt64();
            string hash=asset.GetProperty("digest").GetString() ?? "";
            if(bytes is >0 and <=314572800 && hash.Length==71 && hash.StartsWith("sha256:",StringComparison.Ordinal) &&
                hash[7..].All(Uri.IsHexDigit)) return new(v,new Uri(url),bytes,hash[7..]);
        }
        throw new InvalidDataException("This release has no verified Windows installer.");
    }

    public static async Task<Release?> Check(HttpClient client,Version installed,CancellationToken token)
    {
        using var result=await client.GetAsync(Latest,token);
        if (result.StatusCode==HttpStatusCode.NotFound) return null;
        result.EnsureSuccessStatusCode();
        return Parse(await result.Content.ReadAsStringAsync(token),installed);
    }

    public static bool CanInstall(State data,DateTimeOffset now,TimeZoneInfo zone) =>
        data.Active==null && !data.Upcoming(now,zone).Any(slot=>slot.Start<=now.AddMinutes(5));

    public async Task CopyVerified(Stream source,Stream target,CancellationToken token)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer=new byte[81920];
        long length=0;
        int read;
        while ((read=await source.ReadAsync(buffer,token))>0)
        {
            length+=read;
            if(length>Size) throw new InvalidDataException("Unexpected installer length.");
            hash.AppendData(buffer,0,read);
            await target.WriteAsync(buffer.AsMemory(0,read),token);
        }
        if(length!=Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(Digest,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installer failed integrity checks.");
    }
}
