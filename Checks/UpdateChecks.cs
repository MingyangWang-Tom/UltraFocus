using UltraFocus.Core;
using System.Security.Cryptography;
using System.Net;

static class UpdateChecks
{
    sealed class Stub(HttpStatusCode status,string json,string endpoint=Release.Latest) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            if (request.RequestUri?.AbsoluteUri!=endpoint) throw new Exception("Unexpected release endpoint");
            return Task.FromResult(new HttpResponseMessage(status){Content=new StringContent(json)});
        }
    }

    public static async Task Run(Action<bool,string> check)
    {
        var installed=new Version(1,0,0);
        byte[] payload=[1,2,3,4,5];
        var hash=Convert.ToHexString(SHA256.HashData(payload));
        var json=Json.Write(new {tag_name="v1.1.0",draft=false,prerelease=false,assets=new[]{
            new {name="UltraFocus-Setup-1.1.0.exe",size=payload.Length,digest="sha256:"+hash,
                browser_download_url=$"https://github.com/{Release.Repo}/releases/download/v1.1.0/UltraFocus-Setup-1.1.0.exe"}
        }});
        using var empty=new HttpClient(new Stub(HttpStatusCode.NotFound,""));
        check(await Release.Check(empty,installed,default)==null,"empty GitHub release feed");
        using var latest=new HttpClient(new Stub(HttpStatusCode.OK,json));
        var update=await Release.Check(latest,installed,default) ?? throw new Exception("Missing release");
        check(update.Version==new Version(1,1,0) && update.Size==payload.Length,"new stable Windows release");
        var test=json.Replace("\"prerelease\":false","\"prerelease\":true").Replace("1.1.0","1.2.0-test");
        var malformed=test.Replace("1.2.0","1.3.0").Replace("github.com","example.org");
        var draft=test.Replace("1.2.0","1.4.0").Replace("\"draft\":false","\"draft\":true");
        string Feed(params string[] rows)=>"["+string.Join(",",rows)+"]";
        using var previews=new HttpClient(new Stub(HttpStatusCode.OK,Feed(malformed,draft,test,json),Release.Testing));
        var preview=await Release.Check(previews,installed,default,true) ?? throw new Exception("Missing test update");
        check(preview.IsTest && preview.Version==new Version(1,2,0) &&
            preview.Page==$"https://github.com/{Release.Repo}/releases/tag/v1.2.0-test",
            "testing feed selects the newest compatible prerelease and its exact page");
        check(!preview.AllowsInstall(true) && !preview.AllowsInstall(false) && !update.AllowsInstall(true) &&
            update.AllowsInstall(false),"only stable clients can install stable updates in-app");
        check(Release.Parse(test,installed)==null,"stable channel ignores test releases");
        check(Release.Parse(Feed(test),new Version(1,2,0),true)==null,"skip the installed test version");
        check(Release.Parse(Feed(),installed,true)==null,"empty testing feed");
        var promoted=json.Replace("1.1.0","1.2.0");
        check(Release.Parse(Feed(test,promoted),installed,true)?.IsTest==false &&
            Release.Parse(Feed(promoted,test),new Version(1,2,0),true)?.IsTest==false,
            "prefer stable promotion of a test version regardless of order");
        check(Release.Parse(Feed(draft,test.Replace("-test","-beta"),test.Replace("1.2.0","0.9.9")),installed,true)==null,
            "ignore testing drafts, unrelated previews and old versions");
        bool invalid=false;
        try { Release.Parse(Feed(malformed),installed,true); }
        catch(InvalidDataException) { invalid=true; }
        check(invalid,"reject testing asset outside the official release path");
        check(Release.Parse(json,new(1,1,0))==null && Release.Parse(json,new(2,0,0))==null,"ignore same and older versions");
        check(Release.Parse(json.Replace("false","true"),installed)==null &&
            Release.Parse(json.Replace("v1.1.0","v1.1.0-beta"),installed)==null,"skip drafts and previews");
        foreach(var (from,to) in new[]{("github.com","example.org"),("sha256:","invalid:"),("1.1.0.exe","1.2.0.exe")})
        {
            try { Release.Parse(json.Replace(from,to),installed); throw new Exception("Unsafe asset accepted"); }
            catch(InvalidDataException) { check(true,"reject mismatched asset "+to); }
        }
        using var target=new MemoryStream();
        await update.CopyVerified(new MemoryStream(payload),target,default);
        check(target.ToArray().SequenceEqual(payload),"complete update matches GitHub digest");
        foreach(byte[] bad in new byte[][] { [1,2,3], [1,2,3,4,0], [1,2,3,4,5,6] })
        {
            try { await update.CopyVerified(new MemoryStream(bad),Stream.Null,default); throw new Exception("Bad update accepted"); }
            catch(InvalidDataException) { check(true,"reject corrupt update with length "+bad.Length); }
        }

        var now=DateTimeOffset.Parse("2026-01-06T08:55Z");
        var state=new State();
        var p=state.Profiles[0];
        bool Idle() => Release.CanInstall(state,now,TimeZoneInfo.Utc);
        check(Idle(),"idle installation window");
        state.Schedules.Add(new(Guid.NewGuid(),p.Id,new(2026,1,6),new(9,0),0,45));
        check(!Idle(),"defer when a schedule is imminent");
        state.Schedules.Clear();
        state.Active=new(Guid.NewGuid(),p,now,now.AddMinutes(55),"",[],null,2,5);
        check(!Idle(),"skip update handoff if focus starts during download");
        state.Active=state.Active with {PhaseIndex=1};
        check(!Idle(),"defer through scheduled breaks");
    }
}
