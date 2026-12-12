using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Diagnostics;

namespace LanShareKit
{
    public sealed class Check
    {
        public const int Pass = 0;
        public const int Warn = 1;
        public const int Fail = 2;

        public string Group = "";
        public string Name = "";
        public int Level = Pass;
        public string Detail = "";
        public string Hint = "";

        public string LevelText
        {
            get { return Level == Pass ? "通过" : Level == Warn ? "注意" : "异常"; }
        }
    }

    /// <summary>
    /// 诊断。每一项都同时给出"当前值"和"该怎么修"，并按系统版本给出不同预期。
    /// </summary>
    public static class Diag
    {
        public static List<Check> Run(OsInfo o)
        {
            Boot.Mark("D0 诊断开始");
            List<Check> list = new List<Check>();
            Add(list, "环境", "系统版本", Check.Pass, o.VersionText, o.Profile);
            Add(list, "环境", "管理员权限", Uac.IsAdmin ? Check.Pass : Check.Fail,
                Uac.IsAdmin ? "已提权" : "当前非管理员",
                "右键 → 以管理员身份运行，否则大部分修复会失败");
            Add(list, "环境", ".NET 运行时", Check.Pass, "CLR " + AppInfo.ClrVersion,
                o.IsWin7 ? "Win7 需 .NET 4.0+；安装包内已带离线安装程序，无需联网" : "Win10/11 自带 .NET 4.8");

            Boot.Mark("D1 网络");
            // ── 网络 ──
            List<Adapter> ads = NetCfg.GetAdapters();
            Add(list, "网络", "网卡与 IP", ads.Count > 0 ? Check.Pass : Check.Fail,
                ads.Count == 0 ? "没有已启用的网卡" : DescribeAdapters(ads),
                "检查网线/无线连接，确认拿到 169.254 以外的地址");

            List<NetProfile.Entry> nets = NetProfile.FromRegistry();
            if (nets.Count == 0)
                Add(list, "网络", "网络位置", Check.Warn, "读不到网络位置", "手动到「网络和共享中心」把当前网络设为「专用」");
            else
            {
                bool anyPublic = false;
                foreach (NetProfile.Entry e in nets) if (e.Category == NetProfile.CategoryPublic) anyPublic = true;
                Add(list, "网络", "网络位置", anyPublic ? Check.Warn : Check.Pass,
                    NetProfile.Describe(nets),
                    anyPublic ? "公用网络会阻断发现与共享，点「修复网络发现」可自动改" : "");
            }

            Boot.Mark("D2 服务");
            // ── 服务 ──
            CheckService(list, o, "LanmanServer", "Server（文件共享服务）", true, true);
            CheckService(list, o, "LanmanWorkstation", "Workstation（客户端服务）", true, true);
            CheckService(list, o, "lmhosts", "TCP/IP NetBIOS Helper", true, false);
            if (o.IsWin7)
                CheckService(list, o, "Browser", "Computer Browser（Win7 发现）", true, false);
            else
                CheckService(list, o, "FDResPub", "Function Discovery 发布", true, false);
            if (o.IsModern || o.IsWin81)
            {
                CheckService(list, o, "fdPHost", "Function Discovery 主机", false, false);
                CheckService(list, o, "SSDPSRV", "SSDP Discovery", false, false);
            }
            CheckService(list, o, "Dnscache", "DNS Client", false, false);

            Boot.Mark("D3 防火墙");
            // ── 防火墙 ──
            bool known;
            // 判定口径：不认「文件和打印机共享」这种组名（各语言/各版本存法不同，Win11 24H2 存的是资源引用），
            // 只认"入站 445 到底放没放行"。这才是共享能不能通的决定因素。
            bool allow445 = Fw.PortOpenIn(445, out known);
            Add(list, "防火墙", "入站 445（共享必走）", allow445 ? Check.Pass : Check.Fail,
                known ? (allow445 ? "有放行规则" : "没有放行 445 的入站规则") : "读不到防火墙规则",
                allow445 ? "" : "一键修复 → 修复文件共享（会给 445/139/137/138 加放行规则）");

            bool k2;
            bool disc = Fw.PortOpenIn(3702, 17, out k2) || Fw.PortOpenIn(5357, 6, out k2);
            Add(list, "防火墙", "网络发现（3702/5357）", disc ? Check.Pass : Check.Warn,
                disc ? "已放行" : "未放行（不影响 \\\\IP 访问，只影响网上邻居里看到我）",
                disc ? "" : "一键修复 → 修复网络发现");

            string owner;
            bool listen = NetCfg.LocalPortListening(445, out owner);
            Add(list, "防火墙", "445 端口监听", listen ? Check.Pass : Check.Fail,
                listen ? "正在监听（PID " + owner + "）" : "无人监听 445",
                listen ? "" : "Server 服务没起来，或第三方安全软件拦截了 445");
            if (listen && owner != "4" && owner != "0")
                Add(list, "防火墙", "445 端口占用", Check.Warn, "PID " + owner + " 占用了 445",
                    "正常应为 PID 4(System)；若被其他程序占用，请在内网排查（如某些下载/代理工具）");

            Boot.Mark("D4 SMB");
            // ── SMB ──
            if (o.IsWin7 || o.IsWin8 || o.IsWin81)
                Add(list, "SMB", "SMB1（服务端）", Smb.ServerSmb1 ? Check.Pass : Check.Warn,
                    Smb.ServerSmb1 ? "已启用" : "未启用",
                    "Win7 默认可用于老设备；若只与 Win10/11 互访，保持关闭更安全");
            else
            {
                bool clientOn = Dism.Smb1ClientEnabled;
                Add(list, "SMB", "SMB1 可选功能", clientOn ? Check.Warn : Check.Pass,
                    clientOn ? "已安装（有安全风险）" : "未安装（推荐）",
                    "只有访问老 XP/NAS/老打印机时才需要：一键修复 → SMB1 兼容");
            }

            Add(list, "SMB", "SMB2/SMB3", Smb.ServerSmb2 ? Check.Pass : Check.Fail,
                Smb.ServerSmb2 ? "已启用" : "被禁用",
                "SMB2 是现代系统互访的基础，建议启用");

            if (o.IsWin11_24H2)
                Add(list, "SMB", "强制签名", Check.Warn,
                    string.Format("服务端{0} / 客户端{1}", Smb.ServerRequireSigning ? "必签" : "可选", Smb.ClientRequireSigning ? "必签" : "可选"),
                    "24H2 默认强制签名，访问老 NAS 会报错；必要时用「签名兼容」临时关闭");

            Boot.Mark("D5 兼容");
            // ── 兼容（新系统更安全带来的连带问题） ──
            Add(list, "兼容", "NTLM 身份验证", Compat.NtlmRestricted ? Check.Warn : Check.Pass,
                Compat.NtlmRestricted ? "被限制/阻止" : "放行",
                Compat.NtlmRestricted ? "24H2 上用 IP 访问老设备、或对方是 Win7/NAS 时会「拒绝访问」；到「老设备兼容…」里放行" : "");
            Add(list, "兼容", "远程管理员访问", Compat.RemoteAdminAllowed ? Check.Pass : Check.Warn,
                Compat.RemoteAdminAllowed ? "已放行（LocalAccountTokenFilterPolicy=1）" : "被 UAC 远程限制",
                Compat.RemoteAdminAllowed ? "" : "访问 \\\\IP\\C$ 报拒绝访问时，到「老设备兼容…」里放行");
            Add(list, "兼容", "打印共享 RPC", Compat.PrinterRpcCompat ? Check.Pass : Check.Warn,
                Compat.PrinterRpcCompat ? "兼容模式（不强制加密）" : "强制加密",
                Compat.PrinterRpcCompat ? "" : "连接共享打印机报 0x0000011b 时，到「老设备兼容…」里开打印兼容");
            Add(list, "兼容", "服务端强制加密", Compat.ServerEncryptRequired ? Check.Warn : Check.Pass,
                Compat.ServerEncryptRequired ? "已要求加密" : "未强制",
                Compat.ServerEncryptRequired ? "Win7/老 NAS 会连不上本机共享，可在「老设备兼容…」里关掉" : "");

            // 别人用 \\电脑名 打不开、用 \\IP 能打开，是最常见的"以为共享坏了"之一
            int nameLevel = Check.Pass;
            string nameDetail = Environment.MachineName + " 可解析";
            try
            {
                System.Net.IPAddress[] addrs = System.Net.Dns.GetHostAddresses(Environment.MachineName);
                if (addrs == null || addrs.Length == 0)
                { nameLevel = Check.Warn; nameDetail = "本机名解析不到地址"; }
                else nameDetail = Environment.MachineName + " → " + addrs[0].ToString();
            }
            catch { nameLevel = Check.Warn; nameDetail = "本机名解析失败"; }
            Add(list, "兼容", "本机名解析", nameLevel, nameDetail,
                nameLevel == Check.Pass ? "" : "用 \\\\IP 能访问、用 \\\\电脑名 不行，就是这个原因：启用 NetBIOS，或在对方的 hosts 里写一条");

            int maps = Compat.Mappings().Count;
            Add(list, "兼容", "网络连接与凭据", maps > 3 ? Check.Warn : Check.Pass,
                maps + " 条已连接映射",
                maps > 3 ? "映射过多容易触发 1219；用「清理多连接」一次断开" : "");

            Boot.Mark("D6 账号");
            // ── 账号 ──
            bool guest = Nat.GuestActive;
            Add(list, "账号", "Guest 账号", guest ? Check.Warn : Check.Pass,
                guest ? "已启用" : "已停用（推荐）",
                guest ? "免密共享才需要它；能设专用账号就不要开 Guest" : "");

            Add(list, "账号", "来宾认证（客户端）", Smb.AllowInsecureGuestAuth ? Check.Warn : Check.Pass,
                Smb.AllowInsecureGuestAuth ? "允许" : "禁止（推荐）",
                "若访问老 NAS 报「组织的安全策略阻止未经身份验证的来宾访问」，需临时允许");

            Add(list, "账号", "密码保护的共享", Smb.BlankPasswordBlocked ? Check.Pass : Check.Warn,
                Smb.BlankPasswordBlocked ? "开启（需账号密码）" : "关闭（允许空密码）",
                "能设账号就不要关它");

            int lm = Smb.LmCompatibility;
            Add(list, "账号", "LAN Manager 身份验证级别", lm >= 3 || lm < 0 ? Check.Pass : Check.Warn,
                lm < 0 ? "系统默认" : lm.ToString(CultureInfo.InvariantCulture),
                "老设备互访通常需要 ≥3；过低的 0/1/2 会明文传密码");

            Boot.Mark("D7 其它（WMI/名称解析）");
            // ── 其它 ──
            int nb = 0;
            foreach (Adapter a in ads)
                if (a.NetbiosMode == "0" || a.NetbiosMode == "1") nb++;
            Add(list, "其它", "NetBIOS over TCP/IP", nb > 0 ? Check.Pass : Check.Warn,
                nb + " 块网卡为默认/启用",
                "仅当对方只能靠计算机名访问（无 DNS）时才需要；一键修复 → NetBIOS");

            List<ShareInfo> shares = ShareOps.List();
            Add(list, "其它", "现有共享", Check.Pass, shares.Count + " 个", shares.Count == 0 ? "还没有共享，可用「新建共享」" : "");

            string creds = Creds.List();
            int credCount = 0;
            foreach (string line in creds.Replace("\r", "").Split('\n'))
                if (Txt.Has(line, "Target:") || Txt.Has(line, "目标:")) credCount++;
            Add(list, "其它", "已保存的网络凭据", credCount > 2 ? Check.Warn : Check.Pass,
                credCount + " 条",
                credCount > 2 ? "旧凭据会导致「密码错误」，可用「清理凭据」清空后重连" : "");

            Add(list, "其它", "主机名", Check.Pass, Environment.MachineName,
                "局域网重名会导致 0xA000001 错误");
            Boot.Mark("D8 电源");
            // ── 电源 ──
            bool sleeps = !PowerOps.SleepDisabled;
            Add(list, "其它", "共享期间防睡眠", sleeps ? Check.Warn : Check.Pass,
                PowerOps.Describe(),
                sleeps ? "电脑一睡眠共享就断，点「共享时保持不休眠」" : "");

            Boot.Mark("D9 诊断结束，共 {0} 项", list.Count);
            return list;
        }

        /// <summary>把诊断结果写成 TSV，供子进程返回给界面。</summary>
        public static void WriteTo(string path, OsInfo o)
        {
            List<Check> list = Run(o);
            StringBuilder sb = new StringBuilder();
            foreach (Check c in list)
                sb.AppendLine(string.Join("\t", new string[] {
                    c.Level.ToString(), Flat(c.Group), Flat(c.Name), Flat(c.Detail), Flat(c.Hint) }));
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        static string Flat(string v)
        {
            if (v == null) return "";
            return v.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
        }

        static List<Check> Parse(string path)
        {
            List<Check> list = new List<Check>();
            if (!File.Exists(path)) return list;
            foreach (string ln in File.ReadAllLines(path))
            {
                if (ln.Length == 0) continue;
                string[] f = ln.Split('\t');
                if (f.Length < 3) continue;
                Check c = new Check();
                int lv;
                c.Level = int.TryParse(f[0], out lv) ? lv : Check.Warn;
                c.Group = f[1];
                c.Name = f[2];
                c.Detail = f.Length > 3 ? f[3] : "";
                c.Hint = f.Length > 4 ? f[4] : "";
                list.Add(c);
            }
            return list;
        }

        /// <summary>
        /// 在**子进程**里跑诊断。WMI / NetworkListManager 这类 COM 调用偶尔会直接把进程打崩
        /// （原生访问违例，托管 catch 抓不住），放到子进程里跑，界面就不会陪着一起死。
        /// </summary>
        public static List<Check> RunIsolated(OsInfo o, out string why)
        {
            why = "";
            string tmp = Path.Combine(Path.GetTempPath(), "lsk-diag-" + Guid.NewGuid().ToString("N") + ".tsv");
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Uac.SelfPath, "-diagout " + Uac.Quote(tmp));
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(60000))
                    {
                        try { p.Kill(); } catch { }
                        why = "诊断子进程 60 秒没结束（多半卡在 WMI 查询），已中断。";
                        Boot.Mark("诊断子进程超时");
                        return null;
                    }
                    Boot.Mark("诊断子进程退出，码={0}", p.ExitCode);
                    if (p.ExitCode != 0)
                    {
                        why = "诊断子进程异常退出（退出码 " + p.ExitCode + "），多半是 WMI/网络组件在这台机器上崩了。";
                        return null;
                    }
                }
                List<Check> list = Parse(tmp);
                if (list.Count == 0)
                {
                    why = "诊断子进程没有返回任何结果。";
                    return null;
                }
                return list;
            }
            catch (Exception ex)
            {
                why = "无法启动诊断子进程：" + ex.Message;
                return null;
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        /// <summary>
        /// mustRun=true 表示这个服务本该常驻（Server/Workstation）；
        /// 其余是"触发启动"型（lmhosts / FDResPub / fdPHost / SSDPSRV），
        /// 平时停着很正常，被调用时会自己起来，不能因为没跑就报异常。
        /// </summary>
        static void CheckService(List<Check> list, OsInfo o, string svc, string label, bool important, bool mustRun)
        {
            Svc.Info i = Svc.Query(svc);
            if (i == null)
            {
                list.Add(new Check { Group = "服务", Name = label, Level = Check.Warn, Detail = "该系统无此服务", Hint = "" });
                return;
            }
            bool running = string.Equals(i.State, "Running", StringComparison.OrdinalIgnoreCase);
            bool disabled = string.Equals(i.StartMode, "Disabled", StringComparison.OrdinalIgnoreCase);

            int lvl;
            string hint;
            if (disabled)
            {
                lvl = important ? Check.Fail : Check.Warn;
                hint = "服务被禁用，一键修复会改回可用并启动";
            }
            else if (running)
            {
                lvl = Check.Pass;
                hint = "";
            }
            else if (mustRun)
            {
                lvl = important ? Check.Fail : Check.Warn;
                hint = "常驻服务没在跑，一键修复会启动它";
            }
            else
            {
                lvl = Check.Warn;
                hint = "触发启动型服务，平时停着属正常，被调用时会自己起";
            }

            Add(list, "服务", label, lvl,
                string.Format("{0} / {1}", StateText(i.State), ModeText(i.StartMode)), hint);
        }

        static string StateText(string s)
        {
            if (Txt.Has(s, "Running")) return "运行中";
            if (Txt.Has(s, "Stopped")) return "已停止";
            return s;
        }

        static string ModeText(string s)
        {
            if (Txt.Has(s, "Auto")) return "自动";
            if (Txt.Has(s, "Manual")) return "手动";
            if (Txt.Has(s, "Disabled")) return "禁用";
            return s;
        }

        static string DescribeAdapters(List<Adapter> ads)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Adapter a in ads)
            {
                if (sb.Length > 0) sb.Append("；");
                sb.Append(a.Ip);
                if (!string.IsNullOrEmpty(a.Mask)) sb.Append("/").Append(a.Mask);
                if (a.Dhcp) sb.Append("(DHCP)");
            }
            return sb.ToString();
        }

        static void Add(List<Check> list, string group, string name, int level, string detail, string hint)
        {
            Check c = new Check();
            c.Group = group;
            c.Name = name;
            c.Level = level;
            c.Detail = detail ?? "";
            c.Hint = hint ?? "";
            list.Add(c);
        }

        public static int Count(List<Check> list, int level)
        {
            int n = 0;
            foreach (Check c in list) if (c.Level == level) n++;
            return n;
        }

        public static string ToText(List<Check> list, OsInfo o)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("════════════════════════════════════════════════");
            sb.AppendLine("  " + AppInfo.Title + "  诊断报告");
            sb.AppendLine("  时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("  机器：" + Environment.MachineName + "（" + o.VersionText + "）");
            sb.AppendLine("  " + o.Profile);
            sb.AppendLine("────────────────────────────────────────────────");
            sb.AppendLine(string.Format("  通过 {0} 项 / 注意 {1} 项 / 异常 {2} 项",
                Count(list, Check.Pass), Count(list, Check.Warn), Count(list, Check.Fail)));
            sb.AppendLine("════════════════════════════════════════════════");
            string group = "";
            foreach (Check c in list)
            {
                if (c.Group != group)
                {
                    group = c.Group;
                    sb.AppendLine();
                    sb.AppendLine("【" + group + "】");
                }
                sb.AppendLine(string.Format("  [{0}] {1}：{2}", c.LevelText, c.Name, c.Detail));
                if (c.Level != Check.Pass && c.Hint.Length > 0) sb.AppendLine("        → " + c.Hint);
            }
            sb.AppendLine();
            sb.AppendLine("  日志：" + Log.FilePath);
            sb.AppendLine("  账本：" + Journal.CurrentPath);
            return sb.ToString();
        }

        public static string SaveReport(string dir, List<Check> list, OsInfo o)
        {
            try
            {
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "report-" + Log.Stamp() + ".txt");
                File.WriteAllText(path, ToText(list, o), new UTF8Encoding(true));
                Log.Ok("诊断报告已保存：{0}", path);
                return path;
            }
            catch (Exception ex) { Log.Warn("保存报告失败：{0}", ex.Message); return ""; }
        }
    }
}
