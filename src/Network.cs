using System.Net;
using System.Net.WebSockets;
using System.Net.Http.Headers;
namespace AYai;

internal sealed record PublicStatus(bool Known=false,bool Issue=false,bool Related=false,string? Stamp=null)
{
    public string Text => !Known?"未取得官方状态，请稍后重试": Related?"官方列出了登录或 Codex 异常":
        Issue?"部分服务有异常，请查看公告":"公告未列出异常，不代表模型有余量";
}
internal sealed record LinkResult(int Chat,int Auth,bool Socket,bool Dns)
{
    internal bool Good => Accept(Chat) && Accept(Auth);
    // Good is intentionally strict: used by the write preflight and rollback verification.
    // Anonymous probes have no authenticated conversation, so a missed response is not an outage.
    internal bool ProxyChallenge => Chat==407 || Auth==407;
    internal bool AnyResponse => Chat>0 || Auth>0 || Socket;
    internal TunnelEvidence Tunnel {get;init;}
    internal string ChatNote {get;init;}="";
    internal string AuthNote {get;init;}="";
    internal static bool Accept(int code)=>code>=200 && code<400;
    internal static string Code(int code)=>code==0?"未获响应":code.ToString();
    internal string Text => $"聊天首页 {Code(Chat)}  ·  登录页 {Code(Auth)}";
    internal string Details => $"DNS：{(Dns?"已解析":"未确认")}。匿名 WebSocket：{(Socket?"已握手":"未确认")}。"
        +(Chat==0&&ChatNote!=""?"聊天首页："+ChatNote+"。":"")+(Auth==0&&AuthNote!=""?"登录页："+AuthNote+"。":"");
}
internal static class Network
{
    private static IWebProxy? Route(int? port) => port switch {
        >0=>new WebProxy($"http://127.0.0.1:{port}"),
        0=>null,
        _=>HttpClient.DefaultProxy
    };
    private static HttpClient Client(int? port)
    {
        var handler=new SocketsHttpHandler {
            UseCookies=false, AllowAutoRedirect=false, ConnectTimeout=TimeSpan.FromSeconds(7),
            UseProxy=port!=0,Proxy=Route(port),MaxResponseHeadersLength=64,MaxResponseDrainSize=0
        };
        var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=262144};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("AYai-Codex-Rescue/0.2.0");
        return http;
    }
    internal static async Task<(int Chat,int Login)> Pair(int port)
    {
        if(port is <1 or >65535)return (0,0);
        using var ct=new CancellationTokenSource(TimeSpan.FromSeconds(9));
        using var client=Client(port);
        var a=Check(client,"https://chatgpt.com/",ct.Token);
        var b=Check(client,"https://auth.openai.com/",ct.Token);
        await Task.WhenAll(a,b);
        return ((await a).Code,(await b).Code);
    }
    private static async Task<(int Code,string Note)> Check(HttpClient http,string uri,CancellationToken ct)
    {
        var first=await Request(http,uri,ct);
        if(first.Code!=0||ct.IsCancellationRequested)return first;
        await Task.Delay(300);
        return await Request(http,uri,ct);
    }
    private static async Task<(int Code,string Note)> Request(HttpClient http,string uri,CancellationToken ct)
    {
        try {
            using var req=new HttpRequestMessage(HttpMethod.Get,uri);
            using var response=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
            return ((int)response.StatusCode,"");
        } catch(HttpRequestException e) when(e.StatusCode.HasValue) {return ((int)e.StatusCode.Value,"");}
        catch(OperationCanceledException){return (0,"探测超时");}
        catch(HttpRequestException e){return (0,e.HttpRequestError switch{
            HttpRequestError.NameResolutionError=>"域名解析未完成", HttpRequestError.SecureConnectionError=>"TLS 协商未完成",
            HttpRequestError.ProxyTunnelError=>"代理隧道未建立",HttpRequestError.ConnectionError=>"连接未建立",_=>"未取得 HTTP 响应"});}
        catch {return (0,"探测未完成");}
    }
    private static async Task<bool> Socket(int? port,CancellationToken ct)
    {
        try {
            using var ws=new ClientWebSocket();
            ws.Options.Proxy=Route(port);
            await ws.ConnectAsync(new Uri("wss://chatgpt.com/"),ct);
            bool ok=ws.State==WebSocketState.Open;
            if(ok)await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure,"",ct);
            return ok;
        }catch{return false;}
    }
    static async Task<IPAddress[]> DnsCheck(CancellationToken ct)
    {
        try {return await Dns.GetHostAddressesAsync("chatgpt.com",ct);}catch{return [];}
    }
    internal static async Task<LinkResult> Test(int? port=null)
    {
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(16));
        using var http=Client(port);
        var a=Check(http,"https://chatgpt.com/",timeout.Token);
        var b=Check(http,"https://auth.openai.com/",timeout.Token);
        var c=Socket(port,timeout.Token);var d=DnsCheck(timeout.Token);
        await Task.WhenAll(a,b,c,d);
        var chat=await a; var auth=await b;var addresses=await d;
        return new LinkResult(chat.Code,auth.Code,await c,addresses.Length>0){
            ChatNote=chat.Note,AuthNote=auth.Note,Tunnel=port==null?TunnelCheck.Read(addresses):TunnelEvidence.Unknown
        };
    }
    internal static PublicStatus Service(JsonElement value)
    {
        if(!value.TryGetProperty("page",out var page)||!page.TryGetProperty("name",out var name)||name.GetString()!="OpenAI" ||
           !value.TryGetProperty("status",out var status)||!status.TryGetProperty("indicator",out var indicator) ||
           !value.TryGetProperty("components",out var parts)||parts.ValueKind!=JsonValueKind.Array)return new();
        bool related=false;
        foreach(var part in parts.EnumerateArray()) {
            string n=part.GetProperty("name").GetString()??"";
            if((n.Contains("Codex",StringComparison.OrdinalIgnoreCase)||n=="Login") &&
                part.GetProperty("status").GetString() is "degraded_performance" or "partial_outage" or "major_outage" or "under_maintenance") related=true;
        }
        var stamp=page.TryGetProperty("updated_at",out var dt) && dt.TryGetDateTimeOffset(out var date)?date.ToLocalTime().ToString("MM-dd HH:mm"):null;
        return new(true,related||indicator.GetString()!="none",related,stamp);
    }
    internal static async Task<PublicStatus> Status()
    {
        var first=await GetSummary();
        if(first.Known)return first;
        await Task.Delay(350);
        return await GetSummary();
    }
    private static async Task<PublicStatus> GetSummary()
    {
        try {
            using var client=Client(null);
            client.DefaultRequestHeaders.CacheControl=new CacheControlHeaderValue{NoCache=true};
            using var doc=JsonDocument.Parse(await client.GetByteArrayAsync("https://status.openai.com/api/v2/summary.json"));
            return Service(doc.RootElement);
        }catch{return new();}
    }
}
