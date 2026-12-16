using System.Security.Cryptography;
using Tomlyn;

namespace AYai;

internal enum Symptom { Unknown, Auth, Capacity, Quota, Connection }
internal enum Op { Move, Proxy, Settings, BaseUrl, Syntax }
internal sealed record Step(Op Kind, string Before, string After, string Extra = "")
{
    public string Label => Kind switch {
        Op.Move => $"迁移 Codex 本体：{Before} → {After}",
        Op.Proxy => "更新 Windows 当前用户的手动代理",
        Op.Settings => "停用用户配置中的自定义模型入口",
        Op.Syntax => "修复 config.toml 中有错误的顶层选项",
        Op.BaseUrl => "取消当前用户的 OPENAI_BASE_URL 变量",
        _ => throw new InvalidDataException()
    };
}

internal static class Rules
{
    internal static Symptom Classify(string text)
    {
        var v = text.ToLowerInvariant();
        bool Has(params string[] patterns) => patterns.Any(v.Contains);
        if (Has("model is at capacity","模型已满载","模型正忙","模型容量不足","模型已达容量上限")) return Symptom.Capacity;
        if (Has("账户身份验证不可用","帐户身份验证不可用","账户验证不可用","account authentication unavailable","account authentication is unavailable","app-server","app server unavailable")) return Symptom.Auth;
        if (Has("usage limit reached","quota exceeded","已达使用上限","usage limit hit","额度已用完")) return Symptom.Quota;
        if (Has("正在重新连接","reconnecting","connection reset","connection refused","connection failed","timed out","连接超时","websocket")) return Symptom.Connection;
        return Symptom.Unknown;
    }
    internal static bool TryLocal(string? text, out int port)
    {
        port = 0;
        var m = Regex.Match(text?.Trim() ?? "", @"^(?:(?:http://)?(?:127\.0\.0\.1|localhost):)?([1-9][0-9]{0,4})/?$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        return m.Success && int.TryParse(m.Groups[1].Value,out port) && port is >0 and <=65535;
    }
    internal static bool IsOfficial(string url) => Uri.TryCreate(url,UriKind.Absolute,out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.Host=="api.openai.com" &&
        uri.UserInfo=="" && uri.Query=="" && uri.Fragment=="" && uri.AbsolutePath.TrimEnd('/') is "" or "/v1";
    internal static bool SafeBase(string url) => url.Length <= 400 && Uri.TryCreate(url,UriKind.Absolute,out var u) &&
        u.Scheme is "http" or "https" && u.UserInfo=="" && u.Query=="" && u.Fragment=="" && u.AbsolutePath.TrimEnd('/') is "" or "/v1";
    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}

internal sealed record SettingResult(string Text,bool Custom=false,Step? Change=null,bool Error=false);
internal static partial class Settings
{
    private const string Mark = "# AYai: ";
    private static readonly UTF8Encoding Utf8 = new(false,true);
    internal static string Home => Path.GetFullPath(Environment.GetEnvironmentVariable("CODEX_HOME") is { Length:>0 } path && Path.IsPathFullyQualified(path)
        ? path : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex"));
    internal static string ConfigPath => Path.Combine(Home,"config.toml");
    internal static bool SafePath(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed) return false;
        for (var p=path;p!=null;p=Path.GetDirectoryName(p))
            if ((File.Exists(p)||Directory.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint)) return false;
        return true;
    }
    static byte[] Load(string path)
    {
        if(!SafePath(path) || new FileInfo(path).Length>1024*1024) throw new IOException();
        var b=File.ReadAllBytes(path);
        if(b.Length>1024*1024) throw new IOException();
        return b;
    }
    static string Plain(string text) => text.TrimStart('\uFEFF');
    internal static SettingResult Inspect(string path)
    {
        try {
            if(!SafePath(path)) return new("自定义路径或链接，仅手动检查",Error:true);
            if(!File.Exists(path)) return new("未创建用户配置，使用默认值");
            var data=Load(path); var raw=Utf8.GetString(data); var toml=Plain(raw);
            if (toml.Split('\n').Any(l=>l.Length>16384)) return new("配置过长，仅手动检查",Error:true);
            Tomlyn.Model.TomlTable table;
            try {table=Toml.ToModel(toml);}catch(TomlException){return TrySyntax(data,toml);}
            string? Read(string k) => table.TryGetValue(k,out var v)?v as string:null;
            if(table.ContainsKey("profile")) return new("正在使用配置档案，仅手动检查",true);
            var provider=Read("model_provider");
            bool custom=provider!=null && provider!="openai";
            bool endpoint=Read("openai_base_url") is string url && !Rules.IsOfficial(url);
            if(!custom && !endpoint) return new("未发现自定义顶层入口");
            var fields=new HashSet<string>();
            if(custom) fields.Add("model_provider");
            if(endpoint) fields.Add("openai_base_url");
            if(Read("model")!=null) fields.Add("model");
            var manual = new SettingResult("自定义入口格式复杂，请手动核对",true);
            if(toml.Contains("'''") || toml.Contains("\"\"\"")) return manual;
            var lines=toml.Split('\n'); var numbers=new List<int>();
            for(int i=0;i<lines.Length;i++) {
                if(lines[i].TrimStart().StartsWith('[')) break;
                var match=Regex.Match(lines[i],"""^\s*(model_provider|openai_base_url|model)\s*=\s*(?:"[^"\\]*"|'[^']*')\s*(?:#.*)?$""");
                if(match.Success && fields.Remove(match.Groups[1].Value)) numbers.Add(i);
            }
            if(fields.Count>0||numbers.Count==0) return manual;
            var indexes=JsonSerializer.Serialize(numbers);
            var changed=Transform(data,indexes,false);
            return new("发现自定义模型入口，可按需停用",true,new(Op.Settings,Rules.Hash(data),Rules.Hash(changed),indexes));
        } catch { return new("配置不可读或 TOML 格式异常",Error:true); }
    }
    static byte[] Transform(byte[] data,string indices,bool undo,bool restoreInvalid=false)
    {
        string text=Utf8.GetString(data); var lines=Plain(text).Split('\n');
        foreach(int i in JsonSerializer.Deserialize<int[]>(indices)!) {
            if(undo && !lines[i].StartsWith(Mark,StringComparison.Ordinal)) throw new InvalidOperationException();
            lines[i]=undo?lines[i][Mark.Length..]:Mark+lines[i];
        }
        string result=string.Join("\n",lines);
        // A syntax rollback restores the exact original (which by definition did not parse).
        // Edit always verifies the reconstructed bytes against the saved SHA-256 before replacing.
        if(!restoreInvalid)_=Toml.ToModel(result);
        return Utf8.GetBytes((text.StartsWith('\uFEFF')?"\uFEFF":"")+result);
    }
    internal static string State(string path) => Rules.Hash(Load(path));
    internal static void Edit(string path, Step step, bool undo)
    {
        var data=Load(path); string before=undo?step.After:step.Before;
        if(Rules.Hash(data)!=before) throw new InvalidOperationException("配置已变化，请重新检查。");
        var bytes=Transform(data,step.Extra,undo,undo && step.Kind==Op.Syntax);
        if(Rules.Hash(bytes)!=(undo?step.Before:step.After)) throw new InvalidOperationException("变更校验不一致。");
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { f.Write(bytes); f.Flush(true); }
            if(State(path)!=before) throw new InvalidOperationException("配置已变化，已停止。");
            File.Replace(tmp,path,null);
        } finally { if(File.Exists(tmp)) File.Delete(tmp); }
    }
}
