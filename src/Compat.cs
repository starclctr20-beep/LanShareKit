using System;
using System.Collections.Generic;
using System.Text;

namespace LanShareKit
{
    /// <summary>
    /// 兼容补丁：专门处理"新版 Windows 更安全了，于是老设备连不上"这一类问题。
    ///
    /// 这些开关都会降低一点安全性，所以一律不放进「一键修复」，
    /// 只在「老设备兼容…」对话框里逐项勾选；写入全部走 Reg.JournaledDword，
    /// 因此「回滚上次改动」能把它们一起退回去。
    /// </summary>
    public static class Compat
    {
        public const string Print = @"SYSTEM\CurrentControlSet\Control\Print";
        public const string SystemPolicy = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";

        // ─── 现状 ────────────────────────────────────────────────────────

        /// <summary>远程用管理员账号访问（\\IP\C$、ADMIN$）是否放行。1 = 放行。</summary>
        public static bool RemoteAdminAllowed
        {
            get { return Reg.ReadInt(SystemPolicy, "LocalAccountTokenFilterPolicy", 0) == 1; }
        }

        /// <summary>客户端是否限制/阻止 NTLM。任一处非 0 都算限制。</summary>
        public static bool NtlmRestricted
        {
            get
            {
                if (Reg.ReadInt(Reg.Lsa, "RestrictSendingNTLMTraffic", 0) != 0) return true;
                if (Reg.ReadInt(Reg.LsaProv, "RestrictReceivingNTLMTraffic", 0) != 0) return true;
                if (Reg.ReadInt(Reg.WorkstationParams, "BlockNTLM", 0) != 0) return true;
                return false;
            }
        }

        /// <summary>打印共享的 RPC 隐私级别。0 = 兼容老客户端（0x0000011b 的解法）。</summary>
        public static bool PrinterRpcCompat
        {
            get { return Reg.ReadInt(Print, "RpcAuthnLevelPrivacyEnabled", 1) == 0; }
        }

        /// <summary>服务端是否强制 SMB 加密（强制后 Win7/老 NAS 连不上）。</summary>
        public static bool ServerEncryptRequired
        {
            get { return Reg.ReadInt(Reg.ServerParams, "EncryptData", 0) == 1; }
        }

        // ─── 项目表 ──────────────────────────────────────────────────────

        public sealed class Item
        {
            public string Id = "";
            public string Title = "";
            public string Detail = "";
            public string Risk = "";
            public bool Applied;
            public bool NeedsRestart;
        }

        public static List<Item> Items(OsInfo o)
        {
            List<Item> list = new List<Item>();

            list.Add(new Item
            {
                Id = "remoteadmin",
                Title = "允许用管理员账号远程访问（\\\\电脑\\C$ 这类管理共享，如 \\\\IP\\C$）",
                Detail = "Windows 默认会把远程登录的管理员降权成普通用户，于是访问 C$ / ADMIN$ 一直提示拒绝访问。"
                       + "改 LocalAccountTokenFilterPolicy=1 后，管理员凭据能直接进去。",
                Risk = "会让本机管理员口令可被远程尝试，只在需要 \\\\IP\\C$ 时开",
                Applied = RemoteAdminAllowed
            });

            list.Add(new Item
            {
                Id = "ntlm",
                Title = "放行 NTLM 身份验证（Win11 24H2 访问老设备必开）",
                Detail = "24H2 起客户端可以拦截 NTLM。局域网里用 IP 访问、或对方的机器是 Win7/老 NAS 时，"
                       + "Kerberos 根本用不上，只能走 NTLM，被拦就是「拒绝访问」或反复要密码。",
                Risk = "NTLM 的抗中间人能力弱于 Kerberos，域环境里不要开",
                Applied = !NtlmRestricted
            });

            list.Add(new Item
            {
                Id = "printer",
                Title = "打印共享兼容（修 0x0000011b / 打印机连不上）",
                Detail = "2021 年那次打印漏洞补丁把打印 RPC 强制加密了，一端打了补丁、一端没打，"
                       + "连接共享打印机就报 0x0000011b。把 RpcAuthnLevelPrivacyEnabled 设为 0 并重启打印服务可解。",
                Risk = "等于重新打开 CVE-2021-1678 的缺口，打印机能升级就优先升级",
                Applied = PrinterRpcCompat,
                NeedsRestart = true
            });

            list.Add(new Item
            {
                Id = "serverenc",
                Title = "服务端不强制 SMB 加密（让 Win7 / 老 NAS 能连进来）",
                Detail = "有人为了安全在服务端开了「要求加密」，结果 Win7、XP、很多网络硬盘盒都连不上，"
                       + "表现是能 ping 通、能看到共享名、点进去就报错。",
                Risk = "局域网内抓包可读到文件内容",
                Applied = !ServerEncryptRequired
            });

            list.Add(new Item
            {
                Id = "multiuse",
                Title = "清理多重连接与残留凭据（修 1219）",
                Detail = "「不允许一个用户使用多个用户名与服务器建立多个连接」= 之前用别的账号连过同一台机器。"
                       + "断开全部映射并清掉 Windows 凭据里那台机器的记录即可。这是动作，不是开关。",
                Risk = "",
                Applied = false
            });

            return list;
        }

        // ─── 应用 ────────────────────────────────────────────────────────

        /// <summary>应用一项，返回是否成功。调用方负责提示。</summary>
        public static bool Apply(string id, OsInfo o, out string msg)
        {
            msg = "";
            switch (id)
            {
                case "remoteadmin":
                    Reg.JournaledDword(SystemPolicy, "LocalAccountTokenFilterPolicy", 1);
                    msg = "已放行远程管理员访问。若仍被拒，检查对方账号是否在 Administrators 组。";
                    return RemoteAdminAllowed;

                case "ntlm":
                    Reg.JournaledDword(Reg.Lsa, "RestrictSendingNTLMTraffic", 0);
                    Reg.JournaledDword(Reg.LsaProv, "RestrictReceivingNTLMTraffic", 0);
                    Reg.JournaledDword(Reg.WorkstationParams, "BlockNTLM", 0);
                    msg = "已放行 NTLM。需要重启一次才完全生效。";
                    return !NtlmRestricted;

                case "printer":
                    Reg.JournaledDword(Print, "RpcAuthnLevelPrivacyEnabled", 0);
                    RestartSpooler();
                    msg = "已关闭打印 RPC 强制加密并重启打印服务。客户端最好也做一遍，或直接升级打印机驱动。";
                    return PrinterRpcCompat;

                case "serverenc":
                    Reg.JournaledDword(Reg.ServerParams, "EncryptData", 0);
                    Svc.Restart("LanmanServer");
                    msg = "服务端已不再强制加密，LanmanServer 已重启；已映射的网络盘可能需要重新连接。";
                    return !ServerEncryptRequired;

                case "multiuse":
                    return ClearMultiUse(out msg);
            }
            msg = "未知项目：" + id;
            return false;
        }

        static void RestartSpooler()
        {
            if (!Svc.Exists("Spooler")) return;
            Svc.Restart("Spooler");
        }

        /// <summary>列出当前网络映射（net use）。</summary>
        public static List<string> Mappings()
        {
            List<string> rows = new List<string>();
            string outp;
            int rc = Shell.Run("net", "use", out outp, 20000);
            if (rc != 0 || string.IsNullOrEmpty(outp)) return rows;
            foreach (string line in outp.Split('\n'))
            {
                string s = line.Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith("新", StringComparison.Ordinal)) continue;
                if (s.StartsWith("记录在", StringComparison.Ordinal)) continue;
                if (s.StartsWith("There are no entries", StringComparison.OrdinalIgnoreCase)) continue;
                if (s.StartsWith("下列", StringComparison.Ordinal)) continue;
                if (s.IndexOf(@"\\", StringComparison.Ordinal) < 0) continue;
                rows.Add(s);
            }
            return rows;
        }

        /// <summary>断开全部映射 + 清掉这些服务器的凭据，解 1219。</summary>
        public static bool ClearMultiUse(out string msg)
        {
            StringBuilder sb = new StringBuilder();
            List<string> before = Mappings();
            sb.AppendLine("清理前有 " + before.Count + " 条网络连接");

            string outp;
            int rc = Shell.Run("net", "use * /delete /y", out outp, 60000);
            sb.AppendLine(rc == 0 ? "已断开全部网络连接" : "断开连接返回 " + rc + "：" + Svc.FirstLine(outp));

            // 把这些服务器在凭据管理器里的记录也删掉，否则下次仍用旧账号
            foreach (string row in before)
            {
                int i = row.IndexOf(@"\\", StringComparison.Ordinal);
                if (i < 0) continue;
                string target = row.Substring(i);
                int sp = target.IndexOf(' ');
                if (sp > 0) target = target.Substring(0, sp);
                Shell.Run("cmdkey", "/delete:" + target, out outp, 15000);
            }

            sb.AppendLine("残留凭据已按服务器逐条删除");
            msg = sb.ToString().Trim();
            return true;
        }

        /// <summary>给人看的一句话总结。</summary>
        public static string Summary()
        {
            List<string> bad = new List<string>();
            if (NtlmRestricted) bad.Add("NTLM 受限");
            if (PrinterRpcCompat == false) { /* 未开启兼容不算异常 */ }
            if (ServerEncryptRequired) bad.Add("服务端强制加密");
            if (bad.Count == 0) return "无";
            return string.Join("、", bad.ToArray());
        }
    }
}