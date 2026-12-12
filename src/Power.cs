using System;
using System.IO;
using System.Text;

namespace LanShareKit
{
    /// <summary>
    /// 电源：共享期间不许睡眠/休眠，空闲只关屏幕。
    /// 改动用官方 powercfg /change 下（Win7–11 通用），再 powercfg /setactive 让系统立即重载方案。
    /// 注册表只做两件事：读当前值写进回滚账本、备份原值到 power-backup.tsv 供一键还原。
    /// 改完会复查一遍，没生效就明确报错，不假装成功。
    /// </summary>
    public static class PowerOps
    {
        // HKLM\SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes\<方案GUID>\<子组>\<设置>
        const string Root = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";

        const string SubVideo = "7516b95f-f776-4464-8c53-06167f40cc99";      // 显示
        const string VideoIdle = "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";     // 关闭显示器（秒）
        const string SubSleep = "238c9fa8-0aad-41ed-83f4-97be242c8f20";      // 睡眠
        const string StandbyIdle = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da";   // 睡眠（秒）
        const string HibernateIdle = "9d7815a6-7ee4-497e-8888-515a05f02364";  // 休眠（秒）
        const string SubDisk = "0012ee47-9041-4b5d-9b77-535fba8b1442";       // 硬盘
        const string DiskIdle = "6738e2c4-e8a5-4a42-b16a-e040e769756e";      // 关闭硬盘（秒）

        const int ScreenOffSeconds = 600; // 10 分钟

        static readonly string[,] Settings = new string[,]
        {
            { SubVideo, VideoIdle },
            { SubSleep, StandbyIdle },
            { SubSleep, HibernateIdle },
            { SubDisk,  DiskIdle }
        };

        public static string BackupPath
        {
            get
            {
                try
                {
                    string dir = (Log.Dir ?? "").TrimEnd('\\');
                    if (dir.Length > 0) return Path.Combine(Path.GetDirectoryName(dir), "power-backup.tsv");
                }
                catch { }
                return Path.Combine(Path.GetTempPath(), "LanShareKit-power-backup.tsv");
            }
        }

        static string Scheme()
        {
            return Reg.ReadStr(Root, "ActivePowerScheme", "");
        }

        static string SettingPath(string sub, string setting)
        {
            return Root + "\\" + Scheme() + "\\" + sub + "\\" + setting;
        }

        /// <summary>读当前超时（秒）。-1 表示方案里没写这个值（继承默认）。</summary>
        public static int Timeout(string sub, string setting, bool battery)
        {
            return Reg.ReadInt(SettingPath(sub, setting), battery ? "DCSettingIndex" : "ACSettingIndex", -1);
        }

        public static bool SleepDisabled
        {
            get { return Timeout(SubSleep, StandbyIdle, false) == 0; }
        }

        public static string Describe()
        {
            int screen = Timeout(SubVideo, VideoIdle, false);
            int sleep = Timeout(SubSleep, StandbyIdle, false);
            StringBuilder sb = new StringBuilder();
            sb.Append(screen == 0 ? "屏幕常亮" : (screen < 0 ? "关屏：跟随系统默认" : "关屏 " + (screen / 60) + " 分钟"));
            sb.Append("，");
            sb.Append(sleep == 0 ? "不会自动睡眠" : (sleep < 0 ? "睡眠：跟随系统默认" : "睡眠 " + (sleep / 60) + " 分钟"));
            return sb.ToString();
        }

        // ── 备份 / 应用 / 恢复 ────────────────────────────────────────────

        static void SaveBackup()
        {
            try
            {
                if (File.Exists(BackupPath)) return; // 只留最早那份，才是真正的原始值
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("LSK-POWER-1");
                sb.AppendLine(Scheme());
                for (int i = 0; i < Settings.GetLength(0); i++)
                    sb.AppendLine(Settings[i, 0] + "\t" + Settings[i, 1] + "\t" +
                                  Timeout(Settings[i, 0], Settings[i, 1], false) + "\t" +
                                  Timeout(Settings[i, 0], Settings[i, 1], true));
                File.WriteAllText(BackupPath, sb.ToString(), new UTF8Encoding(true));
                Log.Info("已备份原始电源设置：{0}", BackupPath);
            }
            catch (Exception ex) { Log.Warn("备份电源设置失败：{0}", ex.Message); }
        }

        /// <summary>只记账不写盘：回滚时用得到原始值。</summary>
        static void Note(string sub, string setting, bool battery)
        {
            string path = SettingPath(sub, setting);
            string name = battery ? "DCSettingIndex" : "ACSettingIndex";
            int old = Reg.ReadInt(path, name, -999);
            Journal.Add("REG", path, name, "DWORD", old == -999 ? "ABSENT" : old.ToString());
        }

        /// <summary>共享期间不睡眠。alsoBattery=true 时电池供电也一样。</summary>
        public static bool Apply(bool alsoBattery, out string error)
        {
            error = "";
            string scheme = Scheme();
            if (scheme.Length == 0) { error = "读不到当前电源方案（可能被组策略锁定）"; return false; }

            Log.Step("电源：禁止睡眠/休眠，空闲 {0} 分钟只关屏幕", ScreenOffSeconds / 60);
            SaveBackup();

            Note(SubVideo, VideoIdle, false);
            Note(SubSleep, StandbyIdle, false);
            Note(SubSleep, HibernateIdle, false);
            Note(SubDisk, DiskIdle, false);
            if (alsoBattery)
            {
                Note(SubVideo, VideoIdle, true);
                Note(SubSleep, StandbyIdle, true);
                Note(SubSleep, HibernateIdle, true);
                Note(SubDisk, DiskIdle, true);
            }

            // 用官方命令改当前方案（分钟为单位），比直接写注册表稳
            string args = "/change monitor-timeout-ac " + (ScreenOffSeconds / 60) +
                          " /standby-timeout-ac 0 /hibernate-timeout-ac 0 /disk-timeout-ac 0";
            if (alsoBattery)
                args += " /monitor-timeout-dc " + (ScreenOffSeconds / 60) +
                        " /standby-timeout-dc 0 /hibernate-timeout-dc 0 /disk-timeout-dc 0";

            string output;
            int rc = Shell.Run("powercfg", args, out output, 20000);
            if (rc != 0)
            {
                error = "powercfg 拒绝执行（返回 " + rc + "）" + (string.IsNullOrEmpty(output) ? "" : "：" + output.Trim());
                return false;
            }
            Shell.Run("powercfg", "/setactive " + scheme, out output, 15000);

            if (!SleepDisabled) { error = "命令执行了，但睡眠超时仍不是 0（可能被组策略/厂商电源管理覆盖）"; return false; }
            Log.Ok("电源已设置：不睡眠、不休眠、硬盘不关；{0} 分钟无操作只关屏幕", ScreenOffSeconds / 60);
            return true;
        }

        public static bool Restore(out string error)
        {
            error = "";
            if (!File.Exists(BackupPath)) { error = "没有找到原始电源备份（这台机器还没用本工具改过电源）"; return false; }
            string[] lines;
            try { lines = File.ReadAllLines(BackupPath, Encoding.UTF8); }
            catch (Exception ex) { error = "读备份失败：" + ex.Message; return false; }
            if (lines.Length < 2) { error = "备份文件不完整"; return false; }

            string scheme = lines[1].Trim();
            if (scheme.Length == 0) { error = "备份里没有电源方案 GUID"; return false; }

            int n = 0;
            for (int i = 2; i < lines.Length; i++)
            {
                string[] f = lines[i].Split('\t');
                if (f.Length < 4) continue;
                Back(scheme, f[0], f[1], f[2], false);
                Back(scheme, f[0], f[1], f[3], true);
                n++;
            }
            string output;
            Shell.Run("powercfg", "/setactive " + Scheme(), out output, 15000);
            try { File.Delete(BackupPath); } catch { }
            Log.Ok("电源设置已还原（{0} 项）", n);
            return true;
        }

        static void Back(string scheme, string sub, string setting, string value, bool battery)
        {
            string path = Root + "\\" + scheme + "\\" + sub + "\\" + setting;
            string name = battery ? "DCSettingIndex" : "ACSettingIndex";
            int v;
            if (!int.TryParse(value, out v) || v < 0)
            {
                Reg.Delete(path, name); // 原来没有这个值，删掉就回到"跟随默认"
                return;
            }
            Reg.SetDword(path, name, v);
        }
    }
}