using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace LanShareKit
{
    public sealed class MainForm : Form
    {
        readonly OsInfo _os;
        readonly ThemedListView _list;
        readonly MiniScrollBar _vbar;
        readonly CornerMask _corner;
        readonly TextBox _log;
        readonly ChipBar _chips;
        readonly StatusBar _status;
        readonly FlowLayoutPanel _flow;
        readonly SplitContainer _split;
        readonly HeaderBar _header;
        Segmented _seg;
        bool _busy;
        const string ThemeRegKey = @"HKEY_CURRENT_USER\Software\LanShareKit";

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        static ThemeKind ThemeFromString(string v)
        {
            if (v == "light") return ThemeKind.Light;
            if (v == "dark") return ThemeKind.Dark;
            return ThemeKind.Auto;
        }

        void OnThemeChanged()
        {
            ThemeKind k = (ThemeKind)_seg.Selected;
            Ui.Apply(k);
            Ui.ApplyTree(this);
            ApplyCaption();
            try
            {
                Reg.SetString(ThemeRegKey, "Theme",
                    k == ThemeKind.Light ? "light" : (k == ThemeKind.Dark ? "dark" : "auto"));
            }
            catch { }
            FitColumns();
            Boot.Mark("窗体 OnShown 完成");
        }

        /// <summary>Win10 1809+ 让系统标题栏跟着变深；Win7/8 调用失败，忽略。</summary>
        void ApplyCaption()
        {
            try
            {
                int v = Ui.IsDark ? 1 : 0;
                if (DwmSetWindowAttribute(Handle, 20, ref v, 4) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref v, 4);
            }
            catch { }
        }

        public MainForm(OsInfo os)
        {
            _os = os;
            Boot.Mark("C1 Ui.Init");
            Ui.Init();
            Boot.Mark("C1 ok");
            Boot.Mark("C2 读主题");
            ThemeKind saved = ThemeFromString(Reg.ReadStr(ThemeRegKey, "Theme", "auto"));
            Ui.Apply(saved);

            Icon = LoadAppIcon();

            Text = "局域网共享助手";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1000, 700);
            Size = new Size(1140, 760);
            Font = Ui.Base;
            BackColor = Ui.Bg;

            Boot.Mark("C3 标题栏");
            // ── 顶部标题 ──────────────────────────────────────────────
            _header = new HeaderBar();
            _header.Dock = DockStyle.Top;
            _header.Title = "局域网共享助手";
            _header.Subtitle = Environment.MachineName + " · " + os.BestName +
                               (Uac.IsAdmin ? " · 管理员" : " · 未提权（多数操作会失败）");
            _header.BadgeLine = "v" + AppInfo.Version;

            Boot.Mark("C4 侧栏");
            // ── 左侧操作区 ────────────────────────────────────────────
            Panel side = new Panel();
            side.Dock = DockStyle.Left;
            side.Width = 248;
            side.BackColor = Ui.SideBg;
            side.Tag = "side";
            side.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Ui.Border))
                    e.Graphics.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height);
            };

            _flow = new FlowLayoutPanel();
            _flow.Dock = DockStyle.Fill;
            _flow.FlowDirection = FlowDirection.TopDown;
            _flow.WrapContents = false;
            _flow.AutoScroll = true;
            _flow.BackColor = Ui.SideBg;
            _flow.Padding = new Padding(16, 12, 16, 14);
            side.Controls.Add(_flow);

            Boot.Mark("C5 状态条");
            // ── 状态条 ────────────────────────────────────────────────
            _status = new StatusBar();
            _status.Dock = DockStyle.Bottom;
            _status.LeftText = "就绪";
            _status.RightText = "MIT License";

            Boot.Mark("C6 内容区");
            // ── 右侧内容区 ────────────────────────────────────────────
            Panel content = new Panel();
            content.Dock = DockStyle.Fill;
            content.BackColor = Ui.Bg;
            content.Tag = "content";
            content.Padding = new Padding(20, 16, 20, 14);

            _split = new SplitContainer();
            _split.Dock = DockStyle.Fill;
            _split.Orientation = Orientation.Horizontal;
            _split.SplitterWidth = 14;
            _split.BackColor = Ui.Bg;
            _split.Panel1.BackColor = Ui.Bg;
            _split.Panel2.BackColor = Ui.Bg;

            Boot.Mark("C7 体检卡片");
            // 卡片一：体检结果
            Card card1 = new Card();
            card1.Dock = DockStyle.Fill;
            card1.Padding = new Padding(1, 1, 1, 1);

            _chips = new ChipBar();
            _chips.Dock = DockStyle.Top;

            Panel listHost = new Panel();
            listHost.Dock = DockStyle.Fill;
            listHost.BackColor = Ui.Surface;
            listHost.Tag = "surface";
            listHost.Padding = new Padding(12, 8, 12, 12);

            _list = new ThemedListView();
            _list.Dock = DockStyle.Fill;
            ImageList iml = new ImageList();
            iml.ImageSize = new Size(1, 24);
            _list.SmallImageList = iml;
            _list.Columns.Add("状态", 62);
            _list.Columns.Add("检查项", 208);
            _list.Columns.Add("当前值", 246);
            _list.Columns.Add("建议", 380);
            _list.Resize += delegate { FitColumns(); };

            _corner = new CornerMask(_list);
            _corner.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _vbar = new MiniScrollBar(_list);
            _vbar.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right;
            _list.ScrollChanged += delegate { _vbar.Sync(); };
            _list.Resize += delegate { PlaceBar(); };

            listHost.Controls.Add(_corner);
            listHost.Controls.Add(_vbar);
            listHost.Controls.Add(_list);
            card1.Controls.Add(listHost);
            card1.Controls.Add(_chips);

            Boot.Mark("C8 日志卡片");
            // 卡片二：运行日志
            Card card2 = new Card();
            card2.Dock = DockStyle.Fill;
            card2.Padding = new Padding(1, 1, 1, 1);

            Panel logHead = new Panel();
            logHead.Dock = DockStyle.Top;
            logHead.Height = 44;
            logHead.BackColor = Ui.Surface;
            logHead.Tag = "surface";

            Label logTitle = new Label();
            logTitle.Text = "运行日志";
            logTitle.Font = Ui.Bold;
            logTitle.ForeColor = Ui.Text;
            logTitle.AutoSize = false;
            logTitle.SetBounds(14, 12, 160, 22);
            logHead.Controls.Add(logTitle);

            LinkText openLog = new LinkText();
            openLog.Text = "打开日志目录";
            openLog.Dock = DockStyle.Right;
            openLog.Width = 108;
            openLog.Margin = new Padding(0, 8, 12, 0);
            openLog.Click += delegate { OpenDir(Log.Dir); };
            logHead.Controls.Add(openLog);

            Panel logHost = new Panel();
            logHost.Dock = DockStyle.Fill;
            logHost.BackColor = Ui.Surface;
            logHost.Tag = "surface";
            logHost.Padding = new Padding(12, 0, 12, 12);

            DarkBox box = new DarkBox();
            box.Dock = DockStyle.Fill;
            _log = box.Inner;

            logHost.Controls.Add(box);
            card2.Controls.Add(logHost);
            card2.Controls.Add(logHead);

            Boot.Mark("C9 组装控件");
            _split.Panel1.Controls.Add(card1);
            _split.Panel2.Controls.Add(card2);
            content.Controls.Add(_split);

            Controls.Add(content);
            Controls.Add(side);
            Controls.Add(_status);
            Controls.Add(_header);

            Boot.Mark("C10 侧栏按钮");
            BuildButtons();
            Boot.Mark("C10 ok");

            Boot.Mark("C11 主题分段");
            _seg = new Segmented();
            _seg.Selected = (int)saved;
            _seg.Changed += delegate { OnThemeChanged(); };
            _header.RightSlot = _seg;
            _header.LayoutSlot();
            Ui.ApplyTree(this);

            Boot.Mark("C12 构造完成");
            Log.Sink = AppendLog;
            Load += delegate
            {
                Boot.Mark("窗体 Load，SafeMode={0}", Program.SafeMode);
                if (Program.SafeMode) return;
                try { RunJob("启动诊断", delegate { ShowDiag(RunDiagSafe()); }); }
                catch (Exception ex) { Boot.Mark("启动诊断异常：{0}", ex); }
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Boot.Mark("窗体 OnShown 进入");
            ApplyCaption();
            try { _split.SplitterDistance = Math.Max(240, _split.Height * 56 / 100); }
            catch { }
            FitColumns();
            Boot.Mark("窗体 OnShown 完成");
        }

        /// <summary>
        /// 取窗口图标。三路兜底：
        /// 1) 嵌入资源里的 app-ui.ico（DIB 帧，.NET 认）；
        /// 2) 万一还是读不出来，就把它当位图解码，用 GDI 转成 Icon 句柄；
        /// 3) 再不济直接读 exe 自己的图标资源。
        /// </summary>
        static Icon LoadAppIcon()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string res = null;
            try
            {
                foreach (string n in asm.GetManifestResourceNames())
                    if (n.EndsWith(".ico", StringComparison.OrdinalIgnoreCase)) { res = n; break; }
            }
            catch { }

            if (res != null)
            {
                try
                {
                    using (Stream s = asm.GetManifestResourceStream(res))
                    {
                        if (s != null)
                        {
                            byte[] buf = new byte[s.Length];
                            s.Read(buf, 0, buf.Length);
                            try { return new Icon(new MemoryStream(buf), 32, 32); }
                            catch (Exception e1)
                            {
                                Boot.Mark("图标：Icon 解析失败，改用位图：{0}", e1.Message);
                                using (MemoryStream ms = new MemoryStream(buf))
                                using (Bitmap bmp = new Bitmap(ms))
                                    return Icon.FromHandle(bmp.GetHicon());
                            }
                        }
                    }
                }
                catch (Exception e2) { Boot.Mark("图标：资源读取失败：{0}", e2.Message); }
            }

            try { return Icon.ExtractAssociatedIcon(Uac.SelfPath); }
            catch (Exception e3) { Boot.Mark("图标：EXE 图标也读不到：{0}", e3.Message); }
            return null;
        }

        void PlaceBar()
        {
            if (_vbar == null || _list == null) return;
            int right = _list.Right - _vbar.Width - 2;
            _vbar.SetBounds(right, _list.Top, _vbar.Width, _list.Height);
            _vbar.BringToFront();
            _vbar.Sync();

            // 表头右端那块系统灰占位：按真实表头高度盖住
            int hh = _corner.HeaderHeight;
            _corner.SetBounds(_list.Right - _corner.Width, _list.Top, _corner.Width, hh + 1);
            _corner.BringToFront();
        }

        void FitColumns()
        {
            if (_list == null || _list.Columns.Count < 4) return;
            int w = _list.ClientSize.Width;
            if (w <= 0) return;
            int c0 = 62, c1 = 208, c2 = 246;
            int rest = w - c0 - c1 - c2 - 38;
            if (rest < 160) rest = 160;
            _list.Columns[0].Width = c0;
            _list.Columns[1].Width = c1;
            _list.Columns[2].Width = c2;
            _list.Columns[3].Width = rest;
        }

        void AppendLog(string line)
        {
            if (IsDisposed) return;
            try
            {
                if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLog), line); return; }
                if (_log.TextLength > 400000) _log.Clear();
                _log.AppendText(line + Environment.NewLine);
            }
            catch { }
        }

        // ── 侧栏按钮 ──────────────────────────────────────────────────────

        FlatButton NewButton(string text, Glyph glyph, bool primary, int height, Action act)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Icon = glyph;
            b.Primary = primary;
            b.Height = height;
            b.Width = 216;
            b.Margin = new Padding(0, 0, 0, primary ? 8 : 4);
            b.Click += delegate { try { act(); } catch (Exception ex) { Log.Err("操作失败：{0}", ex.Message); } };
            return b;
        }

        SectionHeader NewSection(string text, bool expanded)
        {
            SectionHeader s = new SectionHeader();
            s.Text = text;
            s.Width = 216;
            s.Margin = new Padding(0, 10, 0, 6);
            s.Expanded = expanded;
            return s;
        }

        void BuildButtons()
        {
            _flow.Controls.Add(NewButton("一键修复", Glyph.Bolt, true, 42, delegate { FixAll(); }));
            _flow.Controls.Add(NewButton("重新诊断", Glyph.Search, false, 38, delegate { RunJob("诊断", delegate { ShowDiag(RunDiagSafe()); }); }));
            _flow.Controls.Add(NewButton("导出诊断报告", Glyph.Doc, false, 38, delegate { Export(); }));

            SectionHeader s1 = NewSection("单项修复", false);
            _flow.Controls.Add(s1);
            SectionAdd(s1, NewButton("网络发现", Glyph.Network, false, 34, delegate { RunJob("修复网络发现", delegate { Report(Fixes.Discovery(_os)); }); }));
            SectionAdd(s1, NewButton("文件和打印机共享", Glyph.Share, false, 34, delegate { RunJob("修复文件共享", delegate { Report(Fixes.Sharing(_os)); }); }));
            SectionAdd(s1, NewButton("允许来宾访问", Glyph.None, false, 34, delegate { Guest(true); }));
            SectionAdd(s1, NewButton("关闭来宾访问", Glyph.None, false, 34, delegate { Guest(false); }));
            SectionAdd(s1, NewButton("SMB1 兼容", Glyph.None, false, 34, delegate { Smb1(); }));
            SectionAdd(s1, NewButton("SMB 签名兼容", Glyph.None, false, 34, delegate { RunJob("签名兼容", delegate { Report(Fixes.SigningCompat(_os)); }); }));
            SectionAdd(s1, NewButton("NetBIOS 启用", Glyph.None, false, 34, delegate { RunJob("NetBIOS", delegate { Report(Fixes.Netbios(_os)); }); }));

            SectionHeader s2 = NewSection("共享与账号", true);
            _flow.Controls.Add(s2);
            SectionAdd(s2, NewButton("新建共享…", Glyph.Share, false, 34, delegate { NewShare(); }));
            SectionAdd(s2, NewButton("删除共享…", Glyph.Trash, false, 34, delegate { DelShare(); }));
            SectionAdd(s2, NewButton("查看共享", Glyph.List, false, 34, delegate { RunJob("列共享", delegate { ListShares(); }); }));
            SectionAdd(s2, NewButton("共享账号…", Glyph.User, false, 34, delegate { Accounts(); }));
            SectionAdd(s2, NewButton("清理凭据缓存", Glyph.Key, false, 34, delegate { CleanCreds(); }));

            SectionHeader s4 = NewSection("电源与防休眠", true);
            _flow.Controls.Add(s4);
            SectionAdd(s4, NewButton("共享时保持不休眠", Glyph.Power, false, 34, delegate { ApplyPower(); }));
            SectionAdd(s4, NewButton("恢复原电源设置", Glyph.Undo, false, 34, delegate { RestorePower(); }));

            SectionHeader s5 = NewSection("老设备兼容", false);
            _flow.Controls.Add(s5);
            SectionAdd(s5, NewButton("兼容补丁…", Glyph.Share, false, 34, delegate { CompatPatches(); }));
            SectionAdd(s5, NewButton("清理多连接(1219)", Glyph.Undo, false, 34, delegate { ClearMulti(); }));

            SectionHeader s3 = NewSection("网络与恢复", false);
            _flow.Controls.Add(s3);
            SectionAdd(s3, NewButton("网卡 IP 设置…", Glyph.Network, false, 34, delegate { IpDialog(); }));
            SectionAdd(s3, NewButton("回滚上次改动", Glyph.Undo, false, 34, delegate { Rollback(); }));
            SectionAdd(s3, NewButton("打开日志目录", Glyph.Folder, false, 34, delegate { OpenDir(Log.Dir); }));
        }

        void SectionAdd(SectionHeader s, FlatButton b)
        {
            _flow.Controls.Add(b);
            s.Items.Add(b);
            b.Visible = s.Expanded;
        }

        // ── 任务执行 ──────────────────────────────────────────────────────

        void RunJob(string name, Action work)
        {
            if (_busy) { Log.Warn("上一个操作还在进行，请稍候…"); return; }
            _busy = true;
            _status.LeftText = name + " 进行中…";
            _status.Invalidate();
            SetButtons(false);
            Boot.Mark("J1 任务开始：{0}", name);
            Thread t = new Thread(delegate()
            {
                try { work(); Boot.Mark("J2 任务结束：{0}", name); }
                catch (Exception ex) { Log.Err("{0} 失败：{1}", name, ex.Message); }
                finally
                {
                    try
                    {
                        BeginInvoke(new Action(delegate()
                        {
                            _busy = false;
                            SetButtons(true);
                            if (!_status.LeftText.EndsWith("进行中…"))
                            {
                                _status.LeftText = "就绪";
                                _status.Invalidate();
                            }
                        }));
                    }
                    catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        void SetButtons(bool enabled)
        {
            foreach (Control c in _flow.Controls)
            {
                FlatButton b = c as FlatButton;
                if (b != null) b.Enabled = enabled;
            }
        }

        /// <summary>后台线程也能安全调用的提示框（直接用 this 当 owner 会跨线程）。</summary>
        void Info(string msg)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Info), msg); return; }
            MessageBox.Show(this, msg, AppInfo.Title);
        }

        void Report(Fixes.Result r)
        {
            if (InvokeRequired) { BeginInvoke(new Action<Fixes.Result>(Report), r); return; }
            _status.LeftText = r.Ok ? "完成：" + r.Name : "未完全成功：" + r.Name;
            _status.Invalidate();
            ShowDiag(RunDiagSafe());
        }

        /// <summary>诊断一律在子进程里跑：WMI/COM 崩了也带不走界面。</summary>
        List<Check> RunDiagSafe()
        {
            string why;
            List<Check> list = Diag.RunIsolated(_os, out why);
            if (list != null) return list;
            Boot.Mark("隔离诊断失败：{0}", why);
            List<Check> fallback = new List<Check>();
            Check c = new Check();
            c.Group = "环境";
            c.Name = "诊断子进程";
            c.Level = Check.Warn;
            c.Detail = "没能取到诊断结果";
            c.Hint = why;
            fallback.Add(c);
            return fallback;
        }

        void ShowDiag(List<Check> list)
        {
            if (InvokeRequired) { BeginInvoke(new Action<List<Check>>(ShowDiag), list); return; }
            Boot.Mark("G1 填充列表 {0} 项", list.Count);
            int pass = 0, warn = 0, fail = 0;
            ListViewItem[] items = new ListViewItem[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                Check c = list[k];
                ListViewItem it = new ListViewItem(c.LevelText);
                it.SubItems.Add(c.Group + " / " + c.Name);
                it.SubItems.Add(c.Detail);
                it.SubItems.Add(c.Hint);
                it.Tag = c.Level;
                if (c.Level == Check.Pass) pass++;
                else if (c.Level == Check.Warn) warn++;
                else fail++;
                items[k] = it;
            }
            // 一次性 AddRange：逐条 Add 时 owner-draw 会先按旧列宽画一遍，
            // 结果前几行只剩状态列（之前几版的空白行就是这么来的）
            _list.Items.Clear();
            _list.Items.AddRange(items);
            FitColumns();
            // 布局稳定后再刷一次，别在同一帧里 Refresh（会画到还没算好的行矩形）
            if (_list.IsHandleCreated)
                _list.BeginInvoke((MethodInvoker)delegate
                {
                    _list.Invalidate();
                    PlaceBar();
                });
            _chips.Set(pass, warn, fail, "共 " + list.Count + " 项 · " + DateTime.Now.ToString("HH:mm:ss") + " 检查");
            _status.LeftText = "日志：" + Log.FilePath;
            _status.Invalidate();
        }

        // ── 动作 ──────────────────────────────────────────────────────────

        void FixAll()
        {
            if (MessageBox.Show(this,
                "将依次执行：\n\n" +
                "· 开启客户端服务（让本机能访问别人的共享）\n" +
                "· 修复网络发现（服务 + 防火墙 + 网络位置）\n" +
                "· 修复文件和打印机共享（含 445 端口）\n" +
                (_os.IsWin11_24H2 ? "· 关闭 SMB 强制签名（24H2 老 NAS 兼容）\n" : "") +
                (_os.IsWin7 ? "· 启用 SMB1 兼容\n" : "") +
                "\n所有改动都会记账，可一键回滚。继续？",
                "一键修复", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

            RunJob("一键修复", delegate()
            {
                List<Fixes.Result> r = Fixes.All(_os, false, _os.IsWin7);
                Log.Info("\n" + Fixes.ToText(r));
                Report(r[r.Count - 1]);
            });
        }

        void Guest(bool allow)
        {
            if (allow && MessageBox.Show(this,
                "允许来宾访问 = 关闭密码保护共享 + 启用 Guest。\n任何能连到本网的人都能读写你开放的共享。\n只在完全可信的内网使用，用完请关掉。\n\n确定继续？",
                "安全提示", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            RunJob(allow ? "允许来宾" : "关闭来宾", delegate { Report(Fixes.GuestAccess(_os, allow)); });
        }

        void Smb1()
        {
            if (MessageBox.Show(this,
                "SMB1 是 2017 年就被微软判定为不安全的老协议（勒索病毒主要通道）。\n只有在必须访问老 XP / 老 NAS / 老打印服务器时才开启。\n\n继续？",
                "安全提示", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            RunJob("SMB1 兼容", delegate { Report(Fixes.Smb1Compat(_os)); });
        }

        void Export()
        {
            RunJob("导出报告", delegate()
            {
                List<Check> list = Diag.Run(_os);
                string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reports");
                string p = Diag.SaveReport(dir, list, _os);
                if (p.Length > 0) OpenDir(dir);
            });
        }

        void ListShares()
        {
            List<ShareInfo> s = ShareOps.List();
            if (s.Count == 0) { Log.Info("当前没有共享。"); return; }
            foreach (ShareInfo i in s) Log.Info("共享：{0}", i.Display);
        }

        void DelShare()
        {
            List<ShareInfo> s = ShareOps.List();
            if (s.Count == 0) { MessageBox.Show(this, "当前没有共享。", AppInfo.Title); return; }
            using (Form dlg = UiForm.New("删除共享", 440, 210))
            {
                ListBox lb = new ListBox();
                lb.BorderStyle = BorderStyle.None;
                lb.Font = Ui.Base;
                lb.BackColor = Ui.Surface;
                lb.ForeColor = Ui.Text;
                lb.IntegralHeight = false;
                lb.SetBounds(24, 56, 392, 92);
                foreach (ShareInfo i in s) lb.Items.Add(i.Name);
                if (lb.Items.Count > 0) lb.SelectedIndex = 0;
                dlg.Controls.Add(lb);
                dlg.Controls.Add(UiForm.Text("只删除共享入口，不动磁盘上的文件。", 24, 26, 392));

                FlatButton ok = UiForm.Button("删除", true, 88, 34);
                ok.SetBounds(240, 160, 88, 34);
                ok.DialogResult = DialogResult.OK;
                FlatButton cancel = UiForm.Button("取消", false, 88, 34);
                cancel.SetBounds(336, 160, 88, 34);
                cancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(ok);
                dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;

                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string name = Convert.ToString(lb.SelectedItem);
                if (name.Length == 0) return;
                if (MessageBox.Show(this, "确定删除共享「" + name + "」？\n（只删除共享，不删除磁盘上的文件）", "确认",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                RunJob("删除共享", delegate()
                {
                    bool done = ShareOps.Delete(name);
                    Info(done ? "已删除共享「" + name + "」。磁盘上的文件没有动。" : "删除失败，原因见日志面板。");
                });
            }
        }

        void Accounts()
        {
            using (AccountDialog dlg = new AccountDialog())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string who = dlg.Account;
                if (who.Length == 0) return;

                if (dlg.DeleteMode)
                {
                    if (MessageBox.Show(this, "删除账号「" + who + "」？\n\n所有用它的共享会立刻失去访问权限，需要重建账号再改授权。",
                        "确认删除账号", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                    RunJob("删除账号", delegate()
                    {
                        string err;
                        bool done = AccountOps.Remove(who, out err);
                        Info(done ? "账号「" + who + "」已删除。" : "删除失败：" + err);
                    });
                    return;
                }

                if (dlg.PlainAccount && MessageBox.Show(this,
                    "「" + who + "」是普通本机账号，改它的密码会同时改变这台电脑的登录密码。\n确定继续？",
                    "确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;

                string pwd = dlg.Password;
                bool deny = dlg.DenyLogon;
                RunJob("重置共享账号密码", delegate()
                {
                    string err;
                    bool done = AccountOps.ResetPassword(who, pwd, deny, out err);
                    Info(done
                        ? "账号「" + who + "」的密码已换成新的。\n\n已经连着的电脑不会立刻断开；别人下次连接时要用新密码。"
                        : "重置失败：" + err);
                });
            }
        }

        void ApplyPower()
        {
            DialogResult r = MessageBox.Show(this,
                "将设置：\n\n· 不再自动睡眠、不休眠\n· 硬盘不关闭\n· 10 分钟无操作只关屏幕\n\n笔记本用电池时也要保持不休眠吗？（台式机选「否」即可）",
                "共享时保持不休眠", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            bool alsoBattery = (r == DialogResult.Yes);
            RunJob("设置电源", delegate()
            {
                string err;
                bool ok = PowerOps.Apply(alsoBattery, out err);
                Info(ok ? "已设置：不会自动睡眠/休眠，10 分钟无操作只关屏幕。\n\n原设置已备份，随时可点「恢复原电源设置」。" : "设置失败：" + err);
            });
        }

        void RestorePower()
        {
            if (MessageBox.Show(this, "把电源设置恢复到用本工具之前的状态？", "恢复电源设置",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            RunJob("恢复电源", delegate()
            {
                string err;
                bool ok = PowerOps.Restore(out err);
                Info(ok ? "已恢复原来的电源设置。" : "没有恢复：" + err);
            });
        }

        void NewShare()
        {
            using (ShareDialog dlg = new ShareDialog(_os))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                RunJob("创建共享", delegate()
                {
                    string err;
                    if (ShareOps.Create(dlg.Path, dlg.ShareName, dlg.Mode, dlg.Account, dlg.Password, dlg.ReadOnly, out err))
                    {
                        Log.Ok("访问地址：{0}", ShareOps.AccessHint(dlg.ShareName));
                        if (dlg.KeepAwake)
                        {
                            string perr;
                            if (!PowerOps.Apply(false, out perr)) Log.Warn("电源设置没成功：{0}", perr);
                        }
                        Info("共享已创建。\n\n访问地址：\n" + ShareOps.AccessHint(dlg.ShareName) +
                            (dlg.Mode == "account" ? "\n\n账号：" + dlg.Account + "\n密码请当面告知，不要发聊天。" : ""));
                    }
                    else Info("创建失败：" + err);
                });
            }
        }

        void CompatPatches()
        {
            using (CompatDialog dlg = new CompatDialog(_os))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                List<string> ids = dlg.Selected;
                if (ids.Count == 0) { Log.Info("没有勾选任何项目，未做改动"); return; }

                RunJob("兼容补丁", delegate
                {
                    foreach (string id in ids)
                    {
                        string tail;
                        bool ok = Compat.Apply(id, _os, out tail);
                        if (ok) Log.Ok(tail); else Log.Warn(tail);
                    }
                    Log.Info("兼容补丁执行完毕；改动已记账，可用「回滚上次改动」整体撤销");
                    ShowDiag(RunDiagSafe());
                });
            }
        }

        void ClearMulti()
        {
            List<string> maps = Compat.Mappings();
            using (Form dlg = UiForm.New("清理多重连接", 460, 240))
            {
                dlg.Controls.Add(UiForm.Text("「不允许一个用户使用多个用户名与服务器建立多个连接」就是这个原因。", 24, 24, 412));
                dlg.Controls.Add(UiForm.Text("当前 " + maps.Count + " 条已连网络位置：", 24, 60, 412));
                string preview = maps.Count == 0 ? "（无）" : string.Join("，", maps.ToArray());
                if (preview.Length > 90) preview = preview.Substring(0, 90) + "…";
                Label box = UiForm.Text(preview, 24, 84, 412);
                box.Height = 40;
                box.ForeColor = Ui.Text;
                dlg.Controls.Add(box);
                dlg.Controls.Add(UiForm.Text("会断开全部映射，并删除这些服务器的已保存凭据。", 24, 130, 412));

                FlatButton ok = UiForm.Button("断开并清理", true, 116, 34);
                FlatButton cancel = UiForm.Button("取消", false, 88, 34);
                ok.SetBounds(230, 178, 116, 34);
                cancel.SetBounds(354, 178, 88, 34);
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                dlg.Controls.Add(ok);
                dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
            }

            RunJob("清理多连接", delegate
            {
                string tail;
                bool ok = Compat.ClearMultiUse(out tail);
                if (ok) Log.Ok(tail); else Log.Err(tail);
                ShowDiag(RunDiagSafe());
            });
        }

        void IpDialog()
        {
            List<Adapter> ads = NetCfg.GetAdapters();
            if (ads.Count == 0) { MessageBox.Show(this, "没有已启用的网卡。", AppInfo.Title); return; }
            using (Form dlg = UiForm.New("网卡 IP 设置", 560, 380))
            {
                ComboBox cb = new ComboBox();
                cb.DropDownStyle = ComboBoxStyle.DropDownList;
                cb.Font = Ui.Base;
                cb.SetBounds(24, 56, 512, 26);
                foreach (Adapter a in ads) cb.Items.Add(a.Display);
                cb.SelectedIndex = 0;
                dlg.Controls.Add(cb);
                dlg.Controls.Add(UiForm.Text("网卡", 24, 30, 200));

                FlatInput ip = UiForm.Input(dlg, "IP 地址", 24, 100, 240);
                FlatInput mask = UiForm.Input(dlg, "子网掩码", 288, 100, 248);
                FlatInput gw = UiForm.Input(dlg, "默认网关", 24, 172, 240);
                FlatInput dns = UiForm.Input(dlg, "DNS", 288, 172, 248);

                Adapter cur = ads[0];
                ip.Text = cur.Ip; mask.Text = cur.Mask; gw.Text = cur.Gateway;
                dns.Text = cur.Dns.Length > 0 ? cur.Dns : "223.5.5.5";
                cb.SelectedIndexChanged += delegate
                {
                    Adapter a = ads[cb.SelectedIndex];
                    ip.Text = a.Ip; mask.Text = a.Mask; gw.Text = a.Gateway;
                    dns.Text = a.Dns.Length > 0 ? a.Dns : "223.5.5.5";
                };

                FlatButton dhcp = UiForm.Button("改回自动获取", false, 132, 36);
                dhcp.SetBounds(24, 316, 132, 36);
                dhcp.Click += delegate
                {
                    Adapter a = ads[cb.SelectedIndex];
                    string err;
                    if (NetCfg.SetDhcp(a.Guid, out err)) MessageBox.Show(dlg, "已改为自动获取。", AppInfo.Title);
                    else MessageBox.Show(dlg, "失败：" + err, AppInfo.Title);
                };
                FlatButton ok = UiForm.Button("应用静态 IP", true, 124, 36);
                ok.SetBounds(292, 316, 124, 36);
                ok.DialogResult = DialogResult.OK;
                FlatButton cancel = UiForm.Button("取消", false, 96, 36);
                cancel.SetBounds(428, 316, 96, 36);
                cancel.DialogResult = DialogResult.Cancel;

                dlg.Controls.Add(dhcp);
                dlg.Controls.Add(ok);
                dlg.Controls.Add(cancel);
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                Adapter sel = ads[cb.SelectedIndex];
                string e2;
                if (!NetCfg.SetStatic(sel.Guid, ip.Text.Trim(), mask.Text.Trim(), gw.Text.Trim(), dns.Text.Trim(), out e2))
                    MessageBox.Show(this, "设置失败：" + e2, AppInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                else Log.Ok("静态 IP 已应用：{0}", ip.Text);
            }
        }

        void CleanCreds()
        {
            string outp = Creds.List();
            List<string> targets = new List<string>();
            foreach (string raw in outp.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (Txt.Has(line, "Target:") || Txt.Has(line, "目标:"))
                {
                    string t = Txt.Value(line);
                    if (t.Length > 0) targets.Add(t);
                }
            }
            if (targets.Count == 0) { MessageBox.Show(this, "没有缓存任何网络凭据。", AppInfo.Title); return; }
            if (MessageBox.Show(this, "发现 " + targets.Count + " 条网络凭据，清空它们？\n（下次连接会重新提示输入账号密码）",
                "清理凭据", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            RunJob("清理凭据", delegate()
            {
                int n = 0;
                foreach (string t in targets) if (Creds.Clear(t)) n++;
                Log.Ok("已清理 {0}/{1} 条凭据", n, targets.Count);
            });
        }

        void Rollback()
        {
            string file = Journal.Latest(AppDomain.CurrentDomain.BaseDirectory);
            if (file.Length == 0) { MessageBox.Show(this, "没有找到回滚账本。", AppInfo.Title); return; }
            DialogResult r = MessageBox.Show(this,
                "回滚账本：\n" + Path.GetFileName(file) + "\n\n是：回滚并删除本工具创建的账号\n否：回滚但保留账号\n取消：不动",
                "回滚上次改动", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (r == DialogResult.Cancel) return;
            bool del = r == DialogResult.Yes;
            RunJob("回滚", delegate()
            {
                int n = Journal.Rollback(file, del);
                MessageBox.Show(this, "回滚完成，处理了 " + n + " 项。建议重启电脑确认。", AppInfo.Title);
            });
        }

        void OpenDir(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { Log.Warn("打开目录失败：{0}", ex.Message); }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  对话框统一样式的小工具
    // ═══════════════════════════════════════════════════════════════════════

    // ═══════════════════════════════════════════════════════════════════════
    //  老设备兼容补丁对话框
    // ═══════════════════════════════════════════════════════════════════════

    public sealed class CompatDialog : Form
    {
        readonly List<Compat.Item> _items;
        readonly List<CheckBox> _checks = new List<CheckBox>();

        public List<string> Selected
        {
            get
            {
                List<string> ids = new List<string>();
                for (int i = 0; i < _checks.Count; i++)
                    if (_checks[i].Checked && _checks[i].Enabled) ids.Add(_items[i].Id);
                return ids;
            }
        }

        public CompatDialog(OsInfo os)
        {
            _items = Compat.Items(os);

            Text = "老设备兼容补丁";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(660, 560);
            Font = Ui.Base;
            BackColor = Ui.Surface;
            ForeColor = Ui.Text;

            Controls.Add(UiForm.Text("这些开关是在兼容老设备/老系统，会降低一点本机安全性，所以不进「一键修复」。勾选后点应用，全部改动可回滚。", 24, 18, 612));

            int y = 48;
            for (int i = 0; i < _items.Count; i++)
            {
                Compat.Item it = _items[i];
                string title = it.Title;
                if (it.Applied) title += "　（当前已生效）";

                CheckBox cb = new CheckBox();
                cb.Text = title;
                cb.Font = Ui.Base;
                cb.ForeColor = Ui.Text;
                cb.BackColor = Ui.Surface;
                cb.SetBounds(24, y, 612, 24);
                if (it.Applied) { cb.Checked = false; cb.Enabled = false; if (it.Id == "multiuse") cb.Enabled = true; }
                Controls.Add(cb);
                _checks.Add(cb);

                y += 24;
                Label d = UiForm.Text(it.Detail, 44, y, 588);
                int lines = 1 + it.Detail.Length / 46;
                if (lines > 3) lines = 3;
                d.Height = 16 * lines + 2;
                Controls.Add(d);
                y += d.Height + 2;

                if (it.Risk.Length > 0)
                {
                    Label r = UiForm.Text("代价：" + it.Risk, 44, y, 588);
                    r.ForeColor = Ui.Warn;
                    Controls.Add(r);
                    y += 20;
                }
                y += 8;
            }

            FlatButton ok = UiForm.Button("应用所选", true, 108, 34);
            FlatButton cancel = UiForm.Button("取消", false, 88, 34);
            ok.SetBounds(432, ClientSize.Height - 52, 108, 34);
            cancel.SetBounds(548, ClientSize.Height - 52, 88, 34);
            ok.DialogResult = DialogResult.OK;
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    public static class UiForm
    {
        public static Form New(string title, int w, int h)
        {
            Form f = new Form();
            f.Text = title;
            f.StartPosition = FormStartPosition.CenterParent;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.MinimizeBox = false;
            f.MaximizeBox = false;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(w, h);
            f.Font = Ui.Base;
            f.BackColor = Ui.Surface;
            f.ForeColor = Ui.Text;
            try { f.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            return f;
        }

        public static Label Text(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.SetBounds(x, y, w, 18);
            l.Font = Ui.Small;
            l.Tag = "muted";
            l.ForeColor = Ui.Text2;
            l.BackColor = Ui.Surface;
            return l;
        }

        public static Label Field(string text, int x, int y, int w)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.SetBounds(x, y, w, 18);
            l.Font = Ui.Base;
            l.ForeColor = Ui.Text;
            l.BackColor = Ui.Surface;
            return l;
        }

        /// <summary>标签在上、输入框在下，返回输入框。</summary>
        public static FlatInput Input(Form host, string label, int x, int y, int w)
        {
            host.Controls.Add(Field(label, x, y, w));
            FlatInput t = new FlatInput();
            t.SetBounds(x, y + 22, w, 34);
            host.Controls.Add(t);
            return t;
        }

        public static FlatButton Button(string text, bool primary, int w, int h)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Primary = primary;
            b.Font = Ui.Base;
            b.Height = h;
            b.Width = w;
            return b;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  新建共享对话框
    // ═══════════════════════════════════════════════════════════════════════

    public sealed class ShareDialog : Form
    {
        readonly FlatInput _path;
        readonly FlatInput _name;
        readonly RadioButton _accountMode;
        readonly RadioButton _everyoneMode;
        readonly FlatInput _account;
        readonly FlatInput _pwd;
        readonly CheckBox _readOnly;
        readonly CheckBox _keepAwake;
        readonly OsInfo _os;

        public string Path { get { return _path.Text.Trim(); } }
        public string ShareName { get { return _name.Text.Trim(); } }
        public string Mode { get { return _everyoneMode.Checked ? "everyone" : "account"; } }
        public string Account { get { return _account.Text.Trim(); } }
        public string Password { get { return _pwd.Text; } }
        public bool ReadOnly { get { return _readOnly.Checked; } }
        public bool KeepAwake { get { return _keepAwake.Checked; } }

        public ShareDialog(OsInfo os)
        {
            _os = os;
            Text = "新建共享";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(600, 466);
            Font = Ui.Base;
            BackColor = Ui.Surface;
            ForeColor = Ui.Text;

            Controls.Add(UiForm.Text("给局域网内的其他电脑开放一个目录；权限同时作用在共享和 NTFS 两层。", 24, 20, 552));

            // 目录
            Controls.Add(UiForm.Field("共享目录", 24, 50, 200));
            _path = new FlatInput();
            _path.SetBounds(24, 72, 452, 34);
            Controls.Add(_path);

            FlatButton browse = UiForm.Button("浏览…", false, 84, 34);
            browse.SetBounds(488, 72, 84, 34);
            browse.Click += delegate
            {
                using (FolderBrowserDialog f = new FolderBrowserDialog())
                {
                    f.Description = "选择要共享的文件夹";
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        _path.Text = f.SelectedPath;
                        _name.Text = ShareOps.SuggestName(f.SelectedPath);
                    }
                }
            };
            Controls.Add(browse);

            // 共享名
            Controls.Add(UiForm.Field("共享名", 24, 116, 200));
            _name = new FlatInput();
            _name.SetBounds(24, 138, 220, 34);
            Controls.Add(_name);
            Controls.Add(UiForm.Text("他人看到的名字，只能用字母数字 _ - .", 256, 148, 320));

            // 分隔
            Panel divider = new Panel();
            divider.SetBounds(24, 184, 552, 1);
            divider.BackColor = Ui.Border;
            Controls.Add(divider);

            // 访问方式
            Label modeLabel = UiForm.Field("访问方式", 24, 198, 200);
            modeLabel.Font = Ui.Bold;
            Controls.Add(modeLabel);

            _accountMode = new RadioButton();
            _accountMode.Text = "专用账号（推荐）";
            _accountMode.SetBounds(24, 222, 200, 24);
            _accountMode.Checked = true;
            _accountMode.Font = Ui.Base;
            _accountMode.BackColor = Ui.Surface;
            _accountMode.ForeColor = Ui.Text;

            _everyoneMode = new RadioButton();
            _everyoneMode.Text = "Everyone（任何人可连，风险高）";
            _everyoneMode.SetBounds(236, 222, 340, 24);
            _everyoneMode.Font = Ui.Base;
            _everyoneMode.BackColor = Ui.Surface;
            _everyoneMode.ForeColor = Ui.Text;
            Controls.Add(_accountMode);
            Controls.Add(_everyoneMode);

            // 账号 / 密码
            Controls.Add(UiForm.Field("账号", 24, 258, 200));
            _account = new FlatInput();
            _account.SetBounds(24, 280, 240, 34);
            Controls.Add(_account);

            Controls.Add(UiForm.Field("密码", 288, 258, 200));
            _pwd = new FlatInput();
            _pwd.PasswordChar = '●';
            _pwd.SetBounds(288, 280, 240, 34);
            Controls.Add(_pwd);

            LinkText gen = new LinkText();
            gen.Text = "生成";
            gen.SetBounds(538, 288, 38, 20);
            gen.Click += delegate { _pwd.Text = SuggestPassword(); };
            Controls.Add(gen);

            _readOnly = new CheckBox();
            _readOnly.Text = "只读（对方只能打开、不能修改）";
            _readOnly.SetBounds(24, 330, 320, 24);
            _readOnly.Font = Ui.Base;
            _readOnly.BackColor = Ui.Surface;
            _readOnly.ForeColor = Ui.Text;
            Controls.Add(_readOnly);

            _keepAwake = new CheckBox();
            _keepAwake.Text = "建好后保持不休眠";
            _keepAwake.Checked = true;
            _keepAwake.SetBounds(356, 330, 220, 24);
            _keepAwake.Font = Ui.Base;
            _keepAwake.BackColor = Ui.Surface;
            _keepAwake.ForeColor = Ui.Text;
            Controls.Add(_keepAwake);

            Label tip = UiForm.Text("账号会创建在本机并禁止本地登录；" +
                (_os.IsModern ? "Win10/11 默认禁止来宾，用账号模式最稳。" : "Win7 下账号模式同样适用。") +
                " 密码至少 8 位，创建后请当面告知使用方。", 24, 360, 552);
            tip.Height = 38;
            Controls.Add(tip);

            _everyoneMode.CheckedChanged += delegate
            {
                bool on = _everyoneMode.Checked;
                _account.Enabled = !on;
                _pwd.Enabled = !on;
                gen.Enabled = !on;
            };

            FlatButton ok = UiForm.Button("创建共享", true, 112, 38);
            ok.SetBounds(340, 408, 112, 38);
            ok.DialogResult = DialogResult.OK;
            FlatButton cancel = UiForm.Button("取消", false, 96, 38);
            cancel.SetBounds(464, 408, 96, 38);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;

            ok.Click += delegate(object s, EventArgs e)
            {
                string err;
                if (!ShareOps.CheckPath(Path, out err)) { MessageBox.Show(this, err, Text); DialogResult = DialogResult.None; return; }
                if (!ShareOps.ValidName(ShareName)) { MessageBox.Show(this, "共享名只能含字母数字 _ - .（1–32 字符）", Text); DialogResult = DialogResult.None; return; }
                if (Mode == "account")
                {
                    if (!AccountOps.Validate(Account, out err)) { MessageBox.Show(this, err, Text); DialogResult = DialogResult.None; return; }
                    if (!AccountOps.StrongEnough(Password, out err)) { MessageBox.Show(this, err, Text); DialogResult = DialogResult.None; return; }
                }
                else if (MessageBox.Show(this, "Everyone 模式意味着同一网段任何人都能" + (ReadOnly ? "读取" : "读写") +
                    "这个目录。确定？", "风险确认", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                {
                    DialogResult = DialogResult.None;
                }
            };
        }

        static string SuggestPassword()
        {
            const string abc = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            Random r = new Random(Guid.NewGuid().GetHashCode());
            char[] c = new char[10];
            for (int i = 0; i < c.Length; i++) c[i] = abc[r.Next(abc.Length)];
            return new string(c);
        }
    }
}