using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace LanShareKit
{
    public enum ThemeKind { Auto, Light, Dark }

    /// <summary>主题化控件：切主题时只需重设内部颜色并重绘。</summary>
    public interface IThemed
    {
        void ApplyTheme();
    }

    /// <summary>
    /// 视觉层：两套调色板（浅色 / 深色）、字体回退链、自绘控件。
    /// 所有控件自绘，不依赖 FlatStyle 与系统主题，Win7–Win11 外观一致。
    /// </summary>
    public static class Ui
    {
        public static Color Bg = Color.FromArgb(0xF2, 0xF4, 0xF7);
        public static Color Surface = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static Color SideBg = Color.FromArgb(0xFA, 0xFB, 0xFC);
        public static Color Border = Color.FromArgb(0xE3, 0xE6, 0xEB);
        public static Color BorderSoft = Color.FromArgb(0xEC, 0xEF, 0xF3);
        public static Color Hover = Color.FromArgb(0xF4, 0xF6, 0xF9);
        public static Color Text = Color.FromArgb(0x1F, 0x23, 0x28);
        public static Color Text2 = Color.FromArgb(0x6B, 0x72, 0x80);
        public static Color Text3 = Color.FromArgb(0x9A, 0xA0, 0xA6);
        public static Color Accent = Color.FromArgb(0x25, 0x63, 0xEB);
        public static Color AccentDark = Color.FromArgb(0x1D, 0x4E, 0xD8);
        public static Color AccentPress = Color.FromArgb(0x1E, 0x40, 0xAF);
        public static Color Ok = Color.FromArgb(0x15, 0x80, 0x3D);
        public static Color Warn = Color.FromArgb(0xB4, 0x53, 0x09);
        public static Color Danger = Color.FromArgb(0xB9, 0x1C, 0x1C);
        public static Color OkBg = Color.FromArgb(0xE9, 0xF6, 0xED);
        public static Color WarnBg = Color.FromArgb(0xFD, 0xF4, 0xE6);
        public static Color DangerBg = Color.FromArgb(0xFB, 0xEB, 0xEB);
        public static Color LogBg = Color.FromArgb(0x0F, 0x11, 0x15);
        public static Color LogFg = Color.FromArgb(0xC9, 0xD1, 0xD9);
        public static Color BtnBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static Color BtnBorder = Color.FromArgb(0xE3, 0xE6, 0xEB);
        public static Color BtnHover = Color.FromArgb(0xF4, 0xF6, 0xF9);
        public static Color InputBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static Color SelBg = Color.FromArgb(0xEA, 0xF1, 0xFE);

        public static ThemeKind Preference = ThemeKind.Auto;
        public static bool IsDark;

        static void SetLight()
        {
            IsDark = false;
            Bg = Color.FromArgb(0xF2, 0xF4, 0xF7);
            Surface = Color.FromArgb(0xFF, 0xFF, 0xFF);
            SideBg = Color.FromArgb(0xFA, 0xFB, 0xFC);
            Border = Color.FromArgb(0xE3, 0xE6, 0xEB);
            BorderSoft = Color.FromArgb(0xEC, 0xEF, 0xF3);
            Hover = Color.FromArgb(0xF4, 0xF6, 0xF9);
            Text = Color.FromArgb(0x1F, 0x23, 0x28);
            Text2 = Color.FromArgb(0x6B, 0x72, 0x80);
            Text3 = Color.FromArgb(0x9A, 0xA0, 0xA6);
            Accent = Color.FromArgb(0x25, 0x63, 0xEB);
            AccentDark = Color.FromArgb(0x1D, 0x4E, 0xD8);
            AccentPress = Color.FromArgb(0x1E, 0x40, 0xAF);
            Ok = Color.FromArgb(0x15, 0x80, 0x3D);
            Warn = Color.FromArgb(0xB4, 0x53, 0x09);
            Danger = Color.FromArgb(0xB9, 0x1C, 0x1C);
            OkBg = Color.FromArgb(0xE9, 0xF6, 0xED);
            WarnBg = Color.FromArgb(0xFD, 0xF4, 0xE6);
            DangerBg = Color.FromArgb(0xFB, 0xEB, 0xEB);
            LogBg = Color.FromArgb(0xF6, 0xF7, 0xF9);
            LogFg = Color.FromArgb(0x24, 0x29, 0x2E);
            BtnBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
            BtnBorder = Color.FromArgb(0xE3, 0xE6, 0xEB);
            BtnHover = Color.FromArgb(0xF4, 0xF6, 0xF9);
            InputBg = Color.FromArgb(0xFF, 0xFF, 0xFF);
            SelBg = Color.FromArgb(0xEA, 0xF1, 0xFE);
        }

        static void SetDark()
        {
            IsDark = true;
            Bg = Color.FromArgb(0x0E, 0x11, 0x16);
            Surface = Color.FromArgb(0x16, 0x1A, 0x20);
            SideBg = Color.FromArgb(0x12, 0x16, 0x1C);
            Border = Color.FromArgb(0x26, 0x2C, 0x36);
            BorderSoft = Color.FromArgb(0x1F, 0x25, 0x2E);
            Hover = Color.FromArgb(0x1E, 0x24, 0x2D);
            Text = Color.FromArgb(0xE6, 0xE9, 0xEF);
            Text2 = Color.FromArgb(0x9A, 0xA4, 0xB2);
            Text3 = Color.FromArgb(0x6B, 0x76, 0x84);
            Accent = Color.FromArgb(0x3B, 0x82, 0xF6);
            AccentDark = Color.FromArgb(0x2F, 0x6F, 0xE0);
            AccentPress = Color.FromArgb(0x25, 0x59, 0xBE);
            Ok = Color.FromArgb(0x4A, 0xDE, 0x80);
            Warn = Color.FromArgb(0xFB, 0xBF, 0x24);
            Danger = Color.FromArgb(0xF8, 0x71, 0x71);
            OkBg = Color.FromArgb(0x12, 0x25, 0x1A);
            WarnBg = Color.FromArgb(0x2A, 0x1E, 0x10);
            DangerBg = Color.FromArgb(0x2A, 0x14, 0x14);
            LogBg = Color.FromArgb(0x0B, 0x0D, 0x11);
            LogFg = Color.FromArgb(0xC9, 0xD1, 0xD9);
            BtnBg = Color.FromArgb(0x1E, 0x24, 0x2D);
            BtnBorder = Color.FromArgb(0x2C, 0x34, 0x40);
            BtnHover = Color.FromArgb(0x26, 0x2E, 0x39);
            InputBg = Color.FromArgb(0x12, 0x16, 0x1C);
            SelBg = Color.FromArgb(0x1B, 0x2A, 0x44);
        }

        /// <summary>系统是否偏好深色（Win10 1809+ 读 AppsUseLightTheme；Win7/8 恒为浅色）。</summary>
        public static bool SystemPrefersDark()
        {
            try
            {
                int v = Reg.ReadInt(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                                    "AppsUseLightTheme", 1);
                return v == 0;
            }
            catch { return false; }
        }

        public static void Apply(ThemeKind kind)
        {
            Preference = kind;
            bool dark = kind == ThemeKind.Dark || (kind == ThemeKind.Auto && SystemPrefersDark());
            if (dark) SetDark(); else SetLight();
        }

        /// <summary>递归把当前调色板刷到已有控件上。</summary>
        public static void ApplyTree(Control root)
        {
            if (root == null) return;
            IThemed t = root as IThemed;
            if (t != null) t.ApplyTheme();
            else
            {
                string tag = root.Tag as string;
                if (root is Form)
                {
                    root.BackColor = Bg;
                    root.ForeColor = Text;
                }
                else if (root is Panel)
                {
                    if (tag == "side") root.BackColor = SideBg;
                    else if (tag == "surface") root.BackColor = Surface;
                    else if (tag == "content") root.BackColor = Bg;
                }
                else if (root is Label)
                {
                    root.BackColor = Surface;
                    root.ForeColor = tag == "muted" ? Text2 : Text;
                }
                else if (root is CheckBox || root is RadioButton)
                {
                    root.BackColor = Surface;
                    root.ForeColor = Text;
                }
                else if (root is ListView)
                {
                    root.BackColor = Surface;
                    root.ForeColor = Text;
                }
            }
            root.Invalidate(true);
            foreach (Control c in root.Controls) ApplyTree(c);
        }

        static Font _base, _bold, _small, _smallBold, _h1, _mono, _monoSm;
        public static string FontName = "";

        public static void Init()
        {
            Boot.Mark("F1 字体探测");
            string[] chain = new string[] { "Microsoft YaHei UI", "Microsoft YaHei", "微软雅黑", "Segoe UI", "Tahoma", "Arial" };
            FontName = SystemFonts.MessageBoxFont.Name;
            foreach (string n in chain)
                if (Installed(n)) { FontName = n; break; }

            Boot.Mark("F2 字体名={0}", FontName);
            _base = new Font(FontName, 9f, FontStyle.Regular, GraphicsUnit.Point);
            _bold = new Font(FontName, 9f, FontStyle.Bold, GraphicsUnit.Point);
            _small = new Font(FontName, 8f, FontStyle.Regular, GraphicsUnit.Point);
            _smallBold = new Font(FontName, 8f, FontStyle.Bold, GraphicsUnit.Point);
            _h1 = new Font(FontName, 14f, FontStyle.Regular, GraphicsUnit.Point);
            string mono = Installed("Consolas") ? "Consolas" : "Courier New";
            _mono = new Font(mono, 8.5f, FontStyle.Regular, GraphicsUnit.Point);
            _monoSm = new Font(mono, 8f, FontStyle.Regular, GraphicsUnit.Point);
            Boot.Mark("F3 字体就绪");
        }

        static bool Installed(string name)
        {
            try
            {
                using (InstalledFontCollection col = new InstalledFontCollection())
                    foreach (FontFamily f in col.Families)
                        if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch { }
            return false;
        }

        public static Font Base { get { if (_base == null) Init(); return _base; } }
        public static Font Bold { get { if (_bold == null) Init(); return _bold; } }
        public static Font Small { get { if (_small == null) Init(); return _small; } }
        public static Font SmallBold { get { if (_smallBold == null) Init(); return _smallBold; } }
        public static Font H1 { get { if (_h1 == null) Init(); return _h1; } }
        public static Font Mono { get { if (_mono == null) Init(); return _mono; } }
        public static Font MonoSm { get { if (_monoSm == null) Init(); return _monoSm; } }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0 || d > r.Width || d > r.Height) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Icon(Graphics g, Glyph glyph, Rectangle box, Color color, float stroke)
        {
            if (glyph == Glyph.None) return;
            float sx = box.Width / 16f, sy = box.Height / 16f;
            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(box.X, box.Y);
            g.ScaleTransform(sx, sy);
            using (Pen pen = new Pen(color, stroke))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                using (SolidBrush brush = new SolidBrush(color))
                {
                    switch (glyph)
                    {
                        case Glyph.Bolt:
                            g.FillPolygon(brush, new PointF[] {
                                new PointF(9.5f,1f), new PointF(3.5f,9f), new PointF(7f,9f),
                                new PointF(6.5f,15f), new PointF(12.5f,7f), new PointF(9f,7f) });
                            break;
                        case Glyph.Search:
                            g.DrawEllipse(pen, 2f, 2f, 8f, 8f);
                            g.DrawLine(pen, 9.4f, 9.4f, 13.5f, 13.5f);
                            break;
                        case Glyph.Doc:
                            g.DrawRectangle(pen, 3.5f, 1.5f, 9f, 13f);
                            g.DrawLine(pen, 5.8f, 5.5f, 10.2f, 5.5f);
                            g.DrawLine(pen, 5.8f, 8.2f, 10.2f, 8.2f);
                            g.DrawLine(pen, 5.8f, 10.9f, 8.6f, 10.9f);
                            break;
                        case Glyph.Share:
                            g.DrawRectangle(pen, 1.8f, 6.5f, 7f, 7f);
                            g.DrawLine(pen, 7.5f, 4.5f, 13.5f, 4.5f);
                            g.DrawLine(pen, 10.6f, 1.6f, 13.5f, 4.5f);
                            g.DrawLine(pen, 10.6f, 7.4f, 13.5f, 4.5f);
                            break;
                        case Glyph.Trash:
                            g.DrawLine(pen, 2f, 4f, 14f, 4f);
                            g.DrawLine(pen, 6f, 4f, 6.5f, 1.8f);
                            g.DrawLine(pen, 10f, 4f, 9.5f, 1.8f);
                            g.DrawLine(pen, 3.5f, 4f, 4.6f, 14.2f);
                            g.DrawLine(pen, 12.5f, 4f, 11.4f, 14.2f);
                            g.DrawLine(pen, 4.6f, 14.2f, 11.4f, 14.2f);
                            break;
                        case Glyph.List:
                            for (int i = 0; i < 3; i++)
                            {
                                float y = 3.5f + i * 4.4f;
                                g.FillEllipse(brush, 2.2f, y - 0.9f, 1.8f, 1.8f);
                                g.DrawLine(pen, 6f, y, 13.6f, y);
                            }
                            break;
                        case Glyph.Power:
                            g.DrawArc(pen, 2.6f, 2.6f, 10.8f, 10.8f, 302f, 296f);
                            g.DrawLine(pen, 8f, 1.4f, 8f, 7.2f);
                            break;
                        case Glyph.User:
                            g.DrawEllipse(pen, 5.1f, 2.6f, 5.8f, 5.8f);
                            g.DrawArc(pen, 2.6f, 9.2f, 10.8f, 9.4f, 195f, 150f);
                            break;
                        case Glyph.Key:
                            g.DrawEllipse(pen, 1.6f, 4.4f, 6.6f, 6.6f);
                            g.DrawLine(pen, 7.8f, 9.2f, 14.2f, 2.8f);
                            g.DrawLine(pen, 11.8f, 5.2f, 13.4f, 6.8f);
                            break;
                        case Glyph.Network:
                            g.DrawRectangle(pen, 1.4f, 2f, 5.4f, 4.4f);
                            g.DrawRectangle(pen, 9.2f, 9.6f, 5.4f, 4.4f);
                            g.DrawLine(pen, 6.8f, 4.2f, 9.2f, 4.2f);
                            g.DrawLine(pen, 9.2f, 4.2f, 9.2f, 11.8f);
                            break;
                        case Glyph.Undo:
                            g.DrawArc(pen, 2.6f, 3.4f, 10.8f, 9.4f, 200f, 250f);
                            g.DrawLine(pen, 2.6f, 4.6f, 2.4f, 8.4f);
                            g.DrawLine(pen, 2.4f, 8.4f, 6.2f, 8.2f);
                            break;
                        case Glyph.Folder:
                            g.DrawLine(pen, 1.6f, 4.2f, 6.6f, 4.2f);
                            g.DrawLine(pen, 6.6f, 4.2f, 7.8f, 6f);
                            g.DrawLine(pen, 7.8f, 6f, 14.4f, 6f);
                            g.DrawLine(pen, 14.4f, 6f, 14.4f, 13f);
                            g.DrawLine(pen, 14.4f, 13f, 1.6f, 13f);
                            g.DrawLine(pen, 1.6f, 13f, 1.6f, 4.2f);
                            break;
                        case Glyph.Info:
                            g.DrawEllipse(pen, 1.6f, 1.6f, 12.8f, 12.8f);
                            g.DrawLine(pen, 8f, 7f, 8f, 11.4f);
                            g.FillEllipse(brush, 7.2f, 4.4f, 1.7f, 1.7f);
                            break;
                        case Glyph.ChevronDown:
                            g.DrawLine(pen, 4f, 6f, 8f, 10f);
                            g.DrawLine(pen, 8f, 10f, 12f, 6f);
                            break;
                        case Glyph.ChevronRight:
                            g.DrawLine(pen, 6f, 4f, 10f, 8f);
                            g.DrawLine(pen, 10f, 8f, 6f, 12f);
                            break;
                        case Glyph.Check:
                            g.DrawLine(pen, 3f, 8.6f, 6.4f, 12f);
                            g.DrawLine(pen, 6.4f, 12f, 13f, 4.4f);
                            break;
                        case Glyph.Sun:
                            g.DrawEllipse(pen, 5f, 5f, 6f, 6f);
                            for (int i = 0; i < 8; i++)
                            {
                                double a = Math.PI * i / 4.0;
                                float x1 = 8f + (float)Math.Cos(a) * 5.6f;
                                float y1 = 8f + (float)Math.Sin(a) * 5.6f;
                                float x2 = 8f + (float)Math.Cos(a) * 7.4f;
                                float y2 = 8f + (float)Math.Sin(a) * 7.4f;
                                g.DrawLine(pen, x1, y1, x2, y2);
                            }
                            break;
                        case Glyph.Moon:
                            g.DrawArc(pen, 3.6f, 1.8f, 10.4f, 12.4f, 60f, 240f);
                            g.DrawArc(pen, 6.4f, 3.6f, 7.8f, 9.2f, 120f, 150f);
                            break;
                    }
                }
            }
            g.Restore(st);
        }
    }

    public enum Glyph
    {
        None, Bolt, Search, Doc, Share, Trash, List, Key, Network, Undo, Folder, Info,
        ChevronDown, ChevronRight, Check, Sun, Moon, User, Power
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  按钮
    // ═══════════════════════════════════════════════════════════════════════

    public class FlatButton : Control, IButtonControl, IThemed
    {
        bool _hover, _down, _primary;
        Glyph _glyph = Glyph.None;
        DialogResult _result = DialogResult.None;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.Base;
            Height = 36;
            Cursor = Cursors.Hand;
            ApplyTheme();
        }

        public bool Primary { get { return _primary; } set { _primary = value; Invalidate(); } }
        public Glyph Icon { get { return _glyph; } set { _glyph = value; Invalidate(); } }
        public DialogResult DialogResult { get { return _result; } set { _result = value; } }
        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        public void ApplyTheme()
        {
            BackColor = Ui.BtnBg;
            ForeColor = Ui.Text;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_down && e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
            {
                _down = false;
                Invalidate();
                OnClick(EventArgs.Empty);
            }
            else { _down = false; Invalidate(); }
            base.OnMouseUp(e);
        }
        protected override void OnClick(EventArgs e)
        {
            // 原生 Button 的隐式行为：点击时把自身 DialogResult 交给 Form，模态窗口才关闭。
            // 自绘按钮必须自己补；这里再显式 Close 一次，不依赖框架内部实现。
            Form host = FindForm();
            bool modal = host != null && host.Modal && _result != DialogResult.None;
            if (modal) host.DialogResult = _result;
            base.OnClick(e);          // 事件处理里可把 Form.DialogResult 改回 None 来取消关闭
            if (!modal) return;
            try
            {
                if (!host.IsDisposed && host.Visible && host.DialogResult == _result) host.Close();
            }
            catch { }
        }

        protected override void OnEnabledChanged(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Surface);   // 固定用卡片底色，顺带擦掉系统残留

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill, line, ink;
            if (!Enabled)
            {
                fill = Ui.IsDark ? Ui.Bg : Ui.BorderSoft;
                line = Ui.BorderSoft;
                ink = Ui.Text3;
            }
            else if (_primary)
            {
                fill = _down ? Ui.AccentPress : (_hover ? Ui.AccentDark : Ui.Accent);
                line = fill;
                ink = Color.White;
            }
            else
            {
                fill = (_down || _hover) ? Ui.BtnHover : Ui.BtnBg;
                line = _hover ? Ui.Text3 : Ui.BtnBorder;
                ink = Ui.Text;
            }

            using (GraphicsPath p = Ui.Round(r, 8))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                using (Pen pen = new Pen(line)) g.DrawPath(pen, p);
            }

            int tx = 12;
            if (_glyph != Glyph.None)
            {
                Ui.Icon(g, _glyph, new Rectangle(12, (Height - 16) / 2, 16, 16), ink, 1.6f);
                tx = 36;
            }
            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(tx, 0, Math.Max(0, Width - tx - 10), Height), ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  主题切换：自动 / 浅色 / 深色
    // ═══════════════════════════════════════════════════════════════════════

    public class Segmented : Control, IThemed
    {
        public string[] Items = new string[] { "自动", "浅色", "深色" };
        public int Selected;
        public event EventHandler Changed;
        int _hot = -1;

        public Segmented()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.Small;
            Height = 26;
            Width = 144;
            Cursor = Cursors.Hand;
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; ForeColor = Ui.Text; Invalidate(); }

        int SegW { get { return Math.Max(1, (Width - 4) / Math.Max(1, Items.Length)); } }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = (e.X - 2) / SegW;
            int h = (i >= 0 && i < Items.Length) ? i : -1;
            if (h != _hot) { _hot = h; Invalidate(); }
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = (e.X - 2) / SegW;
            if (i >= 0 && i < Items.Length && i != Selected)
            {
                Selected = i;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Surface);   // 固定用卡片底色，顺带擦掉系统残留

            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath p = Ui.Round(r, 13))
            {
                using (SolidBrush b = new SolidBrush(Ui.IsDark ? Ui.Bg : Ui.Hover)) g.FillPath(b, p);
                using (Pen pen = new Pen(Ui.Border)) g.DrawPath(pen, p);
            }

            int sw = SegW;
            Rectangle thumb = new Rectangle(2 + Selected * sw, 2, sw, Height - 4);
            using (GraphicsPath p = Ui.Round(thumb, 11))
            {
                using (SolidBrush b = new SolidBrush(Ui.IsDark ? Ui.BtnBg : Ui.Surface)) g.FillPath(b, p);
                using (Pen pen = new Pen(Ui.BorderSoft)) g.DrawPath(pen, p);
            }

            for (int i = 0; i < Items.Length; i++)
            {
                Rectangle cell = new Rectangle(2 + i * sw, 0, sw, Height);
                Color ink = (i == Selected) ? Ui.Text : (i == _hot ? Ui.Text2 : Ui.Text3);
                TextRenderer.DrawText(g, Items[i], Font, cell, ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  分组标题（可折叠）
    // ═══════════════════════════════════════════════════════════════════════

    public class SectionHeader : Control, IThemed
    {
        bool _expanded = true;
        bool _hover;
        public readonly List<Control> Items = new List<Control>();

        public SectionHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.SmallBold;
            Height = 28;
            Cursor = Cursors.Hand;
            ApplyTheme();
        }

        public bool Expanded
        {
            get { return _expanded; }
            set
            {
                _expanded = value;
                foreach (Control c in Items) c.Visible = value;
                Invalidate();
            }
        }

        public void ApplyTheme() { BackColor = Ui.SideBg; Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Expanded = !Expanded; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color ink = _hover ? Ui.Text2 : Ui.Text3;
            Ui.Icon(g, _expanded ? Glyph.ChevronDown : Glyph.ChevronRight,
                    new Rectangle(0, (Height - 12) / 2, 12, 12), ink, 1.5f);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(18, 0, Width - 18, Height), ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using (Pen pen = new Pen(Ui.BorderSoft))
                g.DrawLine(pen, 18, Height - 1, Width - 4, Height - 1);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  体征胶囊条
    // ═══════════════════════════════════════════════════════════════════════

    public class ChipBar : Control, IThemed
    {
        public int Pass, Warn, Fail;
        public string Trailing = "";

        public ChipBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 46;
            Font = Ui.Base;
            ApplyTheme();
        }

        public void Set(int pass, int warn, int fail, string trailing)
        {
            Pass = pass; Warn = warn; Fail = fail; Trailing = trailing ?? "";
            Invalidate();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int x = 16;
            x = Pill(g, x, "通过 " + Pass, Ui.Ok, Ui.OkBg);
            x = Pill(g, x, "注意 " + Warn, Ui.Warn, Ui.WarnBg);
            x = Pill(g, x, "异常 " + Fail, Ui.Danger, Ui.DangerBg);
            if (Trailing.Length > 0)
                TextRenderer.DrawText(g, Trailing, Ui.Small,
                    new Rectangle(x + 6, 0, Math.Max(0, Width - x - 22), Height), Ui.Text3,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(Ui.BorderSoft))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }

        int Pill(Graphics g, int x, string text, Color ink, Color bg)
        {
            Size sz = TextRenderer.MeasureText(text, Ui.SmallBold);
            int w = sz.Width + 20, h = 24, y = (Height - 24) / 2;
            using (GraphicsPath p = Ui.Round(new Rectangle(x, y, w, h), 12))
            using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, p);
            TextRenderer.DrawText(g, text, Ui.SmallBold, new Rectangle(x, y, w, h), ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return x + w + 8;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  卡片
    // ═══════════════════════════════════════════════════════════════════════

    public class Card : Panel, IThemed
    {
        public int Radius = 10;

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(12, 10, 12, 12);
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        int _rw = -1, _rh = -1, _busy;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundRegion();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundRegion();
        }

        /// <summary>
        /// 在 OnResize 里给控件设 Region 会再次触发尺寸/布局消息，
        /// 一旦没做幂等保护就会无限递归 → StackOverflow，托管 catch 抓不住，进程无声退出。
        /// 这里用"尺寸没变就返回 + 重入闸门"彻底掐断。
        /// </summary>
        void ApplyRoundRegion()
        {
            if (_busy > 0) return;
            if (Width == _rw && Height == _rh) return;
            _rw = Width; _rh = Height;
            if (Width <= 2 || Height <= 2) return;
            _busy++;
            try
            {
                using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, Width, Height), Radius))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
            catch { }
            finally { _busy--; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Surface);
            using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), Radius))
            using (Pen pen = new Pen(Ui.Border)) g.DrawPath(pen, p);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  输入框
    // ═══════════════════════════════════════════════════════════════════════

    public class FlatInput : Panel, IThemed
    {
        public readonly TextBox Inner;
        bool _focus;

        public FlatInput()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 34;
            Padding = new Padding(10, 6, 8, 6);
            Inner = new TextBox();
            Inner.BorderStyle = BorderStyle.None;
            Inner.Font = Ui.Base;
            Inner.Dock = DockStyle.Fill;
            Inner.Enter += delegate { _focus = true; Invalidate(); };
            Inner.Leave += delegate { _focus = false; Invalidate(); };
            Inner.TextChanged += delegate { Invalidate(); };
            Controls.Add(Inner);
            ApplyTheme();
        }

        public override string Text
        {
            get { return Inner.Text; }
            set { Inner.Text = value; }
        }

        public bool ReadOnlyField { get { return Inner.ReadOnly; } set { Inner.ReadOnly = value; } }
        public char PasswordChar { get { return Inner.PasswordChar; } set { Inner.PasswordChar = value; } }

        public void ApplyTheme()
        {
            BackColor = Ui.InputBg;
            Inner.BackColor = Ui.InputBg;
            Inner.ForeColor = Ui.Text;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Surface);   // 固定用卡片底色，顺带擦掉系统残留
            using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            {
                using (SolidBrush b = new SolidBrush(Ui.InputBg)) g.FillPath(b, p);
                using (Pen pen = new Pen(_focus ? Ui.Accent : Ui.Border, _focus ? 1.6f : 1f)) g.DrawPath(pen, p);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  文字链
    // ═══════════════════════════════════════════════════════════════════════

    public class LinkText : Control, IThemed
    {
        bool _hover;

        public LinkText()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Ui.Small;
            Height = 20;
            Cursor = Cursors.Hand;
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Color ink = _hover ? Ui.AccentDark : Ui.Accent;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (_hover)
            {
                Size sz = TextRenderer.MeasureText(Text, Font);
                using (Pen pen = new Pen(ink))
                    g.DrawLine(pen, Width - sz.Width, Height - 4, Width - 2, Height - 4);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  深色日志容器
    // ═══════════════════════════════════════════════════════════════════════

    public class DarkBox : Panel, IThemed
    {
        public readonly TextBox Inner;

        public DarkBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Padding = new Padding(12, 10, 6, 8);
            Inner = new TextBox();
            Inner.Multiline = true;
            Inner.ReadOnly = true;
            Inner.BorderStyle = BorderStyle.None;
            Inner.ScrollBars = ScrollBars.Vertical;
            Inner.Font = Ui.Mono;
            Inner.WordWrap = false;
            Inner.Dock = DockStyle.Fill;
            Controls.Add(Inner);
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.LogBg;
            Inner.BackColor = Ui.LogBg;
            Inner.ForeColor = Ui.LogFg;
            Invalidate();
        }

        int _rw = -1, _rh = -1, _busy;

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundRegion();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundRegion();
        }

        void ApplyRoundRegion()
        {
            if (_busy > 0) return;
            if (Width == _rw && Height == _rh) return;
            _rw = Width; _rh = Height;
            if (Width <= 2 || Height <= 2) return;
            _busy++;
            try
            {
                using (GraphicsPath p = Ui.Round(new Rectangle(0, 0, Width, Height), 8))
                {
                    Region old = Region;
                    Region = new Region(p);
                    if (old != null) old.Dispose();
                }
            }
            catch { }
            finally { _busy--; }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  自绘列表（深色下系统表头是白的，所以连表头一起画）
    // ═══════════════════════════════════════════════════════════════════════

    public class ThemedListView : ListView, IThemed
    {
        public ThemedListView()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            OwnerDraw = true;
            BorderStyle = BorderStyle.None;
            FullRowSelect = true;
            View = View.Details;
            HeaderStyle = ColumnHeaderStyle.Nonclickable;
            HideSelection = false;
            MultiSelect = false;
            GridLines = false;
            Font = Ui.Base;
            ApplyTheme();
        }

        public void ApplyTheme()
        {
            BackColor = Ui.Surface;
            ForeColor = Ui.Text;
            Invalidate();
        }

        /// <summary>滚动位置变了（给自绘滚动条用）。</summary>
        public event EventHandler ScrollChanged;


        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // 藏掉系统那条灰底方角、还带箭头的滚动条，换成自绘的细条
            try { ShowScrollBar(Handle, 1, false); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            const int WM_VSCROLL = 0x0115;
            const int WM_MOUSEWHEEL = 0x020A;
            if (m.Msg == WM_VSCROLL || m.Msg == WM_MOUSEWHEEL)
            {
                try { ShowScrollBar(Handle, 1, false); } catch { }
                Invalidate();
                if (ScrollChanged != null) ScrollChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Ui.Surface)) e.Graphics.FillRectangle(b, e.Bounds);
            using (SolidBrush b = new SolidBrush(Ui.Text2))
            using (StringFormat sf = new StringFormat())
            {
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                e.Graphics.DrawString(e.Header.Text, Ui.SmallBold, b,
                    new RectangleF(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height), sf);
            }
            using (Pen pen = new Pen(Ui.BorderSoft))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        protected override void OnDrawItem(DrawListViewItemEventArgs e)
        {
            // 整行一次画完：不再依赖 OnDrawSubItem（滚动时 WinForms 只给部分列回调，
            // 没回调到的列就留白，之前几版滚动后出现的"空白行"就是这么来的）。
            Color bg = e.Item.Selected ? Ui.SelBg : Ui.Surface;
            using (SolidBrush b = new SolidBrush(bg)) e.Graphics.FillRectangle(b, e.Bounds);

            int level = -1;
            if (e.Item.Tag is int) level = (int)e.Item.Tag;

            int x = e.Bounds.X;
            for (int c = 0; c < Columns.Count && c < e.Item.SubItems.Count; c++)
            {
                int w = Columns[c].Width;
                Color ink;
                if (c == 0) ink = level == 0 ? Ui.Ok : (level == 1 ? Ui.Warn : (level == 2 ? Ui.Danger : Ui.Text2));
                else if (c == 1) ink = Ui.Text;
                else if (c == 2) ink = Ui.Text2;
                else ink = Ui.Text3;

                using (SolidBrush b = new SolidBrush(ink))
                using (StringFormat sf = new StringFormat())
                {
                    sf.LineAlignment = StringAlignment.Center;
                    sf.Trimming = StringTrimming.EllipsisCharacter;
                    sf.FormatFlags = StringFormatFlags.NoWrap;
                    e.Graphics.DrawString(e.Item.SubItems[c].Text, Font, b,
                        new RectangleF(x + 8, e.Bounds.Y, w - 12, e.Bounds.Height), sf);
                }
                x += w;
            }

            using (Pen pen = new Pen(Ui.IsDark ? Ui.BorderSoft : Color.FromArgb(0xF6, 0xF7, 0xF9)))
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        /// <summary>滚动后整块重画，根治滚动残留（ListView 没有可重写的 OnScroll，走 WndProc）。</summary>
    }

    /// <summary>
    /// 盖住 ListView 表头右端那块系统灰色占位（系统给滚动条预留的位置）。
    /// 表头是系统画的，只有把它盖成卡片底色才干净。
    /// </summary>
    public class CornerMask : Control, IThemed
    {
        readonly ListView _list;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref RECT lParam);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        const int LVM_GETHEADER = 0x101F;
        const int HDM_GETITEMRECT = 0x1207;

        public CornerMask(ListView list)
        {
            _list = list;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Width = 18;
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        /// <summary>表头实际高度（取不到就给 25）。</summary>
        public int HeaderHeight
        {
            get
            {
                try
                {
                    if (!_list.IsHandleCreated) return 25;
                    IntPtr h = SendMessage(_list.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                    if (h == IntPtr.Zero) return 25;
                    RECT rc = new RECT();
                    SendMessage(h, HDM_GETITEMRECT, IntPtr.Zero, ref rc);
                    int hh = rc.Bottom - rc.Top;
                    return hh > 8 && hh < 80 ? hh : 25;
                }
                catch { return 25; }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Ui.Surface);
            using (Pen pen = new Pen(Ui.BorderSoft))
                e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    /// <summary>
    /// 细滚动条：没有箭头按钮、没有灰色轨道，只有一条圆角滑块，
    /// 平时浅、悬停和拖动时加深，和卡片风格一致。
    /// </summary>
    public class MiniScrollBar : Control
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        const int LVM_GETTOPINDEX = 0x1027;
        const int LVM_SCROLL = 0x1014;

        readonly ListView _target;
        bool _drag;
        bool _hot;
        int _grab;

        public MiniScrollBar(ListView target)
        {
            _target = target;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Width = 12;
            Cursor = Cursors.Hand;
        }

        int RowHeight
        {
            get
            {
                try
                {
                    if (_target.Items.Count > 0) return Math.Max(16, _target.GetItemRect(0).Height);
                }
                catch { }
                return 26;
            }
        }

        int VisibleRows { get { return Math.Max(1, _target.ClientSize.Height / RowHeight); } }
        int TotalRows { get { return _target.Items.Count; } }
        bool Needed { get { return TotalRows > VisibleRows; } }

        void Thumb(out int top, out int height)
        {
            int h = Height;
            int vis = VisibleRows, tot = TotalRows;
            height = Math.Max(28, (int)((long)h * vis / Math.Max(1, tot)));
            if (height > h) height = h;
            int maxTop = h - height;
            int maxIdx = Math.Max(1, tot - vis);
            int idx = Math.Min(GetTop(), maxIdx);
            top = maxIdx == 0 ? 0 : (int)((long)maxTop * idx / maxIdx);
            if (top < 0) top = 0;
            if (top > maxTop) top = maxTop;
        }

        public void Sync() { Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Ui.Surface);   // 固定用卡片底色，顺带擦掉系统残留
            if (!Needed) return;

            int top, h;
            Thumb(out top, out h);
            int alpha = _drag ? 120 : (_hot ? 90 : 55);
            Color c = Ui.IsDark ? Color.FromArgb(alpha, 255, 255, 255) : Color.FromArgb(alpha, 0, 0, 0);
            int r = Math.Min(Width, h) / 2;
            using (SolidBrush b = new SolidBrush(c))
            using (GraphicsPath p = Ui.Round(new Rectangle(0, top, Width, h), r))
                g.FillPath(b, p);
        }

        protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int top, h;
            Thumb(out top, out h);
            if (e.Y >= top && e.Y <= top + h)
            {
                _drag = true;
                _grab = e.Y - top;
                Capture = true;
            }
            else
            {
                // 点空白：往上/下翻一页
                int dir = e.Y < top ? -1 : 1;
                SetTop(GetTop() + dir * Math.Max(1, VisibleRows - 1));
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag) return;
            int maxTop = Height - Math.Max(28, (int)((long)Height * VisibleRows / Math.Max(1, TotalRows)));
            if (maxTop <= 0) return;
            int y = e.Y - _grab;
            if (y < 0) y = 0;
            if (y > maxTop) y = maxTop;
            int maxIdx = Math.Max(1, TotalRows - VisibleRows);
            SetTop((int)Math.Round((double)y * maxIdx / maxTop));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _drag = false;
            Capture = false;
            Invalidate();
        }

        int GetTop()
        {
            try
            {
                if (!_target.IsHandleCreated) return 0;
                return (int)SendMessage(_target.Handle, LVM_GETTOPINDEX, IntPtr.Zero, IntPtr.Zero);
            }
            catch { return 0; }
        }

        void SetTop(int idx)
        {
            int max = Math.Max(0, TotalRows - VisibleRows);
            if (idx < 0) idx = 0;
            if (idx > max) idx = max;
            try
            {
                int dy = (idx - GetTop()) * RowHeight;
                if (dy != 0) SendMessage(_target.Handle, LVM_SCROLL, IntPtr.Zero, (IntPtr)dy);
            }
            catch { }
            Invalidate();
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  顶部标题栏（右侧插槽留给主题切换器）
    // ═══════════════════════════════════════════════════════════════════════

    public class HeaderBar : Control, IThemed
    {
        public string Title = "";
        public string Subtitle = "";
        public string BadgeLine = "";
        public Control RightSlot;

        public HeaderBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 66;
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        int BadgeW
        {
            get { return BadgeLine.Length == 0 ? 0 : TextRenderer.MeasureText(BadgeLine, Ui.SmallBold).Width + 18; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutSlot();
        }

        public void LayoutSlot()
        {
            if (RightSlot == null) return;
            int badge = BadgeW;
            int x = Width - 24 - badge - (badge > 0 ? 10 : 0) - RightSlot.Width;
            RightSlot.SetBounds(x, (Height - RightSlot.Height) / 2, RightSlot.Width, RightSlot.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int right = Width - 220;
            TextRenderer.DrawText(g, Title, Ui.H1, new Rectangle(24, 12, right, 26), Ui.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Subtitle.Length > 0)
                TextRenderer.DrawText(g, Subtitle, Ui.Small, new Rectangle(25, 38, right, 18), Ui.Text2,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (BadgeLine.Length > 0)
            {
                int w = BadgeW, h = 22;
                Rectangle r = new Rectangle(Width - w - 24, (Height - h) / 2, w, h);
                using (GraphicsPath p = Ui.Round(r, 11))
                using (SolidBrush b = new SolidBrush(Ui.IsDark ? Ui.Bg : Ui.Hover)) g.FillPath(b, p);
                TextRenderer.DrawText(g, BadgeLine, Ui.SmallBold, r, Ui.Text2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            using (Pen pen = new Pen(Ui.Border))
                g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  状态条
    // ═══════════════════════════════════════════════════════════════════════

    public class StatusBar : Control, IThemed
    {
        public string LeftText = "就绪";
        public string RightText = "";

        public StatusBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = 28;
            ApplyTheme();
        }

        public void ApplyTheme() { BackColor = Ui.Surface; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            using (Pen pen = new Pen(Ui.BorderSoft))
                g.DrawLine(pen, 0, 0, Width, 0);
            TextRenderer.DrawText(g, LeftText, Ui.Small, new Rectangle(20, 0, Width - 260, Height), Ui.Text2,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (RightText.Length > 0)
                TextRenderer.DrawText(g, RightText, Ui.Small, new Rectangle(Width - 236, 0, 216, Height), Ui.Text3,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }
}