using AYai;
using System.IO;
using System.Text;

internal static partial class Program
{
    static partial void TestConfig()
    {
        using var t = new Temp();
        var path = Path.Combine(t.Root,"config.toml");
        var original = "\uFEFF# 保留\r\nmodel_provider = \"custom\" # abc\r\nmodel = 'other'\r\nmodel_reasoning_effort = \"low\"\r\n[model_providers.custom]\r\nbase_url = 'https://example.test/v1'\r\n[mcp_servers.x]\r\ncommand = 'ok'";
        File.WriteAllBytes(path,Encoding.UTF8.GetBytes(original));
        var c = Settings.Inspect(path);
        Check(c.Change != null && c.Custom, "custom provider detected");
        Check(!c.Change!.Extra.Contains("example.test"),"rollback metadata has no config body");
        Settings.Edit(path,c.Change,false);
        var text = File.ReadAllText(path);
        Check(text.Contains("# AYai: model_provider") && text.Contains("# AYai: model =") && text.Contains("[mcp_servers.x]\r\ncommand = 'ok'"),"disable only top-level route and paired model");
        Check(!Settings.Inspect(path).Custom,"reparse modified TOML");
        Settings.Edit(path,c.Change,true);
        Check(Encoding.UTF8.GetString(File.ReadAllBytes(path))==original,"lossless undo with BOM, CRLF, comments");
        foreach (var safe in new[]{"model_provider = 'openai'","[profile.x]\nmodel_provider = 'custom'", "x = '''\nmodel_provider = 'custom'\n'''","model_provider = [","model_provider = 'custom'\nprofile = 'p'"}){
            File.WriteAllText(path,safe); Check(Settings.Inspect(path).Change==null,"protect native, profile, multiline or broken TOML");
        }
        File.WriteAllText(path,"openai_base_url = 'https://proxy.example.test/v1'");
        var edit = Settings.Inspect(path).Change;
        Check(edit!=null,"custom root endpoint detected");
        File.AppendAllText(path,"\n# new");
        try {Settings.Edit(path,edit!,false); throw new Exception("stale write");}catch(InvalidOperationException){Check(true,"drift blocked");}
    }
    internal sealed class Temp: IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("AYai-tests-").FullName;
        public void Dispose() {
            if(Path.GetDirectoryName(Root)!.TrimEnd('\\').Equals(Path.GetTempPath().TrimEnd('\\'),StringComparison.OrdinalIgnoreCase) && Path.GetFileName(Root).StartsWith("AYai-tests-"))
                Directory.Delete(Root,true);
        }
    }
}
