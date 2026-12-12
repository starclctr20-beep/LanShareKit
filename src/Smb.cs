using System;
using System.Globalization;
using Microsoft.Win32;

namespace LanShareKit
{
    /// <summary>
    /// SMB 协议栈的读写。所有开关都按操作系统给不同默认值，并且写之前先记账。
    /// </summary>
    public static class Smb
    {
        // 服务端
        public const string Server = Reg.ServerParams;
        // 客户端
        public const string Client = Reg.WorkstationParams;

        public static bool ServerSmb1 { get { return Reg.ReadInt(Server, "SMB1", -1) == 1; } }
        public static bool ServerSmb2 { get { return Reg.ReadInt(Server, "SMB2", -1) != 0; } }

        public static bool ServerRequireSigning
        {
            get { return Reg.ReadInt(Server, "RequireSecuritySignature", 0) == 1; }
        }

        public static bool ClientRequireSigning
        {
            get { return Reg.ReadInt(Client, "RequireSecuritySignature", 0) == 1; }
        }

        public static bool AllowInsecureGuestAuth
        {
            get
            {
                if (Reg.ReadInt(Client, "AllowInsecureGuestAuth", -1) == 1) return true;
                return Reg.ReadInt(Reg.ClientPolicy, "AllowInsecureGuestAuth", 0) == 1;
            }
        }

        public static int LmCompatibility
        {
            get { return Reg.ReadInt(Reg.Lsa, "LmCompatibilityLevel", -1); }
        }

        public static bool BlankPasswordBlocked
        {
            get { return Reg.ReadInt(Reg.Lsa, "LimitBlankPasswordUse", 1) == 1; }
        }

        /// <summary>是否允许空会话（匿名列共享）。</summary>
        public static bool NullSessionAllowed
        {
            get { return Reg.ReadInt(Server, "RestrictNullSessAccess", 1) == 0; }
        }

        // ─── 写入 ─────────────────────────────────────────────────────────

        public static void SetSmb1Server(bool enable) { Reg.JournaledDword(Server, "SMB1", enable ? 1 : 0); }
        public static void SetSmb2Server(bool enable) { Reg.JournaledDword(Server, "SMB2", enable ? 1 : 0); }

        public static void SetSigning(bool serverRequire, bool clientRequire)
        {
            Reg.JournaledDword(Server, "RequireSecuritySignature", serverRequire ? 1 : 0);
            Reg.JournaledDword(Client, "RequireSecuritySignature", clientRequire ? 1 : 0);
            Reg.JournaledDword(Server, "EnableSecuritySignature", 1);
            Reg.JournaledDword(Client, "EnableSecuritySignature", 1);
        }

        /// <summary>允许对端以"来宾/匿名"身份访问（Win10 1803+ 默认关）。</summary>
        public static void SetGuestAuth(bool allow)
        {
            Reg.JournaledDword(Client, "AllowInsecureGuestAuth", allow ? 1 : 0);
            Reg.JournaledDword(Reg.ClientPolicy, "AllowInsecureGuestAuth", allow ? 1 : 0);
        }

        /// <summary>"密码保护的共享"开关：关闭 = 允许无密码访问，等价于 v2 的"关闭密码保护共享"。</summary>
        public static void SetPasswordProtectedSharing(bool protect)
        {
            Reg.JournaledDword(Reg.Lsa, "LimitBlankPasswordUse", protect ? 1 : 0);
            Reg.JournaledDword(Reg.Lsa, "everyoneincludesanonymous", protect ? 0 : 1);
            Reg.JournaledDword(Server, "RestrictNullSessAccess", protect ? 1 : 0);
        }

        public static void SetLmCompatibility(int level)
        {
            Reg.JournaledDword(Reg.Lsa, "LmCompatibilityLevel", level);
        }

        /// <summary>Win8.1+ 的 SMB1 客户端注册表开关（真正生效还需 DISM 装功能，见 Dism）。</summary>
        public static void SetSmb1Client(bool enable)
        {
            if (!Dism.Smb1ClientPresent)
            {
                if (enable) Dism.EnableSmb1();
                return;
            }
            Reg.JournaledDword(@"SYSTEM\CurrentControlSet\Services\mrxsmb10", "Start", enable ? 0 : 4);
        }

        // ─── 诊断用摘要 ───────────────────────────────────────────────────

        public static string Summary(OsInfo o)
        {
            return string.Format(
                "SMB1(服务端)={0}  SMB2={1}  签名={2}/{3}  来宾认证={4}  LM={5}  空密码={6}",
                ServerSmb1 ? "开" : "关",
                ServerSmb2 ? "开" : "关",
                ServerRequireSigning ? "必签" : "可选",
                ClientRequireSigning ? "必签" : "可选",
                AllowInsecureGuestAuth ? "允许" : "禁止",
                LmCompatibility < 0 ? "默认" : LmCompatibility.ToString(CultureInfo.InvariantCulture),
                BlankPasswordBlocked ? "禁止" : "允许");
        }

        /// <summary>Win11 24H2+ 与老 NAS/老 XP 互访时，建议临时关签名。</summary>
        public static bool SigningCompatNeeded(OsInfo o)
        {
            return o.IsWin11_24H2 && (ClientRequireSigning || ServerRequireSigning);
        }
    }
}
