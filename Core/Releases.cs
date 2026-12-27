using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace UltraFocus.Core;

public sealed record Release(Version Version,Uri Download,long Size,string Digest,bool IsTest=false)
{
    public const string Repo="MingyangWang-Tom/UltraFocus";
    public const string Latest="https://api.github.com/repos/"+Repo+"/releases/latest";
    public const string Testing="https://api.github.com/repos/"+Repo+"/releases?per_page=100";
    public string Tag => $"v{Version}"+(IsTest?"-test":"");
    public string Page => $"https://github.com/{Repo}/releases/tag/{Tag}";
    public bool AllowsInstall(bool testing) => !testing && !IsTest;

    public static Release? Parse(string json,Version installed,bool testing=false)
    {
        using var doc=JsonDocument.Parse(json);
        var root=doc.RootElement;
        if (!testing) return Candidate(root,installed,false);
        Release? best=null;
        bool incomplete=false;
        foreach(var item in root.EnumerateArray())
        {
            // The list includes unrelated previews and may contain partially uploaded releases.
            try
            {
                var next=Candidate(item,installed,true);
                if(next!=null && (best==null || next.Version>best.Version ||
                    next.Version==best.Version && best.IsTest && !next.IsTest)) best=next;
            }
            catch(Exception ex) when(ex is InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException)
            { incomplete=true; }
        }
        if(best==null && incomplete) throw new InvalidDataException("No usable installer in the release feed.");
        return best;
    }

    static Release? Candidate(JsonElement root,Version installed,bool testing)
    {
        if (root.GetProperty("draft").GetBoolean()) return null;
        bool preview=root.GetProperty("prerelease").GetBoolean();
        if(preview && !testing) return null;
        string tag=root.GetProperty("tag_name").GetString() ?? "";
        string suffix=preview?"-test":"";
        if (!tag.StartsWith('v') || !tag.EndsWith(suffix,StringComparison.Ordinal) || tag.Length<=1+suffix.Length ||
            !Version.TryParse(tag.AsSpan(1,tag.Length-1-suffix.Length),out var v) ||
            v.Build<0 || v.Revision!=-1 || tag!="v"+v+suffix || v<installed ||
            (v==installed && (!testing || preview))) return null;
        var name=$"UltraFocus-Setup-{v}{suffix}.exe";
        var url=$"https://github.com/{Repo}/releases/download/{tag}/{name}";
        foreach(var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString()!=name ||
                asset.GetProperty("browser_download_url").GetString()!=url) continue;
            long bytes=asset.GetProperty("size").GetInt64();
            string hash=asset.GetProperty("digest").GetString() ?? "";
            if(bytes is >0 and <=314572800 && hash.Length==71 && hash.StartsWith("sha256:",StringComparison.Ordinal) &&
                hash[7..].All(Uri.IsHexDigit)) return new(v,new Uri(url),bytes,hash[7..],preview);
        }
        throw new InvalidDataException("This release has no verified Windows installer.");
    }

    public static async Task<Release?> Check(HttpClient client,Version installed,CancellationToken token,bool testing=false)
    {
        using var result=await client.GetAsync(testing?Testing:Latest,token);
        if (!testing && result.StatusCode==HttpStatusCode.NotFound) return null;
        result.EnsureSuccessStatusCode();
        return Parse(await result.Content.ReadAsStringAsync(token),installed,testing);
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
