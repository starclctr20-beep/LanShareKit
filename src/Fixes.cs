using System;
using System.Collections.Generic;

namespace LanShareKit
{
    /// <summary>
    /// 「一键修复」场景。每个场景都是若干可回滚的小步骤，失败不中断，最后给出成功/失败清单。
    /// </summary>
    public static class Fixes
    {
        public sealed class Result
        {
            public string Name = "";
            public bool Ok;
            public string Detail = "";
            public override string ToString() { return (Ok ? "✔ " : "✘ ") + Name + (Detail.Length > 0 ? "：" + Detail : ""); }
        }

        static Result R(string name, bool ok, string detail)
        {
            Result r = new Result();
            r.Name = name;
            r.Ok = ok;
            r.Detail = detail ?? "";
            if (ok) Log.Ok("✔ {0}{1}", name, r.Detail.Length > 0 ? "：" + r.Detail : "");
            else Log.Err("✘ {0}{1}", name, r.Detail.Length > 0 ? "：" + r.Detail : "");
            return r;
        }

        // ── 网络发现 ──────────────────────────────────────────────────────
        public static Result Discovery(OsInfo o)
        {
            Log.Step("① 修复网络发现");
            int ok = 0, total = 0;
            foreach (string s in o.DiscoveryServices())
            {
                total++;
                if (Svc.Exists(s) && Svc.Ensure(s, true)) ok++;
            }
            Fw.AllowGroup("discovery", true);
            Fw.AddPortRule(AppInfo.RulePrefix + "-UDP3702", "UDP", 3702);
            Fw.AddPortRule(AppInfo.RulePrefix + "-TCP5357", "TCP", 5357);

            int changed = NetProfile.SetCurrentPrivate();
            if (changed == 0) Log.Info("网络位置无需变更（或系统不支持自动判定）");

            Svc.Restart("FDResPub");
            Svc.Restart("LanmanServer");
            bool pass = ok == total;
            return R("网络发现", pass, string.Format("服务 {0}/{1} 就绪，网络位置调整 {2} 个", ok, total, changed));
        }

        // ── 文件和打印机共享 ──────────────────────────────────────────────
        public static Result Sharing(OsInfo o)
        {
            Log.Step("② 修复文件共享");
            bool a = true, b = true;
            foreach (string s in o.HostServices())
            {
                if (!Svc.Exists(s)) continue;
                if (!Svc.Ensure(s)) { if (s == "LanmanServer") a = false; if (s == "lmhosts") b = false; }
            }
            if (!Svc.Exists("lmhosts")) b = true;
            Fw.AllowGroup("share", true);
            Fw.AddPortRule(AppInfo.RulePrefix + "-TCP445", "TCP", 445);
            Fw.AddPortRule(AppInfo.RulePrefix + "-TCP139", "TCP", 139);
            Fw.AddPortRule(AppInfo.RulePrefix + "-UDP137", "UDP", 137);
            Fw.AddPortRule(AppInfo.RulePrefix + "-UDP138", "UDP", 138);

            if (!Smb.ServerSmb2) Smb.SetSmb2Server(true);
            Reg.JournaledDword(Reg.Lsa, "RestrictAnonymous", 0);

            string owner;
            bool listen = NetCfg.LocalPortListening(445, out owner);
            return R("文件共享", a && b, listen ? "445 已在监听" : "445 尚未监听（重启后复查）");
        }

        // ── 来宾访问（Win10 1803+ / Win11 的"你不能访问…来宾访问"）────────
        public static Result GuestAccess(OsInfo o, bool allow)
        {
            Log.Step(allow ? "③ 允许来宾（免密）访问" : "③ 关闭来宾访问");
            Journal.Add("GUEST", "Guest", Nat.GuestActive ? "1" : "0", "", "");
            bool g = Nat.SetGuestActive(allow);
            Smb.SetGuestAuth(allow);
            Smb.SetPasswordProtectedSharing(!allow);

            if (o.IsWin7 || o.IsWin8 || o.IsWin81)
            {
                // 老系统：Lm 级别放宽到 3（发 NTLMv2 也发 LM），否则老设备连不上
                Smb.SetLmCompatibility(3);
            }
            Svc.Restart("LanmanWorkstation");
            Svc.Restart("LanmanServer");
            return R("来宾访问", g, allow ? "已允许（安全风险：仅限可信内网）" : "已关闭");
        }

        // ── SMB1 兼容（老 XP/NAS/打印服务器）─────────────────────────────
        public static Result Smb1Compat(OsInfo o)
        {
            Log.Step("④ 启用 SMB1 兼容");
            bool dism = true;
            if (o.NeedsSmb1Install && !Dism.Smb1ClientEnabled)
            {
                dism = Dism.EnableSmb1();
            }
            Smb.SetSmb1Server(true);
            Reg.JournaledDword(@"SYSTEM\CurrentControlSet\Services\mrxsmb10", "Start", 0);
            Svc.Restart("LanmanServer");
            return R("SMB1 兼容", dism, dism ? "需重启后生效" : "DISM 未能启用");
        }

        // ── 签名兼容（Win11 24H2 访问老 NAS）────────────────────────────
        public static Result SigningCompat(OsInfo o)
        {
            Log.Step("⑤ 关闭 SMB 强制签名（兼容老设备）");
            if (!o.IsAtLeastWin81)
            {
                Log.Info("该版本默认不强制签名，无需处理");
                return R("SMB 签名", true, "系统版本无需处理");
            }
            Smb.SetSigning(false, false);
            Svc.Restart("LanmanWorkstation");
            Svc.Restart("LanmanServer");
            Log.Warn("已关闭强制签名：会降低对中间人攻击的防护，只在可信内网短期使用。");
            return R("SMB 签名", true, "已改为「可选」；访问老 NAS 后建议恢复强制签名");
        }

        // ── NetBIOS ───────────────────────────────────────────────────────
        public static Result Netbios(OsInfo o)
        {
            Log.Step("⑥ 启用 NetBIOS over TCP/IP");
            int n = 0;
            foreach (Adapter a in NetCfg.GetAdapters())
            {
                NetCfg.SetNetbios(a.Guid, 1);
                n++;
            }
            return R("NetBIOS", n > 0, n > 0 ? string.Format("{0} 块网卡已设置", n) : "未找到启用的网卡");
        }

        // ── 客户端侧（本机不共享、只去访问别人）──────────────────────────
        public static Result ClientSide(OsInfo o)
        {
            Log.Step("⓪ 确保客户端服务（访问别人的共享）");
            int ok = 0, total = 0;
            foreach (string s in o.ClientServices())
            {
                total++;
                if (!Svc.Exists(s) || Svc.Ensure(s)) ok++;
            }
            return R("客户端服务", ok == total, string.Format("客户端服务 {0}/{1} 就绪", ok, total));
        }

        // ── 组合 ──────────────────────────────────────────────────────────
        public static List<Result> All(OsInfo o, bool allowGuest, bool needSmb1)
        {
            List<Result> list = new List<Result>();
            list.Add(ClientSide(o));
            list.Add(Discovery(o));
            list.Add(Sharing(o));
            if (allowGuest) list.Add(GuestAccess(o, true));
            if (needSmb1 || o.IsWin7) list.Add(Smb1Compat(o));
            if (o.IsWin11_24H2) list.Add(SigningCompat(o));
            return list;
        }

        public static string ToText(List<Result> list)
        {
            int ok = 0;
            foreach (Result r in list) if (r.Ok) ok++;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine(string.Format("共 {0} 项，成功 {1} 项", list.Count, ok));
            foreach (Result r in list) sb.AppendLine(r.ToString());
            return sb.ToString();
        }
    }
}
