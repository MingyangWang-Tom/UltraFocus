using UltraFocus.Core;

using var input = Console.OpenStandardInput();
using var output = Console.OpenStandardOutput();
try
{
    while (true)
    {
        var request = Json.Read<Request>(await Pipe.Read(input, default));
        if (request.Action is not ("web" or "ask" or "allow")) return 1;
        Reply reply;
        try { reply = await Pipe.Send(request, 1800); }
        catch { reply = new(Error: "Open UltraFocus to reconnect."); }
        await Pipe.Write(output, Json.Write(reply), default);
    }
}
catch (EndOfStreamException) { }
return 0;
