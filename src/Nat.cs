using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace LanShareKit
{
    /// <summary>
    /// 本地账号操作，全部走 Win32 API，不走命令行 —— 密码不会出现在进程命令行、EDR 日志或事件记录里。
    /// 这是相对 v2 最重要的安全修复。
    /// </summary>
    public static class Nat
    {
        // ── netapi32 ──────────────────────────────────────────────────────
        const int NERR_Success = 0;
        const int USER_PRIV_USER = 1;
        const int UF_SCRIPT = 0x0001;
        const int UF_PASSWD_CANT_CHANGE = 0x0040;
        const int UF_DONT_EXPIRE_PASSWD = 0x10000;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct USER_INFO_1
        {
            public string usri1_name;
            public string usri1_password;
            public uint usri1_password_age;
            public uint usri1_priv;
            public string usri1_home_dir;
            public string usri1_comment;
            public uint usri1_flags;
            public string usri1_script_path;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct USER_INFO_1003
        {
            public string usri1003_password;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct LOCALGROUP_MEMBERS_INFO_3
        {
            public string lgrmi3_domainandname;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetUserAdd(string servername, int level, ref USER_INFO_1 buf, out int parm_err);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetUserSetInfo(string servername, string username, int level, ref USER_INFO_1003 buf, out int parm_err);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetUserDel(string servername, string username);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetUserGetInfo(string servername, string username, int level, out IntPtr bufptr);

        [DllImport("netapi32.dll")]
        static extern int NetApiBufferFree(IntPtr buffer);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetLocalGroupAddMembers(string servername, string groupname, int level,
            ref LOCALGROUP_MEMBERS_INFO_3 buf, int totalentries);

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        static extern int NetLocalGroupDelMembers(string servername, string groupname, int level,
            ref LOCALGROUP_MEMBERS_INFO_3 buf, int totalentries);

        // ── advapi32 / LSA（"拒绝本地登录"用户权利）─────────────────────────
        const uint POLICY_CREATE_ACCOUNT = 0x00000010;
        const uint POLICY_LOOKUP_NAMES = 0x00000800;

        [StructLayout(LayoutKind.Sequential)]
        struct LSA_UNICODE_STRING
        {
            public ushort Length;
            public ushort MaximumLength;
            public IntPtr Buffer;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct LSA_OBJECT_ATTRIBUTES
        {
            public int Length;
            public IntPtr RootDirectory;
            public IntPtr ObjectName;
            public uint Attributes;
            public IntPtr SecurityDescriptor;
            public IntPtr SecurityQualityOfService;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern uint LsaOpenPolicy(IntPtr systemName, ref LSA_OBJECT_ATTRIBUTES attrs, uint access, out IntPtr policy);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern uint LsaAddAccountRights(IntPtr policy, IntPtr sid, LSA_UNICODE_STRING[] rights, uint count);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern uint LsaRemoveAccountRights(IntPtr policy, IntPtr sid, bool allRights, LSA_UNICODE_STRING[] rights, uint count);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern uint LsaClose(IntPtr policy);

        [DllImport("advapi32.dll")]
        static extern uint LsaNtStatusToWinError(uint status);

        static bool LsaRights(string account, string right, bool add)
        {
            IntPtr policy = IntPtr.Zero;
            IntPtr sidPtr = IntPtr.Zero;
            try
            {
                SecurityIdentifier sid;
                try { sid = (SecurityIdentifier)new NTAccount(account).Translate(typeof(SecurityIdentifier)); }
                catch { return false; }
                byte[] bytes = new byte[sid.BinaryLength];
                sid.GetBinaryForm(bytes, 0);
                sidPtr = Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes, 0, sidPtr, bytes.Length);

                LSA_OBJECT_ATTRIBUTES oa = new LSA_OBJECT_ATTRIBUTES();
                oa.Length = Marshal.SizeOf(typeof(LSA_OBJECT_ATTRIBUTES));
                uint st = LsaOpenPolicy(IntPtr.Zero, ref oa, POLICY_CREATE_ACCOUNT | POLICY_LOOKUP_NAMES, out policy);
                if (st != 0) { Log.Warn("LsaOpenPolicy 失败：{0}", LsaNtStatusToWinError(st)); return false; }

                LSA_UNICODE_STRING[] rights = new LSA_UNICODE_STRING[1];
                rights[0] = MakeRight(right);
                uint r;
                try
                {
                    r = add
                        ? LsaAddAccountRights(policy, sidPtr, rights, 1)
                        : LsaRemoveAccountRights(policy, sidPtr, false, rights, 1);
                }
                finally
                {
                    if (rights[0].Buffer != IntPtr.Zero) Marshal.FreeHGlobal(rights[0].Buffer);
                }
                if (r != 0) { Log.Warn("Lsa{0}AccountRights 失败：{1}", add ? "Add" : "Remove", LsaNtStatusToWinError(r)); return false; }
                return true;
            }
            catch (Exception ex) { Log.Warn("设置用户权利失败：{0}", ex.Message); return false; }
            finally
            {
                if (policy != IntPtr.Zero) LsaClose(policy);
                if (sidPtr != IntPtr.Zero) Marshal.FreeHGlobal(sidPtr);
            }
        }

        static LSA_UNICODE_STRING MakeRight(string s)
        {
            LSA_UNICODE_STRING u = new LSA_UNICODE_STRING();
            u.Buffer = Marshal.StringToHGlobalUni(s);
            u.Length = (ushort)(s.Length * 2);
            u.MaximumLength = (ushort)(s.Length * 2 + 2);
            return u;
        }

        public const string RightDenyInteractive = "SeDenyInteractiveLogonRight";
        public const string RightDenyRemoteInteractive = "SeDenyRemoteInteractiveLogonRight";

        // ── 对外接口 ──────────────────────────────────────────────────────

        public static bool Exists(string account)
        {
            IntPtr buf;
            int rc = NetUserGetInfo(null, account, 1, out buf);
            if (rc == 0) { NetApiBufferFree(buf); return true; }
            return false;
        }

        public static int GetError(int rc) { return rc; }

        /// <summary>创建账号：密码永不过期、用户不能改密码、可选禁止本地登录。</summary>
        public static bool Create(string account, string password, string comment, bool denyLogon, out string error)
        {
            error = "";
            USER_INFO_1 u = new USER_INFO_1();
            u.usri1_name = account;
            u.usri1_password = password;
            u.usri1_priv = USER_PRIV_USER;
            u.usri1_comment = comment ?? "局域网共享专用账号（LanShareKit 创建）";
            u.usri1_flags = UF_SCRIPT | UF_DONT_EXPIRE_PASSWD | UF_PASSWD_CANT_CHANGE;
            int pe;
            int rc = NetUserAdd(null, 1, ref u, out pe);
            if (rc != NERR_Success)
            {
                error = "NetUserAdd 返回 " + rc + (pe != 0 ? "，参数 #" + pe : "");
                return false;
            }
            if (denyLogon) DenyLogon(account);
            return true;
        }

        /// <summary>重设密码（账号已存在时用）。</summary>
        public static bool SetPassword(string account, string password, out string error)
        {
            error = "";
            USER_INFO_1003 u = new USER_INFO_1003();
            u.usri1003_password = password;
            int pe;
            int rc = NetUserSetInfo(null, account, 1003, ref u, out pe);
            if (rc != 0) { error = "NetUserSetInfo 返回 " + rc; return false; }
            return true;
        }

        public static bool Delete(string account)
        {
            return NetUserDel(null, account) == 0;
        }

        public static bool AddToGroup(string group, string account)
        {
            LOCALGROUP_MEMBERS_INFO_3 m = new LOCALGROUP_MEMBERS_INFO_3();
            m.lgrmi3_domainandname = account;
            int rc = NetLocalGroupAddMembers(null, group, 3, ref m, 1);
            return rc == 0 || rc == 1378; // 已在组内
        }

        public static bool RemoveFromGroup(string group, string account)
        {
            LOCALGROUP_MEMBERS_INFO_3 m = new LOCALGROUP_MEMBERS_INFO_3();
            m.lgrmi3_domainandname = account;
            int rc = NetLocalGroupDelMembers(null, group, 3, ref m, 1);
            return rc == 0;
        }

        /// <summary>禁止该账号在锁屏/切换用户界面登录本机。</summary>
        public static bool DenyLogon(string account)
        {
            bool a = LsaRights(account, RightDenyInteractive, true);
            bool b = LsaRights(account, RightDenyRemoteInteractive, true);
            return a || b;
        }

        public static bool AllowLogon(string account)
        {
            bool a = LsaRights(account, RightDenyInteractive, false);
            bool b = LsaRights(account, RightDenyRemoteInteractive, false);
            return a || b;
        }

        /// <summary>Guest 账号是否启用（本机对外"免密共享"依赖它）。</summary>
        public static bool GuestActive
        {
            get
            {
                try
                {
                    string outp;
                    if (Shell.Run("net", "user Guest", out outp, 20000) != 0) return false;
                    foreach (string raw in outp.Replace("\r", "").Split('\n'))
                    {
                        string l = raw.Trim();
                        if (Txt.Has(l, "Account active") || Txt.Has(l, "帐户启用") || Txt.Has(l, "账户启用"))
                            return Txt.Has(l, "Yes");
                    }
                }
                catch (Exception ex) { Log.Warn("查询 Guest 失败：{0}", ex.Message); }
                return false;
            }
        }

        public static bool SetGuestActive(bool active)
        {
            string outp;
            int rc = Shell.Run("net", "user Guest /active:" + (active ? "yes" : "no"), out outp);
            if (rc != 0) { Log.Warn("修改 Guest 状态失败：{0}", Svc.FirstLine(outp)); return false; }
            return true;
        }
    }
}
