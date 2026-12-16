using AYai;
using System.IO;
using System.Text.Json;
internal static partial class Program
{
    static JsonElement Json(string json)=>JsonDocument.Parse(json).RootElement;
    static partial void TestAdapters()
    {
        Check(Probe.Auth(Json("""{"account":null,"requiresOpenaiAuth":true}"""))==AuthState.Login,"login needed not a crash");
        Check(Probe.Auth(Json("""{"account":null,"requiresOpenaiAuth":false}"""))==AuthState.External,"managed provider without OpenAI auth");
        Check(Probe.Auth(Json("""{"account":{"type":"chatgpt","email":"redacted@invalid.test"}}"""))==AuthState.Chat,"only account kind consumed");
        Check(Probe.Auth(Json("{}"))==AuthState.Failed,"unknown auth response stays inconclusive");
        var models=Probe.Models(Json("""{"data":[{"model":"gpt-6.3-astra"},{"model":"gpt-6.2-sol","hidden":true},{"model":"any-private-string"},{"model":"gpt-6.3-astra"}]}"""));
        Check(models.SequenceEqual(new[]{"gpt-6.3-astra"}),"ignore hidden and custom model names");
        Check(Probe.Limits(Json("""{"rateLimits":{"primary":{"usedPercent":100}}}"""))==true,"quota exhausted");
        Check(Probe.Limits(Json("""{"rateLimits":{"secondary":{"usedPercent":25}}}"""))==false,"quota bucket available");
        Check(Probe.Limits(Json("{}"))==null,"no fake quota verdict");
        Check(Network.Service(Json("""{"status":{"indicator":"none"},"page":{"name":"OpenAI"},"components":[{"name":"Codex in ChatGPT Desktop","status":"major_outage"}]}""")).Issue,"per-component issue overrides summary");
        Check(Network.Service(Json("""{"status":{"indicator":"none"},"page":{"name":"OpenAI"},"components":[]}""")).Known,"known aggregate");
        Check(!Network.Service(Json("{}")).Known,"invalid status not green");
        var live=Package.Inspect().GetAwaiter().GetResult();
        Console.WriteLine("Local read-only check: "+(live.Error?"package query unavailable":live.Installed?$"{live.Root} {live.Version}, ready={live.Ready}, running={live.Running}":"not installed"));
        try { var info=Internet.Read();Console.WriteLine("WinINet read-only: success / manual="+info.Enabled+" / PAC="+info.HasPac); } catch{Console.WriteLine("WinINet read-only: unavailable");}
    }
}
