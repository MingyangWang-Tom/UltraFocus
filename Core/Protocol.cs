using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace UltraFocus.Core;

public record Request(string Action, Guid Id = default, int Minutes = 0, Profile? Profile = null,
    Schedule? Schedule = null, string? Text = null, Enforcement Mode = default,
    string? Browser = null, Guid? Applied = null, int Version = 1, int Rounds = 1, int BreakMinutes = 0,
    string? Intention = null);
public record WebState(Guid? Id, DateTimeOffset? End, List<Site> Sites, List<string> Passes, int Wait = 0);
public record Reply(State? Data = null, string? Error = null, WebState? Web = null,
    string[]? Connected = null, bool PolicyAvailable = false);

public static class Pipe
{
    public static string User => WindowsIdentity.GetCurrent().User!.Value;
    internal static string Prefix = "UltraFocus.v1.";
    public static string Name(string user) => Prefix + user;
    public static async Task<Reply> Send(Request request, int timeout = 3000)
    {
        using var stop = new CancellationTokenSource(timeout);
        using var pipe = new NamedPipeClientStream(".", Name(User), PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        await pipe.ConnectAsync(stop.Token);
        await Write(pipe, Json.Write(request), stop.Token);
        return Json.Read<Reply>(await Read(pipe, stop.Token));
    }

    // Chromium native messaging and local IPC use the same length-prefixed UTF-8 framing.
    public static async Task<string> Read(Stream stream, CancellationToken token)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, token);
        int length = BitConverter.ToInt32(header);
        if (length is < 1 or > 1048576) throw new InvalidDataException("Invalid message size.");
        byte[] bytes = new byte[length];
        await stream.ReadExactlyAsync(bytes, token);
        return Encoding.UTF8.GetString(bytes);
    }

    public static async Task Write(Stream stream, string body, CancellationToken token)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(body);
        await stream.WriteAsync(BitConverter.GetBytes(bytes.Length), token);
        await stream.WriteAsync(bytes, token);
        await stream.FlushAsync(token);
    }
}
