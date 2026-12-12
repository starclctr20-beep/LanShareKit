using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace LanShareKit
{
    // ═══════════════════════════════════════════════════════════════════════
    //  Log
    // ═══════════════════════════════════════════════════════════════════════

    public static class Log
    {
        public static string Dir = "";
        public static string FilePath = "";
        public static Action<string> Sink;
        static readonly object Gate = new object();
        static bool _inited;

        public static void Init(string rootDir)
        {
            if (_inited) return;
            _inited = true;
            try
            {
                Dir = Path.Combine(rootDir, "logs");
                Directory.CreateDirectory(Dir);
            }
            catch
            {
                try
                {
                    Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LanShareKit");
                    Directory.CreateDirectory(Dir);
                }
                catch { Dir = Path.GetTempPath(); }
            }
            FilePath = Path.Combine(Dir, "run-" + Stamp() + ".log");
            try { File.WriteAllText(FilePath, "", new UTF8Encoding(true)); } catch { }
            Info("=== {0} 启动 ===", AppInfo.FullVersion);
            Info("CLR {0} / 管理员: {1}", AppInfo.ClrVersion, Uac.IsAdmin ? "是" : "否");
        }

        public static string Stamp()
        {
            return DateTime.Now.ToString("yyyyMMdd-HHmmss");
        }

        static void Write(string level, string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + " [" + level + "] " + msg;
            lock (Gate)
            {
                try { if (FilePath.Length > 0) File.AppendAllText(FilePath, line + Environment.NewLine, new UTF8Encoding(true)); }
                catch { }
                Action<string> s = Sink;
                if (s != null) { try { s(line); } catch { } }
            }
        }

        public static void Info(string fmt, params object[] a) { Write("INFO", Fmt(fmt, a)); }
        public static void Ok(string fmt, params object[] a) { Write(" OK ", Fmt(fmt, a)); }
        public static void Warn(string fmt, params object[] a) { Write("WARN", Fmt(fmt, a)); }
        public static void Err(string fmt, params object[] a) { Write("FAIL", Fmt(fmt, a)); }
        public static void Step(string fmt, params object[] a) { Write("STEP", Fmt(fmt, a)); }

        static string Fmt(string fmt, object[] a)
        {
            if (a == null || a.Length == 0) return fmt;
            try { return string.Format(CultureInfo.CurrentCulture, fmt, a); }
            catch { return fmt; }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  进程调用（异步读，避免管道死锁）
    // ═══════════════════════════════════════════════════════════════════════

    public static class Shell
    {
        public static int Run(string exe, string args, out string output)
        {
            return Run(exe, args, out output, 120000);
        }

        public static int Run(string exe, string args, out string output, int timeoutMs)
        {
            StringBuilder sb = new StringBuilder();
            output = "";
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            int code = -1;
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e)
                    { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                    { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        lock (sb) sb.AppendLine("[超时] 命令未在 " + timeoutMs + "ms 内结束");
                        code = -2;
                    }
                    else
                    {
                        try { p.WaitForExit(); } catch { }
                        code = p.ExitCode;
                    }
                }
            }
            catch (Exception ex)
            {
                lock (sb) sb.AppendLine("[异常] " + ex.Message);
                code = -3;
            }
            lock (sb) output = sb.ToString();
            return code;
        }

        /// <summary>只关心成功与否，失败时把输出记进日志。</summary>
        public static bool Ok(string exe, string args, params object[] fmt)
        {
            string outp;
            int rc = Run(exe, args, out outp);
            if (rc != 0) Log.Warn("命令失败({0}) {1} {2} → {3}", rc, exe, args, (outp ?? "").Trim());
            return rc == 0;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  文本工具
    // ═══════════════════════════════════════════════════════════════════════

    public static class Txt
    {
        public static bool Has(string s, string token)
        {
            return s != null && s.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool HasAny(string s, params string[] tokens)
        {
            foreach (string t in tokens) if (Has(s, t)) return true;
            return false;
        }

        public static string Trim(string s) { return s == null ? "" : s.Trim(); }

        public static string Value(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int i = s.IndexOf(':');
            if (i < 0) return s.Trim();
            return s.Substring(i + 1).Trim();
        }

        /// <summary>从 netsh 输出里取指定键的值（本地化键名请同时传中英文）。</summary>
        public static string Pick(string output, params string[] keys)
        {
            if (string.IsNullOrEmpty(output)) return "";
            string[] lines = output.Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                foreach (string k in keys)
                {
                    if (line.StartsWith(k, StringComparison.OrdinalIgnoreCase))
                    {
                        string v = line.Substring(k.Length).TrimStart(' ', '\t', ':', '：');
                        return v.Trim();
                    }
                }
            }
            return "";
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  提权
    // ═══════════════════════════════════════════════════════════════════════

    public static class Uac
    {
        /// <summary>当前 exe 的完整路径（提权重启时用，别用相对路径）。</summary>
        public static string SelfPath
        {
            get
            {
                try
                {
                    using (Process p = Process.GetCurrentProcess())
                        return p.MainModule.FileName;
                }
                catch
                {
                    try { return System.Windows.Forms.Application.ExecutablePath; }
                    catch { return ""; }
                }
            }
        }

        public static bool IsAdmin
        {
            get
            {
                try
                {
                    WindowsIdentity id = WindowsIdentity.GetCurrent();
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
                catch { return false; }
            }
        }

        /// <summary>把参数拼成命令行（MS 标准：引号前 2N+1 个反斜杠，结尾 2N 个）。</summary>
        public static string Quote(string a)
        {
            if (a == null) return "\"\"";
            StringBuilder sb = new StringBuilder("\"");
            int bs = 0;
            foreach (char c in a)
            {
                if (c == '\\') { bs++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', bs * 2 + 1);
                    sb.Append('"');
                    bs = 0;
                    continue;
                }
                if (bs > 0) { sb.Append('\\', bs); bs = 0; }
                sb.Append(c);
            }
            if (bs > 0) sb.Append('\\', bs * 2);
            sb.Append('"');
            return sb.ToString();
        }

        public static bool Relaunch(string[] args)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                foreach (string a in args)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(Quote(a));
                }
                ProcessStartInfo psi = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, sb.ToString());
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process p = Process.Start(psi);
                return p != null;
            }
            catch (Exception ex) { Log.Err("请求管理员权限失败：{0}", ex.Message); return false; }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  注册表
    // ═══════════════════════════════════════════════════════════════════════

    public static class Reg
    {
        public const string Lsa = @"SYSTEM\CurrentControlSet\Control\Lsa";
        public const string LsaProv = @"SYSTEM\CurrentControlSet\Control\Lsa\MSV1_0";
        public const string ServerParams = @"SYSTEM\CurrentControlSet\Services\LanmanServer\Parameters";
        public const string WorkstationParams = @"SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters";
        public const string ClientPolicy = @"SOFTWARE\Policies\Microsoft\Windows\LanmanWorkstation";
        public const string NetListProfiles = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\Profiles";
        public const string Tcpip = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";

        public static object Read(string path, string name, out RegistryValueKind kind)
        {
            kind = RegistryValueKind.Unknown;
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path, false))
                {
                    if (k == null) return null;
                    kind = k.GetValueKind(name);
                    return k.GetValue(name);
                }
            }
            catch { return null; }
        }

        public static int ReadInt(string path, string name, int def)
        {
            RegistryValueKind k;
            object v = Read(path, name, out k);
            if (v == null) return def;
            try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); }
            catch { return def; }
        }

        public static string ReadStr(string path, string name, string def)
        {
            RegistryValueKind k;
            object v = Read(path, name, out k);
            return v == null ? def : v.ToString();
        }

        public static bool Exists(string path, string name)
        {
            RegistryValueKind k;
            object v = Read(path, name, out k);
            return v != null;
        }

        /// <summary>写 DWORD；调用方负责先 Journal。</summary>
        public static bool SetDword(string path, string name, int value)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.CreateSubKey(path))
                {
                    if (k == null) return false;
                    k.SetValue(name, value, RegistryValueKind.DWord);
                }
                return true;
            }
            catch (Exception ex) { Log.Err("写注册表失败 {0}\\{1}: {2}", path, name, ex.Message); return false; }
        }

        public static bool SetString(string path, string name, string value)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.CreateSubKey(path))
                {
                    if (k == null) return false;
                    k.SetValue(name, value, RegistryValueKind.String);
                }
                return true;
            }
            catch (Exception ex) { Log.Err("写注册表失败 {0}\\{1}: {2}", path, name, ex.Message); return false; }
        }

        public static bool Delete(string path, string name)
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path, true))
                {
                    if (k == null) return true;
                    k.DeleteValue(name, false);
                }
                return true;
            }
            catch (Exception ex) { Log.Err("删注册表值失败 {0}\\{1}: {2}", path, name, ex.Message); return false; }
        }

        /// <summary>带账本的写入：旧值先记账，再写。old 为 ABSENT 表示原本不存在。</summary>
        public static bool JournaledDword(string path, string name, int value)
        {
            RegistryValueKind kind;
            object old = Read(path, name, out kind);
            Journal.Add("REG", path, name, "DWORD", old == null ? "ABSENT" : old.ToString());
            return SetDword(path, name, value);
        }

        public static bool JournaledString(string path, string name, string value)
        {
            RegistryValueKind kind;
            object old = Read(path, name, out kind);
            Journal.Add("REG", path, name, "STRING", old == null ? "ABSENT" : old.ToString());
            return SetString(path, name, value);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  服务（查询走 WMI，改动走 sc.exe，兼容 Win7）
    // ═══════════════════════════════════════════════════════════════════════

    public static class Svc
    {
        public sealed class Info
        {
            public string Name = "";
            public string State = "";
            public string StartMode = "";
        }

        /// <summary>
        /// 查服务：启动类型读注册表 Start，运行状态读 sc query。
        /// 不走 Win32_Service —— WMI 在部分机器上会原生崩，整个进程跟着没。
        /// </summary>
        public static Info Query(string name)
        {
            try
            {
                string key = @"SYSTEM\CurrentControlSet\Services\" + name;
                if (!Reg.Exists(key, "Start")) return null;
                int st = Reg.ReadInt(key, "Start", 3);
                Info i = new Info();
                i.Name = name;
                i.StartMode = st == 4 ? "Disabled" : st == 2 ? "Auto" : (st <= 1 ? "Boot" : "Manual");
                i.State = RunningRaw(name) ? "Running" : "Stopped";
                return i;
            }
            catch (Exception ex) { Log.Warn("查询服务 {0} 失败：{1}", name, ex.Message); }
            return null;
        }

        public static bool Exists(string name) { return Query(name) != null; }

        static bool RunningRaw(string name)
        {
            string outp;
            if (Shell.Run("sc.exe", "query \"" + name + "\"", out outp, 20000) != 0) return false;
            return outp.IndexOf("RUNNING", StringComparison.OrdinalIgnoreCase) >= 0
                && outp.IndexOf("STOPPED", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static bool Running(string name)
        {
            Info i = Query(name);
            return i != null && string.Equals(i.State, "Running", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>把 WMI 的 StartMode 转成 sc 的写法。</summary>
        public static string ScMode(string wmiMode)
        {
            if (string.Equals(wmiMode, "Auto", StringComparison.OrdinalIgnoreCase)) return "auto";
            if (string.Equals(wmiMode, "Manual", StringComparison.OrdinalIgnoreCase)) return "demand";
            if (string.Equals(wmiMode, "Disabled", StringComparison.OrdinalIgnoreCase)) return "disabled";
            return "demand";
        }

        public static string ScModeText(string scMode)
        {
            if (scMode == "auto") return "自动";
            if (scMode == "demand") return "手动";
            if (scMode == "disabled") return "禁用";
            return scMode;
        }

        public static void Config(string name, string scMode)
        {
            string outp;
            Shell.Run("sc.exe", "config \"" + name + "\" start= " + scMode, out outp);
        }

        public static bool Start(string name)
        {
            string outp;
            int rc = Shell.Run("sc.exe", "start \"" + name + "\"", out outp);
            if (rc != 0 && !Txt.HasAny(outp, "1056", "already", "已启动"))
            {
                Log.Warn("启动服务 {0} 失败：{1}", name, FirstLine(outp));
                return false;
            }
            return Running(name);
        }

        public static void Stop(string name)
        {
            string outp;
            Shell.Run("sc.exe", "stop \"" + name + "\"", out outp);
        }

        /// <summary>确保服务：自动启动 + 正在运行；把原状态记进账本。</summary>
        public static bool Ensure(string name) { return Ensure(name, false); }

        /// <summary>
        /// keepStartMode=true：只保证能起来，不改启动类型（触发启动型服务改自动后会"自动但停止"，
        /// 反而一直显示异常）。被禁用时退回到「手动」。
        /// </summary>
        public static bool Ensure(string name, bool keepStartMode)
        {
            Info i = Query(name);
            if (i == null) { Log.Warn("服务 {0} 不存在（该系统没有此服务，已跳过）", name); return false; }
            Journal.Add("SVC", name, ScMode(i.StartMode), "", "");
            bool auto = string.Equals(i.StartMode, "Auto", StringComparison.OrdinalIgnoreCase);
            bool disabled = string.Equals(i.StartMode, "Disabled", StringComparison.OrdinalIgnoreCase);
            if (keepStartMode)
            {
                // 触发启动型：被禁用就恢复到「手动」；被设成「自动」也改回来
                // （自动但随时停止＝永远显示异常，属于自己给自己挖坑）
                if (disabled || auto) Config(name, "demand");
            }
            else if (!auto) Config(name, "auto");
            if (!string.Equals(i.State, "Running", StringComparison.OrdinalIgnoreCase))
            {
                if (!Start(name)) return false;
            }
            else Log.Info("服务 {0} 已在运行", name);
            return true;
        }

        public static void Restart(string name)
        {
            Stop(name);
            for (int i = 0; i < 20 && Running(name); i++) System.Threading.Thread.Sleep(250);
            Start(name);
        }

        public static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string[] a = s.Replace("\r", "").Split('\n');
            foreach (string l in a) if (l.Trim().Length > 0) return l.Trim();
            return "";
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  防火墙
    // ═══════════════════════════════════════════════════════════════════════

    public static class Fw
    {
        public static bool RuleExists(string ruleName)
        {
            string outp;
            int rc = Shell.Run("netsh", "advfirewall firewall show rule name=\"" + ruleName + "\"", out outp);
            // netsh 找不到规则时返回 1；rc==0 再粗查一次输出表头，防止被重定向/编码问题骗过
            return rc == 0 && (Txt.HasAny(outp, "----", "规则", "Rule") || Txt.Has(outp, ruleName));
        }

        /// <summary>只对「专用/域」放行，绝不碰「公用」网络。</summary>
        public static bool AddPortRule(string ruleName, string proto, int port)
        {
            bool existed = RuleExists(ruleName);
            Journal.Add("FW", ruleName, existed ? "1" : "0", "", "");
            if (existed) { Log.Info("防火墙规则已存在，保持原样：{0}", ruleName); return true; }
            string outp;
            int rc = Shell.Run("netsh", string.Format(
                "advfirewall firewall add rule name=\"{0}\" dir=in action=allow protocol={1} localport={2} profile=private,domain enable=yes",
                ruleName, proto, port), out outp);
            if (rc != 0) { Log.Warn("添加防火墙规则失败：{0}", Svc.FirstLine(outp)); return false; }
            Log.Ok("已放行 {0}/TCP-{1}（仅专用/域网络）", ruleName, port);
            return true;
        }

        public static void DeleteRule(string ruleName)
        {
            string outp;
            Shell.Run("netsh", "advfirewall firewall delete rule name=\"" + ruleName + "\"", out outp);
        }

        static readonly string[] FwRuleKeys = new string[]
        {
            @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules",
            @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\StandardProfile\FirewallRules",
            @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\DomainProfile\FirewallRules",
            @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\PublicProfile\FirewallRules"
        };

        static int RuleCount = 0;

        /// <summary>判断一条规则的 Group 字段是否等于 group（后面必须跟 | 或结束）。</summary>
        static bool IsInGroup(string data, string group)
        {
            if (string.IsNullOrEmpty(data)) return false;
            string key = "Group=" + group;
            int i = data.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            while (i >= 0)
            {
                int end = i + key.Length;
                if (end >= data.Length || data[end] == '|') return true;
                i = data.IndexOf(key, i + 1, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        static bool IsDisabled(string data)
        {
            return data.IndexOf("Enable=FALSE", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string Field(string data, string key)
        {
            string pat = key + "=";
            int i = data.IndexOf(pat, StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            int st = i + pat.Length;
            int end = data.IndexOf('|', st);
            if (end < 0) end = data.Length;
            return data.Substring(st, end - st).Trim();
        }

        /// <summary>多个字段名任一对上、且值（逗号分隔的列表里）命中任一候选，就算匹配。</summary>
        static bool AnyField(string data, string[] keys, string[] vals)
        {
            foreach (string k in keys)
            {
                string v = Field(data, k);
                if (v == null || v.Length == 0) continue;
                foreach (string raw in v.Split(','))
                {
                    string t = raw.Trim();
                    foreach (string want in vals)
                        if (string.Equals(t, want, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            return false;
        }

        static bool HasField(string data, string key, string val)
        {
            string pat = key + "=";
            int i = data.IndexOf(pat, StringComparison.OrdinalIgnoreCase);
            while (i >= 0)
            {
                int st = i + pat.Length;
                int end = data.IndexOf('|', st);
                if (end < 0) end = data.Length;
                string got = data.Substring(st, end - st).Trim();
                if (string.Equals(got, val, StringComparison.OrdinalIgnoreCase)) return true;
                i = data.IndexOf(pat, end, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        /// <summary>
        /// 入站某端口是否被放行（语言无关）。不认组名、不认规则名 ——
        /// Win11 24H2 上内置规则的 Group 字段存的是资源引用，按中文名找永远找不到。
        /// </summary>
        public static bool PortOpenIn(int port, out bool known) { return PortOpenIn(port, 6, out known); }

        public static bool PortOpenIn(int port, int proto, out bool known)
        {
            known = false;
            string ps = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            foreach (string path in FwRuleKeys)
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path))
                {
                    if (k == null) continue;
                    foreach (string name in k.GetValueNames())
                    {
                        string data = Convert.ToString(k.GetValue(name));
                        if (string.IsNullOrEmpty(data)) continue;
                        known = true;
                        if (data.IndexOf("Dir=In", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (data.IndexOf("Action=Allow", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (IsDisabled(data)) continue;
                        if (HasField(data, "Active", "FALSE")) continue;
                        // 注册表里端口字段叫 LPort（不是 LocalPort），且可能是 "445,139" 这种列表
                        bool hit = AnyField(data, new string[] { "LPort", "LocalPort" },
                                            new string[] { ps, "Any", "*" });
                        if (!hit) continue;
                        string ps2 = proto.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        if (!AnyField(data, new string[] { "Protocol" },
                                      new string[] { ps2, "Any", "256" })) continue;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// 组是否放行。直接读防火墙规则注册表，不走 netsh ——
        /// 中文系统上 netsh 的字段名和"是/否"本地化各不相同，解析必翻车（v3.3.6 里就翻过）。
        /// </summary>
        public static bool GroupEnabled(string group, out bool known)
        {
            known = false;
            int total = 0, enabled = 0;
            foreach (string path in FwRuleKeys)
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path))
                {
                    if (k == null) continue;
                    foreach (string name in k.GetValueNames())
                    {
                        string data = Convert.ToString(k.GetValue(name));
                        if (!IsInGroup(data, group)) continue;
                        total++;
                        if (!IsDisabled(data)) enabled++;
                    }
                }
            }
            RuleCount = total;
            if (total == 0) return false;
            known = true;
            return enabled > 0;
        }

        /// <summary>开/关防火墙内置组规则：就地把规则的 Enable=FALSE 去掉/加上，并记账。</summary>
        public static bool SetGroup(string group, bool enable)
        {
            bool known;
            bool old = GroupEnabled(group, out known);
            Journal.Add("GROUP", group, known ? (old ? "1" : "0") : "?", "", "");

            int changed = 0;
            foreach (string path in FwRuleKeys)
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path, true))
                {
                    if (k == null) continue;
                    foreach (string name in k.GetValueNames())
                    {
                        string data = Convert.ToString(k.GetValue(name));
                        if (!IsInGroup(data, group)) continue;
                        bool off = IsDisabled(data);
                        string nd;
                        if (enable && off)
                            nd = data.Replace("|Enable=FALSE", "").Replace("Enable=FALSE", "");
                        else if (!enable && !off)
                            nd = data + "Enable=FALSE|";
                        else continue;
                        try { k.SetValue(name, nd, Microsoft.Win32.RegistryValueKind.String); changed++; }
                        catch (Exception ex) { Log.Warn("改写防火墙规则 {0} 失败：{1}", name, ex.Message); }
                    }
                }
            }

            if (changed == 0 && !known)
            {
                Log.Warn("未找到防火墙组「{0}」，可能语言包名称不同，请手动到防火墙里确认。", group);
                return false;
            }
            Log.Ok("防火墙组「{0}」已{1}（改动 {2} 条规则）", group, enable ? "放行" : "关闭", changed);
            return true;
        }

        /// <summary>按候选组名（中/英）依次尝试放行。</summary>
        public static bool AllowGroup(string kind, bool enable)
        {
            bool known = false;
            foreach (string g in OsInfo.GroupCandidates(kind))
            {
                bool k2;
                GroupEnabled(g, out k2);
                if (!k2) continue;
                known = true;
                return SetGroup(g, enable);
            }
            if (!known)
                Log.Warn("未找到防火墙组（{0}），可能该语言包名称不同，请手动确认。", kind);
            return false;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  DISM（SMB1 可选功能）
    // ═══════════════════════════════════════════════════════════════════════

    public static class Dism
    {
        public static bool Smb1ClientPresent
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\mrxsmb10"))
                        return k != null;
                }
                catch { return false; }
            }
        }

        public static bool Smb1ClientEnabled
        {
            get
            {
                try
                {
                    using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\mrxsmb10"))
                    {
                        if (k == null) return false;
                        object v = k.GetValue("Start");
                        return v != null && Convert.ToInt32(v, CultureInfo.InvariantCulture) != 4;
                    }
                }
                catch { return false; }
            }
        }

        /// <summary>启用 SMB1（客户端+服务端）。返回 true 表示已启用或无需启用。</summary>
        public static bool EnableSmb1()
        {
            Journal.Add("FEATURE", "SMB1", Dism.Smb1ClientEnabled ? "1" : "0", "", "");
            string outp;
            int rc = Shell.Run("dism.exe", "/online /enable-feature /all /featurename:SMB1Protocol /norestart", out outp, 600000);
            if (rc != 0 && rc != 3010)
            {
                Log.Warn("DISM 启用 SMB1 失败（{0}）：{1}", rc, Svc.FirstLine(outp));
                return false;
            }
            Log.Ok("已启用 SMB1 可选功能{0}（可能需重启生效）", rc == 3010 ? "，返回 3010" : "");
            return true;
        }

        public static bool DisableSmb1()
        {
            string outp;
            int rc = Shell.Run("dism.exe", "/online /disable-feature /featurename:SMB1Protocol /norestart", out outp, 600000);
            return rc == 0 || rc == 3010;
        }
    }
}
