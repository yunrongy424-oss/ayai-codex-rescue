namespace AYai;

/// Exercises a real config write and encrypted rollback entirely under a new private temp directory.
/// No discovery, Windows package changes, registry writes, network calls or credential access.
internal static class RecoveryCheck
{
    private sealed class Sandbox(string file):IChanges
    {
        public string Read(Step s)=>Settings.State(file);
        public void Apply(Step s,bool undo)=>Settings.Edit(file,s,undo);
        public bool Verify(Step s)=>Settings.Inspect(file) is {Custom:false,Error:false};
    }
    internal static int Run(string output)
    {
        string path=Path.GetFullPath(output);
        if(!path.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)||File.Exists(path)||!Settings.SafePath(path))return 3;
        var folder=Directory.CreateTempSubdirectory("AYai-RecoveryCheck-");
        string file=Path.Combine(folder.FullName,"config.toml"),vault=Path.Combine(folder.FullName,"journal");
        try {
            const string input="model_provider = 'example'\r\nmodel = 'other'\r\n[mcp_servers.keep]\r\ncommand = 'example'\r\n";
            File.WriteAllText(file,input,new UTF8Encoding(false));
            var step=Settings.Inspect(file).Change??throw new InvalidOperationException();
            var original=Settings.State(file);
            var a=new Journal(new Sandbox(file),vault);
            if(!a.Run([step]).Ok || Settings.Inspect(file).Custom)return 10;
            string modified=Settings.State(file);var sample=File.ReadAllText(file);
            var b=new Journal(new Sandbox(file),vault);
            if(!b.Restore().Ok||Settings.State(file)!=original||File.ReadAllText(file)!=input||b.Latest()!=null)return 11;
            const string invalid="model =\r\n[mcp_servers.keep]\r\ncommand = 'ok'\r\n";
            File.WriteAllText(file,invalid,new UTF8Encoding(false));
            var badHash=Settings.State(file);
            var syntax=Settings.Inspect(file).Change;
            if(syntax?.Kind!=Op.Syntax || !a.Run([syntax]).Ok)return 12;
            string repaired=File.ReadAllText(file);var fixedHash=Settings.State(file);
            if(!new Journal(new Sandbox(file),vault).Restore().Ok || Settings.State(file)!=badHash || File.ReadAllText(file)!=invalid)return 13;
            using var report=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            report.Write(Encoding.UTF8.GetBytes($"ISOLATED CONFIG / DPAPI TEST ONLY\r\nBEFORE {original}\r\n{input}AFTER {modified}\r\n{sample}RESTORED {original}\r\nSYNTAX BEFORE {badHash}\r\n{invalid}SYNTAX AFTER {fixedHash}\r\n{repaired}SYNTAX RESTORED {Settings.State(file)}\r\nPASS: byte-for-byte restoration; no package or system proxy touched.\r\n"));
            return 0;
        }finally{
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(vault)&&!Directory.EnumerateFileSystemEntries(vault).Any())Directory.Delete(vault);
            if(!Directory.EnumerateFileSystemEntries(folder.FullName).Any())folder.Delete();
        }
    }
}
