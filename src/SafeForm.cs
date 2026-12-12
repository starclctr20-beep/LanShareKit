using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace LanShareKit
{
    /// <summary>
    /// 安全界面：只用系统原生控件，不碰自绘、圆角 Region、SplitContainer、自定义布局。
    /// 作用有两个：主界面在个别机器上起不来时，工具仍然可用；同时把体检结果摆出来。
    /// </summary>
    public class SafeForm : Form
    {
        readonly OsInfo _os;
        readonly ListView _list = new ListView();
        readonly Label _status = new Label();
        readonly Button _btnDiag = new Button();
        readonly Button _btnFix = new Button();
        readonly Button _btnLog = new Button();
        bool _busy;

        public SafeForm(OsInfo os)
        {
            _os = os;
            Boot.Mark("S1 安全界面构造");
            Text = "局域网共享助手 " + AppInfo.Version + "（安全界面）";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1000, 680);
            MinimumSize = new Size(780, 500);
            Font = SystemFonts.MessageBoxFont;
            BackColor = Color.FromArgb(0xF2, 0xF4, 0xF7);

            Label head = new Label();
            head.Dock = DockStyle.Top;
            head.Height = 54;
            head.TextAlign = ContentAlignment.MiddleLeft;
            head.Padding = new Padding(16, 0, 16, 0);
            head.Text = "局域网共享助手 · 安全界面\n"
                + Environment.MachineName + " · " + os.BestName
                + (Uac.IsAdmin ? " · 管理员" : " · 未提权");
            Controls.Add(head);

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 84;
            bottom.Padding = new Padding(12, 8, 12, 10);

            _status.Dock = DockStyle.Top;
            _status.Height = 24;
            _status.Text = "就绪";

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Fill;
            btns.FlowDirection = FlowDirection.LeftToRight;
            btns.WrapContents = false;

            Size bs = new Size(150, 34);
            _btnDiag.Text = "重新诊断";
            _btnDiag.Size = bs;
            _btnDiag.Click += delegate { StartDiag(); };

            _btnFix.Text = "一键修复（全部）";
            _btnFix.Size = new Size(170, 34);
            _btnFix.Click += delegate { StartFixAll(); };

            _btnLog.Text = "打开日志目录";
            _btnLog.Size = bs;
            _btnLog.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", "\"" + Log.Dir + "\""); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message); }
            };

            btns.Controls.Add(_btnDiag);
            btns.Controls.Add(_btnFix);
            btns.Controls.Add(_btnLog);

            bottom.Controls.Add(btns);
            bottom.Controls.Add(_status);
            Controls.Add(bottom);

            _list.Dock = DockStyle.Fill;
            _list.View = View.Details;
            _list.FullRowSelect = true;
            _list.GridLines = false;
            _list.HideSelection = false;
            _list.Columns.Add("状态", 56);
            _list.Columns.Add("检查项", 210);
            _list.Columns.Add("当前值", 300);
            _list.Columns.Add("建议", 380);

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.Padding = new Padding(12, 4, 12, 4);
            host.BackColor = Color.White;
            host.Controls.Add(_list);
            Controls.Add(host);

            if (!string.IsNullOrEmpty(Boot.PreviousTail))
                _status.Text = "上次启动中止于：" + Boot.PreviousTail;

            Shown += delegate
            {
                Boot.Mark("S2 安全界面已显示");
                StartDiag();
            };
        }

        void StartDiag()
        {
            Run("诊断", delegate
            {
                string why;
                List<Check> l = Diag.RunIsolated(_os, out why);
                if (l == null)
                {
                    l = new List<Check>();
                    Check c = new Check();
                    c.Group = "环境"; c.Name = "诊断子进程"; c.Level = Check.Warn;
                    c.Detail = "没能取到诊断结果"; c.Hint = why;
                    l.Add(c);
                }
                ShowChecks(l);
            });
        }

        void StartFixAll()
        {
            if (!Uac.IsAdmin)
            {
                MessageBox.Show(this, "一键修复需要管理员权限，请关闭后用右键 →「以管理员身份运行」。",
                    AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Run("一键修复", delegate
            {
                List<Fixes.Result> r = Fixes.All(_os, false, _os.IsWin7);
                Log.Info("\n" + Fixes.ToText(r));
                string why;
                List<Check> l = Diag.RunIsolated(_os, out why);
                if (l != null) ShowChecks(l);
            });
        }

        void Run(string name, Action work)
        {
            if (_busy) return;
            _busy = true;
            SetEnabled(false);
            _status.Text = name + " 进行中…";
            Thread t = new Thread(delegate()
            {
                try { work(); }
                catch (Exception ex)
                {
                    Boot.Mark("{0} 异常：{1}", name, ex);
                    try { BeginInvoke(new Action(delegate() { _status.Text = name + " 失败：" + ex.Message; })); }
                    catch { }
                }
                finally
                {
                    try
                    {
                        BeginInvoke(new Action(delegate()
                        {
                            _busy = false;
                            SetEnabled(true);
                            if (_status.Text.EndsWith("进行中…")) _status.Text = "就绪";
                        }));
                    }
                    catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void SetEnabled(bool on)
        {
            _btnDiag.Enabled = on;
            _btnFix.Enabled = on;
            _btnLog.Enabled = on;
        }

        void ShowChecks(List<Check> list)
        {
            if (InvokeRequired) { BeginInvoke(new Action<List<Check>>(ShowChecks), list); return; }
            _list.BeginUpdate();
            _list.Items.Clear();
            int pass = 0, warn = 0, fail = 0;
            foreach (Check c in list)
            {
                ListViewItem it = new ListViewItem(c.LevelText);
                it.SubItems.Add(c.Group + " / " + c.Name);
                it.SubItems.Add(c.Detail);
                it.SubItems.Add(c.Hint);
                if (c.Level == Check.Pass) { it.ForeColor = Color.FromArgb(0x15, 0x80, 0x3D); pass++; }
                else if (c.Level == Check.Warn) { it.ForeColor = Color.FromArgb(0xB4, 0x53, 0x09); warn++; }
                else { it.ForeColor = Color.FromArgb(0xB9, 0x1C, 0x1C); fail++; }
                _list.Items.Add(it);
            }
            _list.EndUpdate();
            _status.Text = string.Format("体检完成：正常 {0} · 注意 {1} · 异常 {2}", pass, warn, fail);
        }
    }
}