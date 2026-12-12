using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LanShareKit
{
    /// <summary>
    /// 回滚账本。每条记录 = 一次可逆的系统改动。
    /// 格式：KIND \t A \t B \t C \t OLD（字段内 \t \n \r \\ 转义），首行是版本标记。
    /// </summary>
    public static class Journal
    {
        static readonly List<string[]> Items = new List<string[]>();
        public static string CurrentPath = "";
        static readonly object Gate = new object();

        public static void Init(string rootDir)
        {
            Items.Clear();
            string dir = Path.Combine(rootDir, "journal");
            try { Directory.CreateDirectory(dir); } catch { }
            CurrentPath = Path.Combine(dir, "journal-" + Log.Stamp() + ".tsv");
            try
            {
                File.WriteAllText(CurrentPath, AppInfo.JournalHeader + Environment.NewLine, new UTF8Encoding(true));
            }
            catch (Exception ex) { Log.Warn("无法创建回滚账本：{0}", ex.Message); }
            Purge(dir);
        }

        static void Purge(string dir)
        {
            try
            {
                string[] files = Directory.GetFiles(dir, "journal-*.tsv");
                if (files.Length <= AppInfo.JournalKeep) return;
                Array.Sort(files, StringComparer.Ordinal);
                for (int i = 0; i < files.Length - AppInfo.JournalKeep; i++)
                {
                    try { File.Delete(files[i]); } catch { }
                }
            }
            catch { }
        }

        public static void Add(string kind, string a, string b, string c, string old)
        {
            string[] item = new string[] { kind, a ?? "", b ?? "", c ?? "", old ?? "" };
            lock (Gate)
            {
                Items.Add(item);
                try
                {
                    if (CurrentPath.Length > 0)
                        File.AppendAllText(CurrentPath, Join(item) + Environment.NewLine, new UTF8Encoding(true));
                }
                catch { }
            }
            Log.Info("账本 + {0} {1}", kind, a);
        }

        public static bool HasItems { get { return Items.Count > 0; } }

        static string Join(string[] f)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < f.Length; i++)
            {
                if (i > 0) sb.Append('\t');
                sb.Append(Escape(f[i]));
            }
            return sb.ToString();
        }

        static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "\\r").Replace("\n", "\\n");
        }

        static string Unescape(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 't') sb.Append('\t');
                    else if (n == 'r') sb.Append('\r');
                    else if (n == 'n') sb.Append('\n');
                    else sb.Append(n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        public static string Latest(string rootDir)
        {
            string dir = Path.Combine(rootDir, "journal");
            if (!Directory.Exists(dir)) dir = Log.Dir;
            if (!Directory.Exists(dir)) return "";
            string[] files = Directory.GetFiles(dir, "journal-*.tsv");
            string best = "";
            DateTime bestTime = DateTime.MinValue;
            foreach (string f in files)
            {
                try
                {
                    if (!HasRecords(f)) continue;
                    DateTime t = File.GetLastWriteTime(f);
                    if (t > bestTime) { bestTime = t; best = f; }
                }
                catch { }
            }
            return best;
        }

        /// <summary>账本里除了版本标记之外还有没有真记录。</summary>
        static bool HasRecords(string path)
        {
            try
            {
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    if (!string.IsNullOrEmpty(line) && line != AppInfo.JournalHeader) return true;
            }
            catch { }
            return false;
        }

        /// <summary>倒序重放账本。deleteAccounts=false 时保留账号（更安全）。</summary>
        public static int Rollback(string journalFile, bool deleteAccounts)
        {
            if (!File.Exists(journalFile)) { Log.Err("找不到账本文件：{0}", journalFile); return 0; }
            string[] lines = File.ReadAllLines(journalFile, Encoding.UTF8);
            List<string[]> list = new List<string[]>();
            foreach (string line in lines)
            {
                if (string.IsNullOrEmpty(line)) continue;
                if (line == AppInfo.JournalHeader) continue;
                string[] raw = line.Split('\t');
                string[] f = new string[5];
                for (int i = 0; i < 5; i++) f[i] = i < raw.Length ? Unescape(raw[i]) : "";
                list.Add(f);
            }

            int done = 0;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                string[] f = list[i];
                try
                {
                    if (Apply(f[0], f[1], f[2], f[3], f[4], deleteAccounts)) done++;
                }
                catch (Exception ex) { Log.Warn("回滚 {0} 失败：{1}", f[0], ex.Message); }
            }
            try { File.Move(journalFile, journalFile + ".done"); } catch { }
            Log.Ok("回滚完成：{0} 项已还原", done);
            return done;
        }

        static Guid TryGuid(string s)
        {
            try { return new Guid(s); }
            catch { return Guid.Empty; }
        }

        static bool Apply(string kind, string a, string b, string c, string old, bool deleteAccounts)
        {
            switch (kind)
            {
                case "REG":
                    if (old == "ABSENT") { Reg.Delete(a, b); Log.Info("还原注册表：删除 {0}\\{1}", a, b); }
                    else if (c == "DWORD")
                    {
                        int v;
                        if (int.TryParse(old, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) Reg.SetDword(a, b, v);
                        Log.Info("还原注册表：{0}\\{1} = {2}", a, b, old);
                    }
                    else { Reg.SetString(a, b, old); Log.Info("还原注册表：{0}\\{1} = {2}", a, b, old); }
                    return true;

                case "SVC":
                    Svc.Config(a, string.IsNullOrEmpty(b) ? "demand" : b);
                    Log.Info("还原服务启动类型：{0} → {1}", a, Svc.ScModeText(b));
                    return true;

                case "FW":
                    if (b == "0") { Fw.DeleteRule(a); Log.Info("删除本工具添加的防火墙规则：{0}", a); }
                    else Log.Info("防火墙规则原本已存在，保留：{0}", a);
                    return true;

                case "GROUP":
                    if (b == "?") { Log.Warn("防火墙组「{0}」原状态未知，未改动", a); return false; }
                    Fw.SetGroup(a, b == "1");
                    return true;

                case "SHARE":
                    if (b == "0") { string devnull; Shell.Run("net", "share \"" + a + "\" /delete", out devnull); Log.Info("删除本工具创建的共享：{0}", a); }
                    else Log.Info("共享「{0}」原本存在，保留", a);
                    return true;

                case "USER":
                    if (deleteAccounts && b == "0")
                    {
                        Nat.AllowLogon(a);
                        Nat.Delete(a);
                        Log.Info("删除本工具创建的账号：{0}", a);
                    }
                    else Log.Info("保留账号：{0}", a);
                    return true;

                case "GROUPUSER":
                    Nat.RemoveFromGroup(a, b);
                    Log.Info("把 {0} 移出组 {1}", b, a);
                    return true;

                case "IP":
                    NetCfg.Restore(a, b);
                    Log.Info("还原网卡配置：{0}", a);
                    return true;

                case "PROFILE":
                    {
                        Guid g = TryGuid(a);
                        if (g != Guid.Empty && NetProfile.SetCategory(g, int.Parse(b, CultureInfo.InvariantCulture)))
                            Log.Info("还原网络位置：{0} → {1}", c, b == "1" ? "专用" : "公用");
                        else Log.Warn("网络位置未能还原（{0}），请手动设置", c);
                        return true;
                    }

                case "NETBIOS":
                    {
                        Guid g = TryGuid(a);
                        if (g != Guid.Empty)
                        {
                            NetCfg.SetNetbios(g.ToString("B"), int.Parse(b, CultureInfo.InvariantCulture));
                            Log.Info("还原 NetBIOS 设置：{0}", a);
                        }
                        return true;
                    }

                case "GUEST":
                    Nat.SetGuestActive(b == "1");
                    Log.Info("还原 Guest 账号状态：{0}", b == "1" ? "启用" : "停用");
                    return true;

                case "FEATURE":
                    if (b == "0") { Dism.DisableSmb1(); Log.Info("关闭 SMB1 可选功能"); }
                    return true;
            }
            Log.Warn("未知账本类型：{0}", kind);
            return false;
        }

    }
}
