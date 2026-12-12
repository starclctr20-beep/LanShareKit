using System;
using System.Collections.Generic;
using System.Text;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace LanShareKit
{
    /// <summary>
    /// 通过网络列表管理器（Network List Manager）读写"网络位置"。
    /// 关键改进：只改当前已连接的那个网络，不再像 v2 那样把所有历史 Wi-Fi 全部改成"专用"。
    /// COM 不可用时返回 false，调用方只提示、不猜测。
    /// </summary>
    public static class NetProfile
    {
        const int NLM_ENUM_NETWORK_CONNECTED = 1;
        public const int CategoryPublic = 0;
        public const int CategoryPrivate = 1;
        public const int CategoryDomain = 2;

        public sealed class Entry
        {
            public Guid Id;
            public string Name = "";
            public int Category;
            public bool Connected;
            public string CategoryText
            {
                get
                {
                    if (Category == CategoryPrivate) return "专用";
                    if (Category == CategoryDomain) return "域";
                    return "公用";
                }
            }
        }

        [ComImport, Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface INetworkListManager
        {
            [return: MarshalAs(UnmanagedType.Interface)]
            IEnumNetworks GetNetworks(int flags);
            [return: MarshalAs(UnmanagedType.Interface)]
            INetwork GetNetwork([In] ref Guid gdNetworkId);
            [return: MarshalAs(UnmanagedType.Interface)]
            object GetNetworkConnections();
            [return: MarshalAs(UnmanagedType.Interface)]
            object GetNetworkConnection([In] ref Guid gdNetworkConnectionId);
            [return: MarshalAs(UnmanagedType.VariantBool)]
            bool IsConnectedToInternet();
            [return: MarshalAs(UnmanagedType.VariantBool)]
            bool IsConnected();
            int GetConnectivity(out int connectivity);
        }

        [ComImport, Guid("DCB00003-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumNetworks
        {
            [PreserveSig]
            int Next(int celt, [MarshalAs(UnmanagedType.Interface)] out INetwork rgelt, out int pceltFetched);
            [PreserveSig]
            int Skip(int celt);
            [PreserveSig]
            int Reset();
            [PreserveSig]
            int Clone(out IEnumNetworks ppEnum);
        }

        [ComImport, Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface INetwork
        {
            void GetName([MarshalAs(UnmanagedType.BStr)] out string name);
            void SetName([MarshalAs(UnmanagedType.BStr)] string name);
            void GetId(out Guid id);
            void GetDomainType(out int domainType);
            [return: MarshalAs(UnmanagedType.Interface)]
            object GetNetworkConnections();
            void GetTimeCreatedAndConnected(out int lowCreated, out int highCreated, out int lowConnected, out int highConnected);
            [return: MarshalAs(UnmanagedType.VariantBool)]
            bool IsConnectedToInternet();
            [return: MarshalAs(UnmanagedType.VariantBool)]
            bool IsConnected();
            void GetConnectivity(out int connectivity);
            int GetCategory();
            void SetCategory(int category);
        }

        static INetworkListManager _mgr;
        static bool _failed;

        static INetworkListManager Manager()
        {
            if (_failed) return null;
            if (_mgr != null) return _mgr;
            try
            {
                _mgr = (INetworkListManager)Activator.CreateInstance(
                    Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Warn("网络列表管理器不可用：{0}", ex.Message);
            }
            return _mgr;
        }

        public static List<Entry> Connected()
        {
            List<Entry> list = new List<Entry>();
            INetworkListManager m = Manager();
            if (m == null) return list;
            try
            {
                IEnumNetworks e = m.GetNetworks(NLM_ENUM_NETWORK_CONNECTED);
                if (e == null) return list;
                INetwork n;
                int fetched;
                while (e.Next(1, out n, out fetched) == 0 && fetched == 1 && n != null)
                {
                    Entry en = new Entry();
                    try
                    {
                        string name;
                        n.GetName(out name);
                        en.Name = name ?? "";
                        Guid id;
                        n.GetId(out id);
                        en.Id = id;
                        en.Category = n.GetCategory();
                        en.Connected = n.IsConnected();
                        list.Add(en);
                    }
                    catch (Exception ex) { Log.Warn("读取网络信息失败：{0}", ex.Message); }
                }
            }
            catch (Exception ex) { Log.Warn("枚举网络失败：{0}", ex.Message); }
            return list;
        }

        public static bool SetCategory(Guid id, int category)
        {
            INetworkListManager m = Manager();
            if (m == null) return false;
            try
            {
                INetwork n = m.GetNetwork(ref id);
                if (n == null) { Log.Warn("找不到网络 {0}", id); return false; }
                n.SetCategory(category);
                return true;
            }
            catch (Exception ex) { Log.Warn("设置网络位置失败：{0}", ex.Message); return false; }
        }

        /// <summary>把当前连接的每个网络都设为"专用"，并逐个记账（回滚可精确恢复）。</summary>
        public static int SetCurrentPrivate()
        {
            List<Entry> nets = FromRegistry();
            if (nets.Count == 0)
            {
                Log.Warn("读不到当前网络位置，跳过（可手动到「网络和共享中心」把网络设为专用）。");
                return 0;
            }
            int changed = 0;
            foreach (Entry n in nets)
            {
                if (n.Category == CategoryPrivate) { Log.Info("网络「{0}」已是专用", n.Name); continue; }
                if (n.Category == CategoryDomain) { Log.Info("网络「{0}」属于域，保持不动", n.Name); continue; }
                Journal.Add("PROFILE", n.Id.ToString("B"), n.Category.ToString(), n.Name, "");
                if (Reg.SetDword(ProfileRoot + @"\" + n.Id.ToString("B"), "Category", CategoryPrivate))
                {
                    changed++;
                    Log.Ok("网络「{0}」→ 专用（重启网络或重新插拔后完全生效）", n.Name);
                }
                else Log.Warn("写入网络「{0}」的位置失败", n.Name);
            }
            return changed;
        }

        // ───────────────────────────────────────────────────────────────
        //  不开 COM 的读法：注册表 + 网卡 MAC 反查，诊断走这条
        // ───────────────────────────────────────────────────────────────

        const string ProfileRoot = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\Profiles";
        const string SigRoot = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\NetworkList\Signatures";

        static string Hex(PhysicalAddress pa)
        {
            if (pa == null) return "";
            byte[] b = pa.GetAddressBytes();
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("X2"));
            return sb.ToString();
        }

        static long TimeKey(byte[] dt)
        {
            if (dt == null || dt.Length < 12) return 0;
            long y = dt[0] | (dt[1] << 8);
            long mo = dt[2] | (dt[3] << 8);
            long d = dt[4] | (dt[5] << 8);
            long h = dt[6] | (dt[7] << 8);
            long mi = dt[8] | (dt[9] << 8);
            return y * 100000000L + mo * 1000000L + d * 10000L + h * 100L + mi;
        }

        /// <summary>MAC（大写十六进制）→ 网络配置文件 GUID。签名里带 DefaultGatewayMac。</summary>
        static Dictionary<string, Guid> MacToProfile()
        {
            Dictionary<string, Guid> map = new Dictionary<string, Guid>();
            string[] roots = new string[] { SigRoot + @"\Unmanaged", SigRoot + @"\Managed" };
            foreach (string root in roots)
            {
                try
                {
                    using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(root))
                    {
                        if (r == null) continue;
                        foreach (string sub in r.GetSubKeyNames())
                        {
                            using (Microsoft.Win32.RegistryKey k = r.OpenSubKey(sub))
                            {
                                if (k == null) continue;
                                string pg = Convert.ToString(k.GetValue("ProfileGuid", ""));
                                byte[] mac = k.GetValue("DefaultGatewayMac") as byte[];
                                Guid g;
                                if (pg.Length == 0 || mac == null || mac.Length < 6) continue;
                                if (!Guid.TryParse(pg, out g)) continue;
                                StringBuilder sb = new StringBuilder();
                                for (int i = 0; i < 6; i++) sb.Append(mac[i].ToString("X2"));
                                if (!map.ContainsKey(sb.ToString())) map[sb.ToString()] = g;
                            }
                        }
                    }
                }
                catch { }
            }
            return map;
        }

        static Dictionary<Guid, Entry> LoadProfiles()
        {
            Dictionary<Guid, Entry> map = new Dictionary<Guid, Entry>();
            try
            {
                using (Microsoft.Win32.RegistryKey r = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(ProfileRoot))
                {
                    if (r == null) return map;
                    foreach (string sub in r.GetSubKeyNames())
                    {
                        Guid g;
                        if (!Guid.TryParse(sub, out g)) continue;
                        using (Microsoft.Win32.RegistryKey k = r.OpenSubKey(sub))
                        {
                            if (k == null) continue;
                            Entry e = new Entry();
                            e.Id = g;
                            e.Name = Convert.ToString(k.GetValue("ProfileName", ""));
                            e.Category = Convert.ToInt32(k.GetValue("Category", 0));
                            map[g] = e;
                        }
                    }
                }
            }
            catch { }
            return map;
        }

        /// <summary>只用注册表推断"当前在用的网络位置"，全程不开 COM。</summary>
        public static List<Entry> FromRegistry()
        {
            List<Entry> list = new List<Entry>();
            try
            {
                Dictionary<Guid, Entry> profiles = LoadProfiles();
                if (profiles.Count == 0) return list;
                Dictionary<string, Guid> macs = MacToProfile();

                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    bool live = false;
                    foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (u.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                        if (u.Address.ToString().StartsWith("169.254")) continue;
                        live = true;
                        break;
                    }
                    if (!live) continue;

                    string mac = Hex(ni.GetPhysicalAddress());
                    Guid id;
                    if (mac.Length == 0 || !macs.TryGetValue(mac, out id)) continue;
                    Entry src;
                    if (!profiles.TryGetValue(id, out src)) continue;
                    Entry e = new Entry();
                    e.Id = src.Id; e.Name = src.Name; e.Category = src.Category; e.Connected = true;
                    list.Add(e);
                }

                if (list.Count == 0)
                {
                    Entry best = null;
                    long bestT = -1;
                    foreach (Guid g in profiles.Keys)
                    {
                        long t = 0;
                        try
                        {
                            using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                                ProfileRoot + @"\" + g.ToString("B")))
                            {
                                if (k != null) t = TimeKey(k.GetValue("DateLastConnected") as byte[]);
                            }
                        }
                        catch { }
                        if (t > bestT) { bestT = t; best = profiles[g]; }
                    }
                    if (best != null)
                    {
                        Entry e = new Entry();
                        e.Id = best.Id; e.Name = best.Name; e.Category = best.Category; e.Connected = true;
                        list.Add(e);
                    }
                }
            }
            catch (Exception ex) { Log.Warn("读取网络位置失败：{0}", ex.Message); }
            return list;
        }

        public static string Describe()
        {
            return Describe(FromRegistry());
        }

        public static string Describe(List<Entry> nets)
        {
            if (nets == null || nets.Count == 0) return "未检测到已连接网络";
            List<string> parts = new List<string>();
            foreach (Entry e in nets) parts.Add(string.Format("{0}({1})", e.Name, e.CategoryText));
            return string.Join("；", parts.ToArray());
        }
    }
}
