using AYai;
using System.IO;
using System.Text;

internal static partial class Program
{
    sealed class Staged(string file):IChanges
    {
        public string ProxyValue=new Proxy(1,"").State;
        public bool FailNetwork;
        public string Read(Step s)=>s.Kind==Op.Proxy?ProxyValue:Settings.State(file);
        public void Apply(Step s,bool undo){
            if(s.Kind==Op.Proxy)ProxyValue=undo?s.Before:s.After;
            else Settings.Edit(file,s,undo);
        }
        public bool Verify(Step s)=>s.Kind==Op.Proxy?!FailNetwork:!Settings.Inspect(file).Error;
    }
    static void TestSmart()
    {
        using var fixture=new Temp();
        var toml=Path.Combine(fixture.Root,"config.toml");
        File.WriteAllText(toml,"model =\r\n[mcp_servers.keep]\r\ncommand = 'ok'\r\n");
        var c=Settings.Inspect(toml);
        var api=typeof(Scan).GetProperty("Matches",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Console.WriteLine($"CASE badTopLevel error={c.Error} repair={c.Change!=null}; matchedPortResults={api!=null}");
        Check(c.Error && c.Change?.Kind==Op.Syntax,"broken root option offers a reversible syntax repair");
        var original=File.ReadAllBytes(toml);
        var staged=new Staged(toml);var vault=Path.Combine(fixture.Root,"vault");
        var tx=new Journal(staged,vault);
        var port=new PortMatch(new(7897,"HTTPS_PROXY"),true,200,302);
        var s=UserCase() with { Files=FileState.Present,Matched=true,Matches=[port]};
        var syntax=s with { Config=c };
        SmartPlan Plan(Scan item,Usage use=Usage.BrowserOnly,Symptom symptom=Symptom.Connection)=>SmartPlan.Build(item,use,symptom);
        var combo=Plan(syntax);
        Check(combo.SelectSyntax && !combo.SelectPort && combo.Match!=null,"file first; no simultaneous proxy by default");
        Check(combo.Changes(syntax,false,false,null).Count==0&&!Directory.Exists(vault),"unconfirmed selection writes nothing");
        var steps=combo.Changes(syntax,true,false,port);
        Check(steps.Count==2&&steps[0].Kind==Op.Syntax&&steps[1].Kind==Op.Proxy,"one review can apply two explicit selections");
        string before=staged.ProxyValue;
        staged.FailNetwork=true;
        Check(!tx.Run(steps).Ok && File.ReadAllBytes(toml).SequenceEqual(original)&&staged.ProxyValue==before&&tx.Latest()==null,
            "simulated post-write proxy failure restores real broken file and simulated Windows state");
        staged.FailNetwork=false;
        Check(tx.Run(steps).Ok&&!Settings.Inspect(toml).Error&&staged.ProxyValue==steps[1].After,"confirm file and simulated proxy");
        Check(File.ReadAllText(toml)=="# AYai: model =\r\n[mcp_servers.keep]\r\ncommand = 'ok'\r\n","only the bad line is commented");
        var reopen=new Journal(staged,vault);
        Check(reopen.Latest()?.Steps.Count==2&&reopen.Restore().Ok&&File.ReadAllBytes(toml).SequenceEqual(original)&&staged.ProxyValue==before,"reopen DPAPI journal and restore exact bytes and proxy");
        foreach(string item in new[]{"model = 'oops","model_reasoning_effort=high","model_provider = ","model = 'a'\nmodel = 'a'","openai_base_url = \"oops"}){
            string raw="\uFEFF# 保留\r\n"+item+"\r\n[projects.demo]\r\ntrust_level='trusted'\r\n";
            File.WriteAllBytes(toml,Encoding.UTF8.GetBytes(raw));
            var change=Settings.Inspect(toml).Change;
            Check(change?.Kind==Op.Syntax&&tx.Run([change]).Ok&&tx.Restore().Ok&&Encoding.UTF8.GetString(File.ReadAllBytes(toml))==raw,"BOM, project section and syntax rollback "+item.Split('=')[0]);
        }
        foreach(string item in new[]{"model = 'a'\nmodel = 'b'","x = [\nmodel =","[mcp_servers.test]\nmodel =","profile='p'\nmodel =","model = [","unrelated =","model = 'abc'\n[broken","message='''\nmodel = \n'''","model =\n[broken","model='ok'\n# keep"}){
            File.WriteAllText(toml,item);
            Check(Settings.Inspect(toml).Change==null&&File.ReadAllText(toml)==item,"ambiguous or unrelated config stays untouched");
        }
        File.Delete(toml);
        Check(!Settings.Inspect(toml).Error&&!File.Exists(toml),"missing optional file does not trigger generation");
        var app=s.App with {DirectoryPath=fixture.Root};
        Directory.CreateDirectory(Path.Combine(fixture.Root,"app","resources"));
        Check(AppFiles.Inspect(app)==FileState.CheckApp,"missing desktop executable routes to Windows");
        File.WriteAllText(Path.Combine(fixture.Root,"app","Codex.exe"),"not run");
        File.WriteAllText(app.Bundled,"");
        Check(AppFiles.Inspect(app)==FileState.CheckService,"empty app-server distinct from login failure");
        File.WriteAllText(app.Bundled,"not run");
        Check(AppFiles.Inspect(app)==FileState.Present,"nonempty files only, not an integrity assertion");
        var declared=PortFinder.Declared(["port: 8123 # local","mixed-port: 7512","socks-port: 9999","  port: 1111","external-controller: 127.0.0.1:9090"]);
        Check(declared.SequenceEqual([8123,7512]),"read top-level proxy ports only");
        Check(PortFinder.Declared(["port: 1","port: 2"]).Length==0,"reject ambiguous declarations");
        var candidates=PortFinder.Select(new Proxy(3,"127.0.0.1:7890"),
            [("HTTPS_PROXY","http://127.0.0.1:7890"),("HTTP_PROXY","localhost:8190"),("ALL_PROXY","socks5://127.0.0.1:1001"),
             ("HTTP_PROXY","http://example.invalid:9090"),("HTTP_PROXY","http://name:pass@127.0.0.1:8111"),("IGNORED","127.0.0.1:1234")],
            new Dictionary<int,int>{{7897,1},{7512,1},{9090,1},{8123,5},{10808,2},{8888,3}},
            new Dictionary<int,string>{{1,"Clash / Mihomo"},{2,"v2rayN / Xray"}},declared.ToHashSet());
        Check(candidates.Select(x=>x.Port).SequenceEqual([7890,8190,7512,7897,10808]),"dedupe configured endpoints; skip unrelated owners, remote, controls, socks and credentials");
        Check(PortFinder.Family("Unrelated")==null&&PortFinder.Family("verge-mihomo")=="Clash / Mihomo","recognize only supported process families");
        Check(PortFinder.AdapterName("sample-private SingLinkTun")== "SingLink" && PortFinder.AdapterName("private label")=="VPN / TUN","adapter detail never exposes raw name");
        var calls=new List<int>();
        var results=PortFinder.Match(candidates,n=>Task.FromResult(n!=8190),n=>{
            calls.Add(n);return Task.FromResult(n switch{7890=>(200,0),7512=>(200,302),7897=>(407,200),_=>(403,403)});
        }).GetAwaiter().GetResult();
        Check(results.Count(x=>x.Passed)==1&&results.Single(x=>x.Passed).Endpoint.Port==7512&&!calls.Contains(8190),"only complete pair qualifies; skip unbound ports");
        var cap=PortFinder.Match(Enumerable.Range(1,12).Select(i=>new LocalEndpoint(i,"mock")).ToArray(),_=>Task.FromResult(false),_=>throw new Exception()).GetAwaiter().GetResult();
        Check(cap.Length==6,"bounded endpoint verification");
        Check(Plan(s).SelectPort && Plan(s).Match==port && Plan(s).Changes(s,false,false,port).Single().Kind==Op.Proxy,"browser only: suggest exactly one verified local proxy");
        Check(Plan(s).Changes(s,false,false,new(new(7899,"unknown"),true,200,200)).Count==0,"cannot inject a match not in this scan");
        Check(Plan(s,Usage.Unknown,Symptom.Unknown).Match==null,"anonymous partial response alone never changes the route");
        Check(!Plan(s with{Matches=[port,new(new(7898,"test"),true,200,200)]}).SelectPort,"multiple good candidates require manual choice");
        Check(!Plan(s with{Link=s.Link with{Tunnel=TunnelEvidence.MatchingRoute}}).SelectPort,"active tunnel blocks automatic overlay");
        Check(Plan(s with{SystemProxy=new Proxy(3,"127.0.0.1:7897")}).Match==null,"same working route is a no-op");
        Check(Plan(s with{Matches=[port,new(new(7070,"HTTP_PROXY"),false)],Hint=7070}).Match==null,"do not mask a broken environment override");
        foreach(var item in new[]{s with{Managed=true},s with{SystemProxy=new Proxy(5,"")},s with{Account=new(AuthState.Login)},s with{Account=new(AuthState.Chat,null,true)},s with{Files=FileState.CheckService},s with{Link=new(407,200,false,true)},s with{Status=new(true,true,true)}})
            Check(Plan(item).Match==null,"no proxy proposal for managed, PAC, login, quota, file, 407 or incident");
        Check(!Plan(syntax,Usage.Works).AllowOptions && !Plan(syntax,Usage.BrowserOnly,Symptom.Capacity).AllowOptions,"known good or capacity: no change");
        Check(Plan(s,Usage.Neither).Match==null&&Plan(s,Usage.BrowserOnly,Symptom.Auth).Match==null,"offline and explicit auth respected");
        Check(!s.Report().Contains("7897")&&!s.Report().Contains("HTTPS_PROXY")&&s.Report().Contains("1 项候选"),"report keeps aggregate counts only");
        Console.WriteLine("CASE SIMULATED: 5 candidates; 1 valid; selected=7512; closed=skipped; 403/407/partial=not selected");
    }
}
