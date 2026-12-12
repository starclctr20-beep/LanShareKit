using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace LanShareKit
{
    public static class Program
    {
        /// <summary>-safe：跳过启动自动诊断，用来区分"界面问题"还是"诊断代码问题"。</summary>
        public static bool SafeMode;

        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern IntPtr CreateFile(string name, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);

        const int AttachParentProcess = -1;
        const uint GENERIC_READ = 0x80000000;
        const uint GENERIC_WRITE = 0x40000000;
        const uint FILE_SHARE_READ = 0x00000001;
        const uint FILE_SHARE_WRITE = 0x00000002;
        const uint OPEN_EXISTING = 3;

        /// <summary>GUI 子系统程序附加到调用方控制台后，必须重开 CONOUT$，否则 Console.Out 仍是空流。</summary>
        static void AttachParentConsole()
        {
            AttachConsole(AttachParentProcess);
            try
            {
                IntPtr h = CreateFile("CONOUT$", GENERIC_READ | GENERIC_WRITE,
                    FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero);
                if (h != IntPtr.Zero && h.ToInt64() != -1)
                {
                    FileStream fs = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(h, true), FileAccess.Write, 1);
                    StreamWriter sw = new StreamWriter(fs, Encoding.Default);
                    sw.AutoFlush = true;
                    Console.SetOut(sw);
                }
            }
            catch { }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            Boot.Start(baseDir);
            Log.Init(baseDir);
            Journal.Init(baseDir);
            Boot.Mark("日志：{0}", Log.FilePath);
            if (!string.IsNullOrEmpty(Boot.PreviousTail))
            {
                Log.Warn("上次启动没有正常结束，最后一步：{0}", Boot.PreviousTail);
                Boot.Mark("上次最后一步={0}", Boot.PreviousTail);
            }

            bool console = args.Length > 0 && !IsGui(args[0]);
            if (console) AttachParentConsole();
            if (console) Log.Sink = delegate(string s) { try { Console.WriteLine(s); } catch { } };

            bool quiet = IsReadOnly(args);
            Boot.Mark("只读模式={0} 参数=[{1}]", quiet ? "是" : "否", string.Join(" ", args));

            if (!Uac.IsAdmin && !quiet)
            {
                Boot.Mark("非管理员，请求提权");
                Log.Warn("未以管理员身份运行，正在请求提权…");
                if (console) Console.WriteLine("需要管理员权限，已弹出 UAC，请在弹窗中点「是」。");

                System.Diagnostics.Process child = null;
                bool fallback = false;
                try
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (string a in args)
                    {
                        if (sb.Length > 0) sb.Append(' ');
                        sb.Append(Uac.Quote(a));
                    }
                    ProcessStartInfo psi = new ProcessStartInfo(Uac.SelfPath, sb.ToString());
                    psi.UseShellExecute = true;
                    psi.Verb = "runas";
                    child = System.Diagnostics.Process.Start(psi);
                }
                catch (Exception ex)
                {
                    Boot.Mark("提权请求抛异常：{0}", ex.Message);
                }

                if (child == null)
                {
                    fallback = true;
                    Boot.Mark("提权失败（子进程为空）");
                    string msg = "需要管理员权限才能修改共享设置，但提权没有成功。\n\n"
                               + "常见原因：\n"
                               + "  · UAC 弹窗被点了「否」\n"
                               + "  · 当前是标准账号，没有管理员口令\n"
                               + "  · 程序所在目录被安全软件拦截\n\n"
                               + "可以右键本程序 →「以管理员身份运行」再试。\n\n"
                               + "诊断日志：\n" + Boot.Path;
                    if (console) Console.WriteLine(msg);
                    else MessageBox.Show(msg, AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    // 提权没成功也把界面开出来：只读查看照样有用，修复按钮会再请求一次管理员。
                    Boot.Mark("降级为未提权界面继续运行");
                }

                if (child != null)
                {
                    Boot.Mark("已拉起提权进程 pid={0}", child.Id);
                    // 父进程不立刻死掉：子进程若"闪退"，把退出码报出来，别让人以为是没反应。
                    bool died = false;
                    int code = -1;
                    try { died = child.WaitForExit(6000); if (died) code = child.ExitCode; } catch { }
                    if (died)
                    {
                        Boot.Mark("提权进程 6000 毫秒内退出，退出码={0}", code);
                        MessageBox.Show("已经以管理员身份重启，但新窗口启动后很快就退出了（退出码 "
                            + code + "）。\n\n这不是权限问题，是程序自身的问题。\n把下面这个文件发出来就能定位：\n\n"
                            + Boot.Path,
                            AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        fallback = true;
                    }
                    else Boot.Mark("提权进程存活，父进程退出");
                }
                if (!fallback) return 0;
            }

            Boot.Mark("管理员={0}", Uac.IsAdmin ? "是" : "否");

            if (!string.IsNullOrEmpty(Boot.PreviousTail) && !IsHelp(args))
            {
                string tip = "上一次启动没有正常结束，最后记录的一步是：\n\n    "
                    + Boot.PreviousTail + "\n\n点「确定」后继续，如果这次又退出，把这行文字截图发出来即可。";
                try
                {
                    if (console) Console.WriteLine(tip);
                    else MessageBox.Show(tip, "LanShareKit 上次异常退出", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            }

            OsInfo os = OsInfo.Detect();
            Log.Info("系统识别：{0}", os.VersionText);
            Log.Info("策略：{0}", os.Profile);
            Boot.Mark("系统={0} 策略={1}", os.VersionText, os.Profile);

            string diagOut = ArgValue(args, "diagout");
            if (!string.IsNullOrEmpty(diagOut))
            {
                Boot.Mark("子进程诊断 → {0}", diagOut);
                try { Diag.WriteTo(diagOut, os); Boot.Mark("子进程诊断完成"); return 0; }
                catch (Exception ex) { Boot.Mark("!! 子进程诊断异常：{0}", ex); return 3; }
            }

            if (IsHelp(args)) { PrintHelp(); return 0; }

            if (IsPlain(args)) { ShowPlainWindow(os); return 0; }

            try
            {
                if (args.Length > 0 && !IsGui(args[0])) return Cli(args, os);

                foreach (string a in args)
                    if (a.TrimStart('-', '/').ToLowerInvariant() == "safe") SafeMode = true;
                bool safeUi = HasArg(args, "safeui") || CrashedInForm(Boot.PreviousTail);
                if (safeUi)
                {
                    Boot.Mark("启用安全界面（上次死在窗体构造，或显式指定）");
                    Application.Run(new SafeForm(os));
                    return 0;
                }
                Boot.Mark("创建主窗体…");
                MainForm form = new MainForm(os);
                Boot.Mark("主窗体已创建，进入消息循环");
                form.Shown += delegate { Boot.Mark("主窗体已显示，消息循环正常"); };
                Application.Run(form);
                Boot.Mark("消息循环结束");
                return 0;
            }
            catch (Exception ex)
            {
                Boot.Mark("!! 主流程异常：{0}", ex);
                Log.Err("未处理异常：{0}", ex);
                if (console) Console.WriteLine(ex.ToString());
                else MessageBox.Show("程序异常：\n" + ex.Message + "\n\n诊断日志：\n" + Boot.Path,
                    AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        static bool IsGui(string a)
        {
            return !a.StartsWith("-") && !a.StartsWith("/");
        }

        static string ArgValue(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i].TrimStart('-', '/').ToLowerInvariant() == name) return args[i + 1];
                if (args[i].TrimStart('-', '/').ToLowerInvariant() == name + "=")
                    return args[i + 1];
            }
            // 也接受 -diagout=路径
            foreach (string a in args)
            {
                int eq = a.IndexOf('=');
                if (eq > 0 && a.Substring(0, eq).TrimStart('-', '/').ToLowerInvariant() == name)
                    return a.Substring(eq + 1);
            }
            return null;
        }

        static bool HasArg(string[] args, string name)
        {
            foreach (string a in args)
                if (a.TrimStart('-', '/').ToLowerInvariant() == name) return true;
            return false;
        }

        /// <summary>上次是不是死在"建窗体"这一段（面包屑以 C/F 开头）。</summary>
        static bool CrashedInForm(string tail)
        {
            if (string.IsNullOrEmpty(tail)) return false;
            int i = tail.IndexOf(' ');
            string body = (i >= 0 ? tail.Substring(i + 1) : tail).TrimStart();
            if (body.StartsWith("C")) return true;
            if (body.StartsWith("F1") || body.StartsWith("F2") || body.StartsWith("F3")) return true;
            return body.IndexOf("创建主窗体") >= 0;
        }

        static bool IsPlain(string[] args)
        {
            foreach (string a in args)
                if (a.TrimStart('-', '/').ToLowerInvariant() == "plain") return true;
            return false;
        }

        /// <summary>最小窗口：不碰任何自绘控件，用来判断"环境"还是"界面代码"的问题。</summary>
        static void ShowPlainWindow(OsInfo os)
        {
            try
            {
                Boot.Mark("P1 创建最小窗口");
                Form f = new Form();
                f.Text = "LanShareKit 最小窗口测试";
                f.StartPosition = FormStartPosition.CenterScreen;
                f.Width = 620; f.Height = 420;
                TextBox tb = new TextBox();
                tb.Multiline = true;
                tb.ReadOnly = true;
                tb.ScrollBars = ScrollBars.Vertical;
                tb.Dock = DockStyle.Fill;
                tb.Font = new System.Drawing.Font("Consolas", 9f);
                tb.Text = "这是最小窗口，没有任何自绘控件。\r\n"
                        + "能看到它 = .NET 与 WinForms 在这台机器上是好的，问题出在自绘界面。\r\n\r\n"
                        + "系统：" + os.VersionText + "\r\n"
                        + "管理员：" + (Uac.IsAdmin ? "是" : "否") + "\r\n"
                        + "CLR：" + AppInfo.ClrVersion + "\r\n"
                        + "日志：" + Boot.Path;
                f.Controls.Add(tb);
                f.Shown += delegate { Boot.Mark("P2 最小窗口已显示"); };
                Boot.Mark("P3 进入消息循环");
                Application.Run(f);
                Boot.Mark("P4 最小窗口关闭");
            }
            catch (Exception ex)
            {
                Boot.Mark("!! 最小窗口异常：{0}", ex);
                MessageBox.Show("最小窗口都起不来，说明是环境问题：\n" + ex.Message + "\n\n" + Boot.Path,
                    AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>只读/无副作用模式：不需要管理员，也不提权。</summary>
        static bool IsReadOnly(string[] args)
        {
            if (args.Length == 0) return false;
            string a = args[0].ToLowerInvariant().TrimStart('-', '/');
            if (a == "plain") return true;
            if (a == "diagout") return true;
            return a == "diag" || a == "diagnose" || a == "?" || a == "help" || a == "h";
        }

        static bool IsHelp(string[] args)
        {
            if (args.Length == 0) return false;
            string a = args[0].ToLowerInvariant().TrimStart('-', '/');
            return a == "?" || a == "help" || a == "h";
        }

        static void PrintHelp()
        {
            string h =
@"局域网共享助手 " + AppInfo.Version + @"  （Win7 / Win10 / Win11）

用法：
  LanShareKit.exe                       打开图形界面（推荐）
  LanShareKit.exe -safe                 打开界面但跳过启动自动诊断（排查用）
  LanShareKit.exe -plain                只开一个最小窗口，测环境（不需要管理员）
  LanShareKit.exe -safeui               直接用安全界面（原生控件，不碰自绘）
  LanShareKit.exe -diag                 只诊断，打印报告（不需要管理员）
  LanShareKit.exe -diagnose             同上，并把报告存到 logs\
  LanShareKit.exe -fix all              一键修复（发现+共享+按系统补 SMB）
  LanShareKit.exe -fix discovery        只修网络发现
  LanShareKit.exe -fix share            只修文件和打印机共享
  LanShareKit.exe -fix guest            允许来宾访问（会关闭密码保护）
  LanShareKit.exe -fix noguest          关闭来宾访问
  LanShareKit.exe -fix smb1             启用 SMB1 兼容（访问老设备）
  LanShareKit.exe -fix signing          关闭 SMB 强制签名（Win11 24H2 老 NAS）
  LanShareKit.exe -fix netbios          启用 NetBIOS over TCP/IP
  LanShareKit.exe -fix smb1 -guest      all 之外可再叠加 guest
  LanShareKit.exe -share -path <目录> [-name <共享名>] [-mode account|everyone]
                        [-user <账号> -pwd <密码|->] [-ro] [-guest]
                        用 -pwd - 时从标准输入读密码，不留在进程列表里
  LanShareKit.exe -delshare -name <共享名>
  LanShareKit.exe -shares               列出共享
  LanShareKit.exe -cleancreds           清空网络凭据缓存
  LanShareKit.exe -rollback [-deleteaccounts]
  LanShareKit.exe -report <输出目录>    诊断并存报告

退出码：0 成功 / 1 异常 / 2 参数错误 / 3 部分失败
所有改动都会写入 logs\journal-*.tsv，可随时 -rollback 还原。";
            Console.WriteLine(h);
        }

        static int Cli(string[] args, OsInfo os)
        {
            string cmd = args[0].ToLowerInvariant().TrimStart('-', '/');

            if (cmd == "diag" || cmd == "diagnose" || cmd == "report")
            {
                List<Check> list = Diag.Run(os);
                string text = Diag.ToText(list, os);
                Console.WriteLine(text);
                if (cmd != "diag")
                {
                    string dir = cmd == "report" && args.Length > 1 ? args[1] : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reports");
                    Diag.SaveReport(dir, list, os);
                }
                return Diag.Count(list, Check.Fail) > 0 ? 3 : 0;
            }

            if (cmd == "fix")
            {
                if (args.Length < 2) { PrintHelp(); return 2; }
                string what = args[1].ToLowerInvariant();
                bool guest = Array.IndexOf(args, "-guest") >= 0;
                List<Fixes.Result> r = new List<Fixes.Result>();
                if (what == "all")
                    r = Fixes.All(os, guest, false);
                else if (what == "discovery") r.Add(Fixes.Discovery(os));
                else if (what == "share" || what == "sharing") r.Add(Fixes.Sharing(os));
                else if (what == "guest") r.Add(Fixes.GuestAccess(os, true));
                else if (what == "noguest") r.Add(Fixes.GuestAccess(os, false));
                else if (what == "smb1") r.Add(Fixes.Smb1Compat(os));
                else if (what == "signing") r.Add(Fixes.SigningCompat(os));
                else if (what == "netbios") r.Add(Fixes.Netbios(os));
                else { Console.WriteLine("未知修复项：" + what); PrintHelp(); return 2; }
                Console.WriteLine(Fixes.ToText(r));
                bool allOk = true;
                foreach (Fixes.Result x in r) if (!x.Ok) allOk = false;
                return allOk ? 0 : 3;
            }

            if (cmd == "shares")
            {
                List<ShareInfo> s = ShareOps.List();
                if (s.Count == 0) Console.WriteLine("（没有共享）");
                foreach (ShareInfo i in s) Console.WriteLine(i.Display);
                return 0;
            }

            if (cmd == "share")
            {
                Dictionary<string, string> kv = Parse(args);
                string path = Get(kv, "path"), name = Get(kv, "name");
                string mode = Get(kv, "mode"); if (mode.Length == 0) mode = "account";
                string user = Get(kv, "user"), pwd = Get(kv, "pwd");
                if (pwd == "-")
                {
                    pwd = ReadSecret();
                    if (pwd.Length == 0) { Console.WriteLine("密码为空，已取消。"); return 2; }
                }
                bool ro = kv.ContainsKey("ro");
                if (path.Length == 0) { Console.WriteLine("缺少 -path"); return 2; }
                if (name.Length == 0) name = ShareOps.SuggestName(path);
                string err;
                bool ok = ShareOps.Create(path, name, mode, user, pwd, ro, out err);
                if (!ok) { Console.WriteLine("失败：" + err); return 1; }
                Console.WriteLine("访问地址：" + ShareOps.AccessHint(name));
                return 0;
            }

            if (cmd == "delshare")
            {
                Dictionary<string, string> kv = Parse(args);
                string name = Get(kv, "name");
                if (name.Length == 0) { Console.WriteLine("缺少 -name"); return 2; }
                return ShareOps.Delete(name) ? 0 : 1;
            }

            if (cmd == "cleancreds")
            {
                List<string> targets = new List<string>();
                foreach (string raw in Creds.List().Replace("\r", "").Split('\n'))
                {
                    string line = raw.Trim();
                    if (Txt.Has(line, "Target:") || Txt.Has(line, "目标:"))
                    {
                        string t = Txt.Value(line);
                        if (t.Length > 0) targets.Add(t);
                    }
                }
                if (targets.Count == 0) { Console.WriteLine("没有缓存任何网络凭据。"); return 0; }
                int n = 0;
                foreach (string t in targets) if (Creds.Clear(t)) n++;
                Console.WriteLine(string.Format("已清理 {0}/{1} 条网络凭据。", n, targets.Count));
                return n == targets.Count ? 0 : 3;
            }

            if (cmd == "rollback")
            {
                string file = Journal.Latest(AppDomain.CurrentDomain.BaseDirectory);
                if (file.Length == 0) { Console.WriteLine("没有可回滚的账本"); return 1; }
                bool del = Array.IndexOf(args, "-deleteaccounts") >= 0;
                int n = Journal.Rollback(file, del);
                return n > 0 ? 0 : 3;
            }

            PrintHelp();
            return 2;
        }

        /// <summary>交互读密码：有真控制台时逐字符读且不回显，管道/重定向时退回读一行。</summary>
        static string ReadSecret()
        {
            try
            {
                Console.Write("密码（输入不显示）：");
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                while (true)
                {
                    ConsoleKeyInfo k = Console.ReadKey(true);
                    if (k.Key == ConsoleKey.Enter) break;
                    if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) { sb.Length--; Console.Write("\b \b"); } continue; }
                    if (!char.IsControl(k.KeyChar)) { sb.Append(k.KeyChar); Console.Write("*"); }
                }
                Console.WriteLine();
                return sb.ToString();
            }
            catch
            {
                // 无控制台（重定向）时 ReadKey 会抛 InvalidOperationException
                try { return (Console.ReadLine() ?? "").Trim(); } catch { return ""; }
            }
        }

        static Dictionary<string, string> Parse(string[] args)
        {
            Dictionary<string, string> kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 1; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("-")) continue;
                string key = a.TrimStart('-');
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-"))
                {
                    kv[key] = args[i + 1];
                    i++;
                }
                else kv[key] = "";
            }
            return kv;
        }

        static string Get(Dictionary<string, string> kv, string key)
        {
            string v;
            return kv.TryGetValue(key, out v) ? v : "";
        }
    }
}
