using AYai;
using System.IO;
using System.Text;
using System.Windows;

internal static partial class Program {
    static int count;
    internal static void Check(bool actual, string label) {
        if (!actual) throw new Exception("FAIL: " + label);
        Console.WriteLine($"PASS {++count:D2}  {label}");
    }
    [STAThread]
    static int Main(string[] args) {
        try {
            Check(Rules.Classify("正在重新连接 3/5\nSelected model is at capacity. Please try a different model.") == Symptom.Capacity, "capacity beats reconnect");
            Check(Rules.Classify("账户身份验证不可用：桌面端无法从本地 Codex 服务 (app-server) 获取可用的账户身份验证信息。") == Symptom.Auth, "local app-server warning");
            Check(Rules.Classify("usage limit reached") == Symptom.Quota, "quota not capacity");
            Check(Rules.Classify("429") == Symptom.Unknown, "ambiguous HTTP status not overclassified");
            Check(Rules.Classify("connection reset") == Symptom.Connection, "connection reset");
            Check(Rules.TryLocal("http://127.0.0.1:7890", out int p) && p == 7890, "local proxy parsed");
            foreach (var v in new[] { "https://127.0.0.1:222", "88888", "http://u:p@localhost:1234", "127.0.0.1:400/abc", "example.com:80", "0", "http://127.0.0.1:222/?abc", "123;whoami" })
                Check(!Rules.TryLocal(v,out _), "reject invalid local endpoint");
            TestConfig();
            TestOperations();
            TestAdapters();
            TestNetworkVerdicts();
            TestSmart();
            TestUi(args);
            Console.WriteLine($"PASS all {count} checks"); return 0;
        } catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
    static partial void TestConfig();
    static partial void TestOperations();
    static partial void TestAdapters();
    static partial void TestUi(string[] args);
}
