using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Win32;

namespace LanShareKit
{
    /// <summary>Windows 版本与能力探测。所有差异都从这里取，分支代码里不再写魔法数字。</summary>
    public sealed class OsInfo
    {
        public int Major;
        public int Minor;
        public int Build;
        public string ProductName = "";
        public string DisplayVersion = "";
        public string EditionId = "";
        public string InstallationType = "";
        public bool Is64Bit;
        public bool IsServer;

        /// <summary>Windows 7 / 2008 R2</summary>
        public bool IsWin7 { get { return Major == 6 && Minor == 1; } }
        /// <summary>Windows 8 / 2012</summary>
        public bool IsWin8 { get { return Major == 6 && Minor == 2; } }
        /// <summary>Windows 8.1 / 2012 R2</summary>
        public bool IsWin81 { get { return Major == 6 && Minor == 3; } }
        /// <summary>Windows 10（含 LTSC）</summary>
        public bool IsWin10 { get { return Major == 10 && Build < 22000; } }
        /// <summary>Windows 11（build 22000 起）</summary>
        public bool IsWin11 { get { return Major == 10 && Build >= 22000; } }
        /// <summary>Win11 24H2（build 26100 起）默认强制 SMB 签名、拒绝来宾</summary>
        public bool IsWin11_24H2 { get { return IsWin11 && Build >= 26100; } }

        public bool IsModern { get { return IsWin10 || IsWin11; } }
        public bool IsLegacy { get { return IsWin7 || IsWin8 || IsWin81; } }
        public bool IsAtLeastWin81 { get { return IsWin81 || IsModern; } }

        public string VersionText
        {
            get
            {
                return string.Format("{0}（{1}.{2} build {3}{4}）",
                    BestName, Major, Minor, Build, Is64Bit ? "，64 位" : "，32 位");
            }
        }

        /// <summary>用于界面的短名，如 "Win11 24H2"、"Win10 22H2"、"Win7 SP1"。</summary>
        public string BestName
        {
            get
            {
                if (IsWin11) return Build >= 26100 ? "Windows 11 24H2" : "Windows 11";
                if (IsWin10)
                {
                    string v = !string.IsNullOrEmpty(DisplayVersion) ? DisplayVersion : Build.ToString();
                    return "Windows 10 " + v;
                }
                if (IsWin81) return "Windows 8.1";
                if (IsWin8) return "Windows 8";
                if (IsWin7) return "Windows 7";
                return "Windows " + Major + "." + Minor;
            }
        }

        /// <summary>一句话画像，打印在诊断报告头部。</summary>
        public string Profile
        {
            get
            {
                if (IsWin11_24H2)
                    return "Win11 24H2+：默认强制 SMB 签名、禁止来宾回退；Windows 自身共享需账号；老 NAS 需临时关签名。";
                if (IsWin11)
                    return "Win11：SMB1 默认未安装；来宾访问默认禁止；网络发现默认关闭。";
                if (IsWin10)
                    return "Win10：1803 起来宾访问默认禁止、SMB1 为可选功能；网络发现默认关闭。";
                if (IsWin81 || IsWin8)
                    return "Win8/8.1：SMB1 可用但默认不启用服务端；网络位置判定较严格。";
                if (IsWin7)
                    return "Win7：SMB1 原生、默认允许来宾；网络发现依赖 Computer Browser；家庭组已废弃。";
                return "未知系统版本，仅执行通用检查。";
            }
        }

        public static OsInfo Detect()
        {
            OsInfo o = new OsInfo();
            o.Major = Environment.OSVersion.Version.Major;
            o.Minor = Environment.OSVersion.Version.Minor;
            o.Build = Environment.OSVersion.Version.Build;
            o.Is64Bit = IntPtr.Size == 8; // 兼容 .NET 3.5 编译

            // 注册表信息比 Environment.OSVersion 准（尤其 Win11 与 SP 补丁级别）
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (k != null)
                    {
                        o.ProductName = Str(k, "ProductName");
                        o.EditionId = Str(k, "EditionID");
                        o.InstallationType = Str(k, "InstallationType");
                        o.DisplayVersion = Str(k, "DisplayVersion");
                        if (string.IsNullOrEmpty(o.DisplayVersion)) o.DisplayVersion = Str(k, "ReleaseId");

                        int cb;
                        if (int.TryParse(Str(k, "CurrentBuildNumber"), out cb) && cb > 0) o.Build = cb;
                        object v = k.GetValue("CurrentMajorVersionNumber");
                        if (v is int && (int)v > 0) o.Major = (int)v;
                        object v2 = k.GetValue("CurrentMinorVersionNumber");
                        if (v2 is int && (int)v >= 0) o.Minor = (int)v2;
                        // build>=22000 但 ProductName 仍是 "Windows 10"：微软没改这个键
                        if (o.Major == 10 && o.Build < 22000 && Str(k, "DisplayVersion").StartsWith("2") == false)
                        {
                            // 保守：不动
                        }
                    }
                }
            }
            catch { }

            o.IsServer = o.ProductName.IndexOf("Server", StringComparison.OrdinalIgnoreCase) >= 0
                         || o.EditionId.IndexOf("Server", StringComparison.OrdinalIgnoreCase) >= 0;
            return o;
        }

        static string Str(RegistryKey k, string name)
        {
            try
            {
                object v = k.GetValue(name);
                return v == null ? "" : v.ToString();
            }
            catch { return ""; }
        }

        // ───────────────────────── 各系统的服务/能力矩阵 ─────────────────────────

        /// <summary>主机侧（对外提供共享）需要运行的服务。Win7 需要 Computer Browser，Win8+ 已移除。</summary>
        public List<string> HostServices()
        {
            List<string> l = new List<string>();
            l.Add("LanmanServer");
            l.Add("lmhosts");
            if (IsWin7) l.Add("Browser");
            if (IsAtLeastWin81) { l.Add("FDResPub"); l.Add("fdPHost"); l.Add("SSDPSRV"); l.Add("upnphost"); }
            if (IsWin81 || IsWin8) { l.Add("FDResPub"); l.Add("fdPHost"); }
            return l;
        }

        /// <summary>访问端（只去访问别人）需要运行的服务。</summary>
        public List<string> ClientServices()
        {
            List<string> l = new List<string>();
            l.Add("LanmanWorkstation");
            l.Add("lmhosts");
            l.Add("Dnscache");
            l.Add("nsi");
            return l;
        }

        /// <summary>网络发现额外依赖（Win7 才有 Computer Browser / HomeGroup）。</summary>
        public List<string> DiscoveryServices()
        {
            List<string> l = new List<string>();
            l.Add("FDResPub");
            l.Add("fdPHost");
            l.Add("SSDPSRV");
            l.Add("upnphost");
            if (IsWin7) l.Add("Browser");
            return l;
        }

        /// <summary>是否需要"安装 SMB1 可选功能"这一步（Win10 1709+ 默认移除）。</summary>
        public bool NeedsSmb1Install { get { return IsWin10 || IsWin11; } }

        /// <summary>防火墙组规则的本地化名称候选（按顺序尝试）。</summary>
        public static string[] GroupCandidates(string kind)
        {
            if (kind == "share")
                return new string[] { "文件和打印机共享", "檔案及印表機共用", "File and Printer Sharing",
                                      "ファイルとプリンターの共有", "Datei- und Druckerfreigabe",
                                      "Partage de fichiers et d'imprimantes" };
            return new string[] { "网络发现", "網路探索", "Network Discovery",
                                  "ネットワーク探索", "Netzwerkerkennung",
                                  "Découverte du réseau" };
        }

        /// <summary>常见错误码 → 人话 + 建议。</summary>
        public static string ExplainError(int code)
        {
            switch (code)
            {
                case unchecked((int)0x80070035): return "找不到网络路径：主机名解析失败 / 445 被拦 / 目标未开共享 / 网络位置为公用。";
                case unchecked((int)0x80004005): return "未指定的错误：多为 SMB 版本或签名不匹配、来宾被禁、目标未启动 Server 服务。";
                case unchecked((int)0x800704CF): return "无法访问网络位置：网卡无有效 IP、默认网关错误、或网络发现/浏览器服务未起。";
                case unchecked((int)0x8007052E): return "用户名或密码不正确：账号被禁用/过期，或用了微软账户却没写对域名。";
                case unchecked((int)0x800705B4): return "超时：目标不在线 / 防火墙丢弃 / IPv6 优先导致解析等待。";
                case unchecked((int)0x80070005): return "拒绝访问：NTFS 权限或共享权限不足，账号未在授权列表。";
                case unchecked((int)0xA000001): return "重名：网络中存在与目标同名的主机（改主机名或排查克隆系统）。";
                case unchecked((int)0x800704B3): return "网络路径无效：目标共享名拼错，或目标已删除该共享。";
            }
            return "错误码 0x" + code.ToString("X8") + "：未收录，请查看诊断报告中的对应检查项。";
        }
    }
}
