using System.Security.Cryptography;
namespace AYai;

internal interface IChanges
{
    string Read(Step s);
    void Apply(Step s,bool undo);
    bool Verify(Step s);
}
internal sealed record Outcome(bool Ok,string Text);
internal sealed record Backup(DateTime When,string HomeHash,List<Step> Steps);
internal sealed class Stop : Exception { internal Stop(string message):base(message){} }

// Durable write-ahead journal: interruption before or after a change is recoverable.
// Never replay a change over state written by another program.
internal sealed class Journal(IChanges machine, string dir)
{
    internal static string Location => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AYai","CodexRescue","Restore");
    private static string HomeId => Rules.Hash(Encoding.UTF8.GetBytes(Settings.Home.ToUpperInvariant()));
    private string? Current() => Directory.Exists(dir)? Directory.GetFiles(dir,"*.dat").OrderDescending(StringComparer.Ordinal).FirstOrDefault():null;
    private static Backup Load(string file)
    {
        if (!Settings.SafePath(file)||new FileInfo(file).Length>98304) throw new IOException();
        byte[] raw=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
        try {return JsonSerializer.Deserialize<Backup>(raw) ?? throw new InvalidDataException();}
        finally {CryptographicOperations.ZeroMemory(raw);}
    }
    internal Backup? Latest()=>Current() is string path?Load(path):null;
    private string Save(Backup b)
    {
        if(!Settings.SafePath(dir)) throw new IOException();
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,$"{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}.dat");
        var bytes=ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(b),null,DataProtectionScope.CurrentUser);
        using(var f=new FileStream(path+".part",FileMode.CreateNew, FileAccess.Write,FileShare.None)) {f.Write(bytes);f.Flush(true);}
        File.Move(path+".part",path);
        if (!Load(path).Steps.SequenceEqual(b.Steps)) throw new IOException();
        return path;
    }
    internal Outcome Run(IEnumerable<Step> changes)
    {
        var list=changes.ToList();
        if(list.Count==0||list.Select(x=>x.Kind).Distinct().Count()!=list.Count) return new(false,"没有需要提交的变更。");
        string? saved=null; string label="保存还原点";
        try {
            if(list.Any(s=>machine.Read(s)!=s.Before)) return new(false,"检查后配置有变化，请重新检测。");
            saved=Save(new(DateTime.Now,HomeId,list));
            foreach(var s in list) {
                label=s.Label;
                if(machine.Read(s)!=s.Before) throw new Stop("原始状态已变化。");
                machine.Apply(s,false);
                if(machine.Read(s)!=s.After || !machine.Verify(s)) throw new Stop("回读或连接复测未通过。");
            }
            return new(true,$"已执行并核对 {list.Count} 项变更。请重新打开 Codex，发送一条测试消息。");
        } catch(Exception ex) {
            var reason=ex is Stop ? ex.Message:"请检查权限、文件占用或可用空间。";
            string undo=saved==null?"尚未应用修改。":Reverse(saved).Ok?"已核对并恢复原状态。":"有未完成的还原，请打开恢复中心。";
            return new(false,label+"未完成。"+reason+undo);
        }
    }
    internal Outcome Restore(Backup? expected=null)
    {
        try {
            var file=Current();
            if(file==null) return new(false,"没有还原点。");
            if(expected!=null && Load(file).When!=expected.When) return new(false,"还原点已变化，请重新选择。");
            return Reverse(file);
        } catch {return new(false,"读取还原点失败，请使用原来的 Windows 用户。");}
    }
    private Outcome Reverse(string file)
    {
        try {
            var backup=Load(file);
            if(backup.HomeHash!=HomeId && backup.Steps.Any(x=>x.Kind is Op.Settings or Op.Syntax)) throw new Stop("配置目录已变化。");
            foreach(var s in backup.Steps) {
                var state=machine.Read(s);
                if(state!=s.Before && state!=s.After) throw new Stop("检测到其他程序已改动设置，已停止覆盖。");
            }
            foreach(var s in backup.Steps.AsEnumerable().Reverse()) {
                var state=machine.Read(s);
                if(state==s.Before) continue;
                if(state!=s.After) throw new Stop("状态已变化。");
                machine.Apply(s,true);
                if(machine.Read(s)!=s.Before) throw new Stop("回读校验失败。");
            }
            File.Delete(file);
            return new(true,"已还原并逐项核对。请重新打开 Codex。");
        } catch(Exception e) {return new(false,(e is Stop?e.Message:"还原遇到错误。")+"还原点已保留。");}
    }
}
