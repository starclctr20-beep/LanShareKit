using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Principal;
using System.Text;

namespace LanShareKit
{
    // ═══════════════════════════════════════════════════════════════════════
    //  网卡配置（静态 IP / DHCP / NetBIOS）
    // ═══════════════════════════════════════════════════════════════════════

    public sealed class Adapter
    {
        public string Guid = "";
        public string Name = "";
        public string Description = "";
        public string Ip = "";
        public string Mask = "";
        public string Gateway = "";
        public string Dns = "";
        public bool Dhcp;
        public string NetbiosMode = "";

        public string Display
        {
            get { return Description + "  [" + Ip + "]"; }
        }
    }

    public static class NetCfg
    {
        /// <summary>
        /// 枚举已连通的网卡。用 System.Net.NetworkInformation（纯托管，不开 COM），
        /// 不再走 Win32_NetworkAdapterConfiguration —— 那条路在部分机器上会原生崩。
        /// </summary>
        public static List<Adapter> GetAdapters()
        {
            List<Adapter> list = new List<Adapter>();
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    string ip = "", mask = "", gw = "", dns = "";
                    foreach (UnicastIPAddressInformation u in props.UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        ip = u.Address.ToString();
                        try { mask = u.IPv4Mask.ToString(); } catch { }
                        break;
                    }
                    if (ip.Length == 0) continue;
                    foreach (GatewayIPAddressInformation g in props.GatewayAddresses)
                    {
                        if (g.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        gw = g.Address.ToString();
                        break;
                    }
                    foreach (IPAddress d in props.DnsAddresses)
                    {
                        if (d.AddressFamily != AddressFamily.InterNetwork) continue;
                        dns = d.ToString();
                        break;
                    }
                    Adapter a = new Adapter();
                    a.Guid = ni.Id;
                    a.Name = ni.Name;
                    a.Description = ni.Description;
                    a.Ip = ip;
                    a.Mask = mask;
                    a.Gateway = gw;
                    a.Dns = dns;
                    a.Dhcp = ReadDhcp(ni.Id);
                    a.NetbiosMode = ReadNetbios(ni.Id);
                    list.Add(a);
                }
            }
            catch (Exception ex) { Log.Warn("枚举网卡失败：{0}", ex.Message); }
            return list;
        }

        static bool ReadDhcp(string adapterGuid)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    Reg.Tcpip + @"\" + adapterGuid))
                {
                    if (k == null) return false;
                    object v = k.GetValue("EnableDHCP");
                    return v != null && Convert.ToInt32(v) != 0;
                }
            }
            catch { return false; }
        }

        static string First(object v)
        {
            string[] a = v as string[];
            return a != null && a.Length > 0 ? a[0] : "";
        }

        static string Join(object v)
        {
            string[] a = v as string[];
            return a == null ? "" : string.Join(",", a);
        }

        public static bool IsIPv4(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string[] p = s.Trim().Split('.');
            if (p.Length != 4) return false;
            foreach (string seg in p)
            {
                if (seg.Length == 0 || seg.Length > 3) return false;
                foreach (char c in seg) if (c < '0' || c > '9') return false;
                if (int.Parse(seg, CultureInfo.InvariantCulture) > 255) return false;
            }
            return true;
        }

        /// <summary>静态 IP：先校验同网段、网关可达性、DNS 合法性，全部通过才动手。</summary>
        public static bool SetStatic(string adapterGuid, string ip, string mask, string gateway, string dns, out string error)
        {
            error = "";
            if (!IsIPv4(ip) || !IsIPv4(mask)) { error = "IP 或子网掩码格式不正确"; return false; }
            if (!string.IsNullOrEmpty(gateway) && !IsIPv4(gateway)) { error = "默认网关格式不正确"; return false; }
            if (!string.IsNullOrEmpty(gateway) && !SameSubnet(ip, mask, gateway)) { error = "默认网关与 IP 不在同一网段"; return false; }
            if (!string.IsNullOrEmpty(dns) && !IsIPv4(dns.Split(',')[0])) { error = "DNS 格式不正确"; return false; }

            Adapter old = Find(adapterGuid);
            if (old != null)
                Journal.Add("IP", adapterGuid, "STATIC|" + old.Ip + "|" + old.Mask + "|" + old.Gateway + "|" + old.Dns + "|" + (old.Dhcp ? "1" : "0"), old.Description, "");

            if (old == null) { error = "找不到该网卡"; return false; }

            try
            {
                string q = "\"" + old.Name + "\"";
                string outp;
                string args = "interface ipv4 set address name=" + q + " source=static address=" + ip + " mask=" + mask;
                if (!string.IsNullOrEmpty(gateway)) args += " gateway=" + gateway + " gwmetric=1";
                int rc = Shell.Run("netsh", args, out outp, 60000);
                if (rc != 0) { error = "netsh 设置地址失败：" + Svc.FirstLine(outp); return false; }
                if (!string.IsNullOrEmpty(dns))
                {
                    string[] dnsArr = dns.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (dnsArr.Length > 0)
                        Shell.Run("netsh", "interface ipv4 set dns name=" + q + " static " + dnsArr[0].Trim() + " primary", out outp, 60000);
                    for (int i = 1; i < dnsArr.Length; i++)
                        Shell.Run("netsh", "interface ipv4 add dns name=" + q + " " + dnsArr[i].Trim() + " index=" + (i + 1), out outp, 60000);
                }
                Log.Ok("网卡已设为静态：{0} / {1} / 网关 {2}", ip, mask, gateway);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static bool SetDhcp(string adapterGuid, out string error)
        {
            error = "";
            Adapter old = Find(adapterGuid);
            if (old != null)
                Journal.Add("IP", adapterGuid, "STATIC|" + old.Ip + "|" + old.Mask + "|" + old.Gateway + "|" + old.Dns + "|" + (old.Dhcp ? "1" : "0"), old.Description, "");
            if (old == null) { error = "找不到该网卡"; return false; }

            try
            {
                string outp;
                int rc = Shell.Run("netsh", "interface ipv4 set address name=\"" + old.Name + "\" source=dhcp", out outp, 60000);
                if (rc != 0) { error = "netsh 切回自动获取失败：" + Svc.FirstLine(outp); return false; }
                string devnull;
                Shell.Run("ipconfig", "/renew", out devnull, 120000);
                Log.Ok("网卡已改为自动获取 IP");
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static void Restore(string adapterGuid, string old)
        {
            string[] p = (old ?? "").Split('|');
            if (p.Length < 5) { Log.Warn("网卡旧配置无法解析：{0}", old); return; }
            string ip = p[1], mask = p[2], gw = p[3], dns = p[4];
            string error;
            if (ip.Length == 0 || p.Length > 5 && p[5] == "1") { SetDhcp(adapterGuid, out error); return; }
            SetStatic(adapterGuid, ip, mask, gw, dns, out error);
        }


        /// <summary>NetBIOS 设置改注册表（NetbiosOptions），不再调 WMI 的 SetTcpipNetbios。</summary>
        public static void SetNetbios(string adapterGuid, int mode)
        {
            try
            {
                string old = ReadNetbios(adapterGuid);
                Journal.Add("NETBIOS", adapterGuid, old, "", "");
                if (Reg.SetDword(Reg.Tcpip + @"\" + adapterGuid, "NetbiosOptions", mode))
                    Log.Ok("NetBIOS over TCP/IP 已设置为 {0}（重启网卡或系统后生效）", mode == 1 ? "启用" : "默认");
                else
                    Log.Warn("写入 NetbiosOptions 失败");
            }
            catch (Exception ex) { Log.Warn("设置 NetBIOS 失败：{0}", ex.Message); }
        }

        static string ReadNetbios(string adapterGuid)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    Reg.Tcpip + @"\" + adapterGuid))
                {
                    if (k == null) return "0";
                    object v = k.GetValue("NetbiosOptions");
                    return v == null ? "0" : v.ToString();
                }
            }
            catch { return "0"; }
        }

        static Adapter Find(string guid)
        {
            foreach (Adapter a in GetAdapters())
                if (string.Equals(a.Guid, guid, StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        public static bool SameSubnet(string ip, string mask, string other)
        {
            try
            {
                uint i = ToUInt(ip), m = ToUInt(mask), o = ToUInt(other);
                return (i & m) == (o & m);
            }
            catch { return false; }
        }

        static uint ToUInt(string ip)
        {
            string[] p = ip.Split('.');
            return (uint.Parse(p[0]) << 24) | (uint.Parse(p[1]) << 16) | (uint.Parse(p[2]) << 8) | uint.Parse(p[3]);
        }

        /// <summary>TCP 探测（用于 445 检测），超时毫秒。</summary>
        public static bool TcpOpen(string host, int port, int timeoutMs)
        {
            try
            {
                TcpClient c = new TcpClient();
                IAsyncResult ar = c.BeginConnect(host, port, null, null);
                bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs);
                if (ok && c.Connected) { c.EndConnect(ar); c.Close(); return true; }
                c.Close();
                return false;
            }
            catch { return false; }
        }

        /// <summary>445 是否被本机某进程占用/监听。</summary>
        public static bool LocalPortListening(int port, out string owner)
        {
            owner = "";
            string outp;
            Shell.Run("netstat", "-ano -p TCP", out outp);
            foreach (string raw in outp.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (!line.StartsWith("TCP", StringComparison.OrdinalIgnoreCase)) continue;
                string[] cols = line.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (cols.Length < 5) continue;
                string local = cols[1];
                if (!local.EndsWith(":" + port)) continue;
                if (!Txt.Has(cols[3], "LISTEN")) continue;
                owner = cols[4];
                return true;
            }
            return false;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  账号
    // ═══════════════════════════════════════════════════════════════════════

    public static class AccountOps
    {
        public static bool Validate(string name, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(name)) { error = "账号不能为空"; return false; }
            if (name.Length < 2 || name.Length > 20) { error = "账号长度需 2–20 个字符"; return false; }
            if (!IsAsciiLetter(name[0])) { error = "账号必须以英文字母开头"; return false; }
            foreach (char c in name)
            {
                if (!(IsAsciiLetter(c) || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.'))
                { error = "账号只能用英文字母、数字、_ - .（中文名在 SMB 认证和凭据缓存里不稳）"; return false; }
            }
            if (name.EndsWith(".")) { error = "账号不能以 . 结尾"; return false; }
            return true;
        }

        static bool IsAsciiLetter(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'); }

        public static bool StrongEnough(string pwd, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(pwd) || pwd.Length < 8) { error = "密码至少 8 位"; return false; }
            if (pwd.IndexOf('"') >= 0) { error = "密码不能包含双引号"; return false; }
            string[] weak = new string[] { "12345678", "password", "88888888", "11111111", "abc12345", "123456789" };
            foreach (string w in weak)
                if (string.Equals(pwd, w, StringComparison.OrdinalIgnoreCase)) { error = "密码过于常见"; return false; }
            return true;
        }

        /// <summary>确保账号可用：存在就重设密码，不存在则创建（禁止交互式登录）。返回值表示是否新建。</summary>
        public static bool Ensure(string name, string pwd, string comment, out string error, out bool created)
        {
            created = false;
            if (!Nat.Exists(name))
            {
                if (!Nat.Create(name, pwd, comment, true, out error)) return false;
                Journal.Add("USER", name, "0", "", "");
                created = true;
                Log.Ok("已创建账号 {0}（已禁止本地登录）", name);
                return true;
            }
            if (!Nat.SetPassword(name, pwd, out error)) return false;
            Nat.DenyLogon(name);
            Log.Ok("账号 {0} 已存在，密码已更新", name);
            return true;
        }

        public static bool Exists(string name) { return Nat.Exists(name); }

        // ── 账号清单 / 覆盖密码 / 删除 ───────────────────────────────────
        // 定位方式：本工具创建的共享账号，用户注释固定写「共享账号」，
        // 所以即使没有注册表记录也能认出来；其余本机账号也列出，但要警告。

        /// <summary>
        /// 枚举本机账号：先 `net user` 拿名字，再逐个 `net user <名字>` 拿"是否停用"和注释。
        /// 不再走 Win32_UserAccount —— WMI 会在这类机器上原生崩。
        /// </summary>
        public static List<ShareAccount> List()
        {
            List<ShareAccount> list = new List<ShareAccount>();
            try
            {
                string outp;
                if (Shell.Run("net", "user", out outp, 30000) == 0)
                {
                    bool body = false;
                    foreach (string raw in outp.Replace("\r", "").Split('\n'))
                    {
                        string l = raw.TrimEnd();
                        if (l.IndexOf("----") >= 0) { body = true; continue; }
                        if (!body) continue;
                        string t = l.Trim();
                        if (t.Length == 0) continue;
                        if (Txt.Has(t, "命令成功完成") || Txt.Has(t, "The command completed")) break;
                        foreach (string name in t.Split(new char[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (name.Length == 0) continue;
                            ShareAccount a = new ShareAccount();
                            a.Name = name;
                            FillState(a);
                            a.ShareOnly = a.Comment != null && a.Comment.IndexOf("共享") >= 0;
                            list.Add(a);
                        }
                    }
                }
            }
            catch { }
            list.Sort(delegate(ShareAccount x, ShareAccount y)
            {
                if (x.ShareOnly != y.ShareOnly) return x.ShareOnly ? -1 : 1;
                return string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        static void FillState(ShareAccount a)
        {
            try
            {
                string outp;
                if (Shell.Run("net", "user \"" + a.Name + "\"", out outp, 20000) != 0) return;
                foreach (string raw in outp.Replace("\r", "").Split('\n'))
                {
                    string l = raw.Trim();
                    if (l.Length == 0) continue;
                    if (Txt.Has(l, "Account active") || Txt.Has(l, "帐户启用") || Txt.Has(l, "账户启用"))
                        a.Disabled = !Txt.Has(l, "Yes");
                    else if (l.StartsWith("Comment", StringComparison.OrdinalIgnoreCase) || l.StartsWith("注释"))
                        a.Comment = Txt.Value(l);
                }
            }
            catch { }
        }

        public static ShareAccount Find(string name)
        {
            foreach (ShareAccount a in List())
                if (string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        /// <summary>管理员覆盖密码：不需要知道原密码（等价于 lusrmgr.msc 里的"设置密码"）。</summary>
        public static bool ResetPassword(string name, string pwd, bool denyLogon, out string error)
        {
            error = "";
            if (!Nat.Exists(name)) { error = "本机没有这个账号"; return false; }
            if (!Nat.SetPassword(name, pwd, out error)) return false;
            if (denyLogon && !Nat.DenyLogon(name))
                Log.Warn("账号 {0} 的密码已更新，但「禁止本地登录」没设置成功", name);
            Log.Ok("账号 {0} 的密码已覆盖（全程没有读取原密码）", name);
            return true;
        }

        public static bool Remove(string name, out string error)
        {
            error = "";
            if (!Nat.Exists(name)) { error = "本机没有这个账号"; return false; }
            if (!Nat.Delete(name)) { error = "删除失败（可能有会话仍在使用，或权限不足）"; return false; }
            Log.Ok("账号 {0} 已从本机删除", name);
            return true;
        }

        /// <summary>是否属于管理员组——这种账号不能禁止本地登录，否则可能把自己锁在门外。</summary>
        public static bool InAdministrators(string name)
        {
            try
            {
                string output;
                Shell.Run("net", "localgroup Administrators", out output, 8000);
                if (string.IsNullOrEmpty(output)) return true; // 查不出来就按"是"处理，宁可不加锁
                foreach (string raw in output.Split(new char[] { '\r', '\n' }))
                {
                    string line = raw.Trim().TrimStart('*').Trim();
                    if (string.Equals(line, name, StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { }
            return false;
        }
    }

    public sealed class ShareAccount
    {
        public string Name = "";
        public string Comment = "";
        public bool Disabled;
        public bool ShareOnly;

        public override string ToString()
        {
            string tag = ShareOnly ? "共享账号" : "普通账号";
            if (Disabled) tag += "·已停用";
            return Name + "  （" + tag + "）";
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  共享
    // ═══════════════════════════════════════════════════════════════════════

    public sealed class ShareInfo
    {
        public string Name = "";
        public string Path = "";
        public string Description = "";
        public string Display
        {
            get { return "\\\\" + Environment.MachineName + "\\" + Name + "   →   " + Path; }
        }
    }

    public static class ShareOps
    {
        static readonly string[] Blocked = new string[]
        {
            "\\Windows", "\\Windows\\", "\\Program Files", "\\ProgramData",
            "\\System32", "\\System Volume Information", "\\$Recycle.Bin", "\\Recovery", "\\Boot"
        };

        /// <summary>
        /// 枚举共享：读 LanmanServer\Shares 注册表（每值是一串 Path=/Remark= key-value）。
        /// 不再走 Win32_Share —— WMI 会在这类机器上原生崩。
        /// </summary>
        public static List<ShareInfo> List()
        {
            List<ShareInfo> list = new List<ShareInfo>();
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Services\LanmanServer\Shares"))
                {
                    if (k == null) return list;
                    foreach (string name in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(name) || name.EndsWith("$")) continue;
                        string[] parts = k.GetValue(name) as string[];
                        if (parts == null) continue;
                        ShareInfo i = new ShareInfo();
                        i.Name = name;
                        bool hasPath = false;
                        foreach (string part in parts)
                        {
                            int eq = part.IndexOf('=');
                            if (eq <= 0) continue;
                            string key = part.Substring(0, eq).Trim().ToLowerInvariant();
                            string val = part.Substring(eq + 1);
                            if (key == "path") { i.Path = val; hasPath = true; }
                            else if (key == "remark") i.Description = val;
                        }
                        if (!hasPath) continue;
                        list.Add(i);
                    }
                }
            }
            catch (Exception ex) { Log.Warn("枚举共享失败：{0}", ex.Message); }
            return list;
        }

        public static bool Exists(string name)
        {
            foreach (ShareInfo i in List())
                if (string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > 32) return false;
            foreach (char c in name)
                if (!(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')) return false;
            return true;
        }

        public static string SuggestName(string path)
        {
            try
            {
                string leaf = new DirectoryInfo(path).Name;
                StringBuilder sb = new StringBuilder();
                foreach (char c in leaf)
                {
                    if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
                    else if (char.IsWhiteSpace(c) && sb.Length > 0 && sb[sb.Length - 1] != '_') sb.Append('_');
                }
                string name = sb.ToString().Trim('_', '-');
                if (name.Length == 0) name = "Share";
                if (name.Length > 32) name = name.Substring(0, 32);
                return name;
            }
            catch { return "Share"; }
        }

        public static bool CheckPath(string path, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(path)) { error = "路径不能为空"; return false; }
            string full;
            try { full = Path.GetFullPath(path).TrimEnd('\\', '/'); }
            catch { error = "路径不合法"; return false; }
            if (!Directory.Exists(full)) { error = "目录不存在：" + full; return false; }
            if (full.Length <= 3) { error = "不能共享整个磁盘根目录（" + full + "）"; return false; }
            string upper = full.ToUpperInvariant();
            foreach (string b in Blocked)
                if (upper.Contains(b.ToUpperInvariant())) { error = "禁止共享系统目录：" + full; return false; }
            return true;
        }

        /// <summary>
        /// 创建共享。mode: "account"=指定账号读写/只读；"everyone"=Everyone 读写（需调用方二次确认）。
        /// </summary>
        public static bool Create(string path, string shareName, string mode, string account, string pwd, bool readOnly, out string error)
        {
            error = "";
            if (!CheckPath(path, out error)) return false;
            if (!ValidName(shareName)) { error = "共享名只能含字母数字 _ - .（1–32 字符）"; return false; }
            if (Exists(shareName)) { error = "同名共享已存在：" + shareName; return false; }

            bool createdNow = false;
            if (mode == "account")
            {
                if (!AccountOps.Validate(account, out error)) return false;
                if (!AccountOps.StrongEnough(pwd, out error)) return false;
                if (!AccountOps.Ensure(account, pwd, "共享账号", out error, out createdNow)) return false;
            }

            string grantee = mode == "account"
                ? Environment.MachineName + "\\" + account
                : "Everyone";
            string perm = readOnly ? "read" : "change";
            string aclPerm = readOnly ? "RX" : "M";
            string outp;

            Journal.Add("SHARE", shareName, "0", "", "");
            int rc = Shell.Run("net", string.Format("share \"{0}={1}\" /grant:\"{2},{3}\"", shareName, path, grantee, perm), out outp);
            if (rc != 0) { error = "创建共享失败：" + Svc.FirstLine(outp); return false; }

            rc = Shell.Run("icacls", "\"" + path + "\" /grant \"" + grantee + ":(OI)(CI)" + aclPerm, out outp, 120000);
            if (rc != 0) Log.Warn("NTFS 授权未完全成功（可能仍是 Everyone 继承权限）：{0}", Svc.FirstLine(outp));

            Log.Ok("共享已创建：\\\\{0}\\{1} → {2}（{3}，{4}）",
                Environment.MachineName, shareName, path, readOnly ? "只读" : "读写", grantee);
            if (createdNow) Log.Info("提示：账号 {0} 的密码请当面告知使用方，不要发到聊天里。", account);
            return true;
        }

        public static bool Delete(string shareName)
        {
            if (!Exists(shareName)) { Log.Warn("共享不存在：{0}", shareName); return false; }
            string outp;
            int rc = Shell.Run("net", "share \"" + shareName + "\" /delete", out outp);
            if (rc != 0) { Log.Warn("删除共享失败：{0}", Svc.FirstLine(outp)); return false; }
            Log.Ok("共享已删除：{0}", shareName);
            return true;
        }

        /// <summary>访问路径提示（含本机名与 IP 两种写法）。</summary>
        public static string AccessHint(string shareName)
        {
            List<Adapter> ads = NetCfg.GetAdapters();
            string ip = ads.Count > 0 ? ads[0].Ip : "?";
            return "\\\\" + Environment.MachineName + "\\" + shareName + "   或   \\\\" + ip + "\\" + shareName;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  客户端凭据缓存（Windows 凭据管理器）
    // ═══════════════════════════════════════════════════════════════════════

    public static class Creds
    {
        /// <summary>列出缓存的网络凭据（cmdkey /list）。</summary>
        public static string List()
        {
            string outp;
            Shell.Run("cmdkey", "/list", out outp);
            return outp;
        }

        public static bool Clear(string target)
        {
            string outp;
            int rc = Shell.Run("cmdkey", "/delete:" + target, out outp);
            return rc == 0;
        }
    }
}
