using AYai;
using System.IO;
using System.Text;

internal static partial class Program
{
    private sealed class Dummy : IChanges
    {
        public readonly Dictionary<Op,string> State=new(){{Op.Move,"D:"},{Op.Proxy,"original"},{Op.Settings,"a"}};
        public Op? Fail; public bool BadVerify;
        public string Read(Step s)=>State[s.Kind];
        public void Apply(Step s,bool undo) {
            if(!undo && Fail==s.Kind) throw new InvalidOperationException();
            State[s.Kind]=undo?s.Before:s.After;
        }
        public bool Verify(Step s)=>!BadVerify;
    }
    static partial void TestOperations()
    {
        using var t=new Temp();
        var fake=new Dummy();
        var path=Path.Combine(t.Root,"recovery");
        var tx=new Journal(fake,path);
        var move=new Step(Op.Move,"D:","C:","OpenAI.Codex_test");
        var proxy=new Step(Op.Proxy,"original","unique-new-proxy-998");
        var steps=new[]{move,proxy};
        Check(tx.Latest()==null,"start with no recovery snapshot");
        Check(tx.Run(steps).Ok && fake.Read(move)=="C:" && fake.Read(proxy)==proxy.After,"SIMULATED move D to C and apply proxy");
        Check(!Encoding.UTF8.GetString(File.ReadAllBytes(Directory.GetFiles(path).Single())).Contains("unique-new-proxy-998"),"DPAPI protects journal contents");
        var next=new Journal(fake,path);
        Check(next.Restore().Ok&&fake.Read(move)=="D:"&&fake.Read(proxy)=="original","SIMULATED restart and undo both changes");
        Check(next.Latest()==null,"restored snapshot retired");
        fake.Fail=Op.Proxy;
        Check(!tx.Run(steps).Ok&&fake.Read(move)=="D:"&&tx.Latest()==null,"second change failure rolls back move");
        fake.Fail=null;fake.BadVerify=true;
        Check(!tx.Run(new[]{proxy}).Ok&&fake.Read(proxy)=="original","connectivity failure restores original proxy");
        fake.BadVerify=false;
        Check(tx.Run(steps).Ok,"create snapshot for drift guard");
        fake.State[Op.Proxy]="external";
        Check(!tx.Restore().Ok&&fake.Read(proxy)=="external"&&fake.Read(move)=="C:","external drift prevents overwrite");
        fake.State[Op.Proxy]=proxy.After;
        Check(tx.Restore().Ok,"restore after resolving conflict");
        fake.State[Op.Move]="E:";
        Check(!tx.Run(steps).Ok && fake.Read(move)=="E:" && tx.Latest()==null,"stale plan rejected before writing");
        Check(!tx.Run(Array.Empty<Step>()).Ok,"empty plan not a repair");
        var x=Proxy.ToStep(new(1,""),7900);
        Check(x!=null && Proxy.Decode(x.After)==new Proxy(3,"127.0.0.1:7900"),"manual loopback candidate");
        Check(Proxy.ToStep(new(5,""),7900)==null,"PAC guarded");
        Check(Proxy.Decode(Proxy.ToStep(new(9,""),7900)!.Before).Flags==9,"auto-detect flag snapshotted for restore");
        Check(Proxy.ToStep(new(3,"proxy.corp:90"),7900)==null,"nonlocal proxy guarded");
        Check(Proxy.ToStep(new(3,"127.0.0.1:7890"),7890)==null,"idempotent proxy");
        Check(Proxy.ToStep(new(3,"127.0.0.1:7890"),0)!=null,"can switch off broken manual loopback with consent");
        var pkg=new Package{Root="D:", FullName="OpenAI.Codex_1.2.3.4_x64__2p2nqsd0c76g0",CanMove=true, Ready=true};
        Check(pkg.Migration?.After=="C:","non-system to C only");
        Check((pkg with {Root="C:"}).Migration==null && (pkg with {CanMove=false}).Migration==null,"skip C or unknown target");
        var proof=Path.Combine(t.Root,"rollback.txt");
        Check(RecoveryCheck.Run(proof)==0 && File.ReadAllText(proof).Contains("PASS: byte-for-byte"),"actual temporary TOML write, encrypted journal, restore");
        Check(RecoveryCheck.Run(proof)==3,"proof refuses overwrite");
        Check(Proxy.ToStep(new(3,"127.0.0.1:1111"),65536)==null,"invalid port not committed");
    }
}
