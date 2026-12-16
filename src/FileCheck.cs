using Tomlyn;

namespace AYai;

internal static partial class Settings
{
    // Never replace a user's whole file with a template. Quarantine only simple broken single-line
    // model options, and only if the complete resulting TOML parses. Keep sections and comments intact.
    static SettingResult TrySyntax(byte[] original,string toml)
    {
        var manual=new SettingResult("配置格式异常，需手动核对",Error:true);
        if(toml.Contains("'''")||toml.Contains("\"\"\""))return manual;
        var lines=toml.Split('\n');
        var changed=new List<int>();
        var keys=new Dictionary<string,string>();
        for(int i=0;i<lines.Length;i++){
            string line=lines[i].Trim();
            if(line==""||line.StartsWith('#'))continue;
            if(line.StartsWith('['))break;
            // Do not cross a multiline array, inline table or a profile redirection.
            if(line.Contains('[')||line.Contains('{')||Regex.IsMatch(line,@"^profile\s*="))return manual;
            var m=Regex.Match(line,@"^(model|model_provider|openai_base_url|model_reasoning_effort)\s*=\s*(.*)$");
            if(!m.Success)continue;
            var field=m.Groups[1].Value;
            var value=m.Groups[2].Value;
            if(keys.TryGetValue(field,out var first)){
                if(first!=value)return manual;
                changed.Add(i);
                continue;
            }
            keys[field]=value;
            bool empty=value==""||value.StartsWith('#');
            bool unterminated=Regex.IsMatch(value,"^[\"'][A-Za-z0-9_.:/-]{0,128}$");
            bool bare=Regex.IsMatch(value,@"^[a-zA-Z][a-zA-Z0-9._:/-]{0,127}$") && Toml.Parse(line).HasErrors;
            if(empty||unterminated||bare)changed.Add(i);
        }
        if(changed.Count is 0 or >3)return manual;
        string indices=JsonSerializer.Serialize(changed);
        try{
            byte[] after=Transform(original,indices,false);
            if(!Transform(after,indices,true,true).SequenceEqual(original))return manual;
            var table=Toml.ToModel(Plain(Utf8.GetString(after)));
            if(table.ContainsKey("profile"))return manual;
            string numbers=string.Join("、",changed.Select(n=>$"{n+1}（{lines[n].Split('=')[0].Trim()}）"));
            return new($"config.toml 错误行：{numbers}，可隔离",Change:new(Op.Syntax,Rules.Hash(original),Rules.Hash(after),indices),Error:true);
        }catch{return manual;}
    }
}

internal enum FileState { Unknown, Present, CheckApp, CheckService }
internal static class AppFiles
{
    internal static FileState Inspect(Package p)
    {
        if(!p.Installed||p.Error||string.IsNullOrEmpty(p.DirectoryPath))return FileState.Unknown;
        static bool Available(string file) => new FileInfo(file) is {Exists:true,Length:>0};
        try {
            if(!Available(Path.Combine(p.DirectoryPath,"app","Codex.exe")) &&
               !Available(Path.Combine(p.DirectoryPath,"app","ChatGPT.exe")))return FileState.CheckApp;
            return Available(p.Bundled)?FileState.Present:FileState.CheckService;
        }catch{return FileState.Unknown;}
    }
    internal static string Detail(FileState state)=>state switch {
        FileState.Present=>"已找到主程序和内置服务。此项只查文件存在和大小，不代表文件完整性校验。",
        FileState.CheckApp=>"常见安装路径下未找到有效主程序。请检查商店更新或 Windows 应用修复。",
        FileState.CheckService=>"内置服务文件未找到或为空。请优先检查商店更新或 Windows 应用修复。",
        _=>"尚未核实应用文件。"
    };
}
