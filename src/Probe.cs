using System.Diagnostics;
namespace AYai;

internal enum AuthState { Skipped, Failed, Missing, Login, Chat, Api, External, TimedOut }
internal sealed record Account(AuthState Kind=AuthState.Skipped,string[]? Visible=null,bool? Exhausted=null)
{
    internal string Description=> Kind switch {
        AuthState.Failed=>"独立检查未取得账户状态",
        AuthState.TimedOut=>"独立检查超时 · 未核实登录状态",
        AuthState.Missing=>"未找到桌面端自带的本地服务",
        AuthState.Login=>"服务有响应，需要在官方应用登录",
        AuthState.Chat=>"本地服务有响应 · ChatGPT 登录态",
        AuthState.Api=>"本地服务有响应 · API Key 模式",
        AuthState.External=>"服务有响应 · 由其他提供商管理",
        _=>"未运行独立的本地服务探针"
    };
}

internal static class Probe
{
    internal static AuthState Auth(JsonElement r)
    {
        if(!r.TryGetProperty("account",out var a))return AuthState.Failed;
        if(a.ValueKind==JsonValueKind.Null)
            return r.TryGetProperty("requiresOpenaiAuth",out var v)?(v.GetBoolean()?AuthState.Login:AuthState.External):AuthState.Failed;
        if (!a.TryGetProperty("type",out var type))return AuthState.Failed;
        return type.GetString() switch {"chatgpt"=>AuthState.Chat,"apiKey"=>AuthState.Api,_=>AuthState.External};
    }
    internal static string[] Models(JsonElement r)=>r.GetProperty("data").EnumerateArray()
        .Where(m=>!m.TryGetProperty("hidden",out var h)||h.ValueKind!=JsonValueKind.True)
        .Select(m=>m.TryGetProperty("model",out var model)?model.GetString()??"": "")
        .Where(m=>Regex.IsMatch(m,@"^gpt-[0-9]{1,2}(\.[0-9]{1,2})?(-(astra|sol|luna|mini|nano|codex|pro|work|max|spark))*$"))
        .Distinct().Take(30).ToArray();
    internal static bool? Limits(JsonElement r)
    {
        if(!r.TryGetProperty("rateLimits",out var limits)||limits.ValueKind!=JsonValueKind.Object)return null;
        bool? exhausted=null;
        foreach(string name in new[]{"primary","secondary"})
            if(limits.TryGetProperty(name,out var b)&&b.ValueKind==JsonValueKind.Object &&
               b.TryGetProperty("usedPercent",out var p)&&p.TryGetDouble(out var n)) {
                if(n>=100)return true;
                exhausted=false;
            }
        return exhausted;
    }
    // The official desktop package hosts a separate diagnostic process. Never use arbitrary PATH executables.
    internal static async Task<Account> Run(Package app)
    {
        if(!app.Installed||!File.Exists(app.Bundled))return new(AuthState.Missing);
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(17));
        using var proc=new Process{StartInfo=new ProcessStartInfo(app.Bundled) {
            Arguments="app-server --listen stdio://",WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.System),
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8
        }};
        var state=AuthState.Failed;string[]? models=null;bool? limit=null;
        try {
            if(!proc.Start())return new(AuthState.Failed);
            _=proc.StandardError.BaseStream.CopyToAsync(Stream.Null,deadline.Token);
            async Task Write(object data) {
                await proc.StandardInput.WriteLineAsync(JsonSerializer.Serialize(data).AsMemory(),deadline.Token);
                await proc.StandardInput.FlushAsync(deadline.Token);
            }
            async Task<JsonElement> Read(int id) {
                for(int i=0;i<100;i++) {
                    string? line=await proc.StandardOutput.ReadLineAsync(deadline.Token);
                    if(line==null||line.Length>2097152)throw new InvalidDataException();
                    using var doc=JsonDocument.Parse(line);
                    var v=doc.RootElement;
                    if(!v.TryGetProperty("id",out var key)||key.ValueKind!=JsonValueKind.Number||key.GetInt32()!=id||v.TryGetProperty("method",out _))continue;
                    return v.TryGetProperty("result",out var result)?result.Clone():default;
                }
                throw new InvalidDataException();
            }
            await Write(new {id=1,method="initialize",@params=new {clientInfo=new {name="ayai-rescue",title="AYai Rescue",version="0.2.0"}}});
            if((await Read(1)).ValueKind!=JsonValueKind.Object)return new(AuthState.Failed);
            await Write(new {method="initialized"});
            await Write(new {id=2,method="account/read",@params=new {refreshToken=false}});
            state=Auth(await Read(2));
            if(state is AuthState.Chat or AuthState.Api){
                await Write(new {id=3,method="model/list",@params=new {limit=100,includeHidden=false}});
                var list=await Read(3);
                if(list.ValueKind==JsonValueKind.Object)models=Models(list);
            }
            if(state==AuthState.Chat) {
                await Write(new {id=4,method="account/rateLimits/read"});
                var rates=await Read(4);
                if(rates.ValueKind==JsonValueKind.Object)limit=Limits(rates);
            }
        } catch { /* RPC and stderr may contain private information; do not display or save them. */ }
        finally {
            try { proc.StandardInput.Close(); if(!proc.WaitForExit(1400))proc.Kill(); }catch{}
        }
        // An optional model/limits lookup timing out must not erase a successful account/read.
        if(state==AuthState.Failed && deadline.IsCancellationRequested)state=AuthState.TimedOut;
        return new(state,models,limit);
    }
}
