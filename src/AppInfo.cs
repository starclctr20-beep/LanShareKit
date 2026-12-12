using System;
using System.Reflection;

namespace LanShareKit
{
    /// <summary>产品级常量。改版本号只改这里。</summary>
    public static class AppInfo
    {
        public const string Product = "LanShareKit";
        public const string Version = "3.4.5";
        public const string Title = "局域网共享助手";
        public const string ExeName = "LanShareKit.exe";
        public const string MutexName = "Global\\LanShareKit.SingleInstance";
        public const string RulePrefix = "LanShareKit-SMB";
        public const string JournalHeader = "LANSKJ2";
        public const int JournalKeep = 20;

        public static string FullVersion
        {
            get { return Product + " " + Version; }
        }

        public static string Copyright
        {
            get { return "MIT License"; }
        }

        /// <summary>当前进程的 CLR 版本（用于提示用户装错包）。</summary>
        public static string ClrVersion
        {
            get
            {
                try { return Environment.Version.ToString(); }
                catch { return "?"; }
            }
        }
    }
}
