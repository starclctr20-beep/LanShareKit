using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace LanShareKit
{
    /// <summary>
    /// 启动面包屑 + 全局异常兜底。
    /// 目的：程序如果"闪一下就没了"，boot.log 里一定能看出死在哪一步。
    /// 每条都立刻落盘，进程被杀也不丢。
    /// </summary>
    public static class Boot
    {
        static readonly object Gate = new object();
        static StreamWriter _w;
        static bool _started;

        public static string Path { get; private set; }

        /// <summary>上一次运行最后写下的那一步（用于"上次没正常结束"提示）。</summary>
        public static string PreviousTail;

        public static void Start(string baseDir)
        {
            if (_started) return;
            _started = true;
            try
            {
                string dir = System.IO.Path.Combine(baseDir, "logs");
                try { Directory.CreateDirectory(dir); }
                catch
                {
                    dir = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LanShareKit");
                    try { Directory.CreateDirectory(dir); } catch { dir = System.IO.Path.GetTempPath(); }
                }
                Path = System.IO.Path.Combine(dir, "boot.log");
                try
                {
                    if (File.Exists(Path))
                    {
                        string[] lines = File.ReadAllLines(Path);
                        for (int i = lines.Length - 1; i >= 0; i--)
                        {
                            string ln = (lines[i] ?? "").Trim();
                            if (ln.Length == 0) continue;
                            if (ln.IndexOf("进程退出") < 0) PreviousTail = ln;
                            break;
                        }
                    }
                }
                catch { }
                FileStream fs = new FileStream(Path, FileMode.Append, FileAccess.Write,
                    FileShare.ReadWrite);
                _w = new StreamWriter(fs, new UTF8Encoding(true));
                _w.AutoFlush = true;
            }
            catch { _w = null; }

            Mark("════ 启动 pid={0} 管理员={1} 64位={2}",
                System.Diagnostics.Process.GetCurrentProcess().Id,
                Uac.IsAdmin ? "是" : "否",
                Environment.Is64BitProcess ? "是" : "否");
            try { Mark("exe={0}", Application.ExecutablePath); } catch { }
            try { Mark("OS={0} CLR={1}", Environment.OSVersion.VersionString, Environment.Version); } catch { }

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Exception ex = e.ExceptionObject as Exception;
                Mark("!! 未处理的异常(域)：{0}", ex == null ? "(非 Exception)" : ex.ToString());
                Mark("!! 进程即将终止={0}", e.IsTerminating ? "是" : "否");
                try
                {
                    if (e.IsTerminating)
                        MessageBox.Show("程序遇到未处理的错误，即将退出：\n\n"
                            + (ex == null ? "未知错误" : ex.Message)
                            + "\n\n诊断日志：\n" + Path,
                            AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            };

            AppDomain.CurrentDomain.ProcessExit += delegate
            {
                Mark("──── 进程退出");
            };

            try
            {
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e)
                {
                    Mark("!! 界面线程异常：{0}", e.Exception);
                    try
                    {
                        MessageBox.Show("界面出现错误：\n\n" + e.Exception.Message
                            + "\n\n诊断日志：\n" + Path,
                            AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    catch { }
                };
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            }
            catch { }
        }

        public static void Mark(string format, params object[] args)
        {
            if (_w == null) return;
            try
            {
                string s = args == null || args.Length == 0 ? format : string.Format(format, args);
                lock (Gate) _w.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + "  " + s);
            }
            catch { }
        }
    }
}