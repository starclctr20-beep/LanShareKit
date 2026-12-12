using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace LanShareKit
{
    /// <summary>
    /// 「共享账号」对话框：覆盖已有共享账号的密码（不需要原密码）、可选禁止本地登录、可删除账号。
    /// </summary>
    public sealed class AccountDialog : Form
    {
        readonly ComboBox _who;
        readonly Label _whoHint;
        readonly FlatInput _pwd;
        readonly FlatInput _pwd2;
        readonly CheckBox _deny;
        readonly CheckBox _show;
        readonly Label _err;
        bool _deleteMode;

        public AccountDialog()
        {
            Text = "共享账号";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(600, 418);
            Font = Ui.Base;
            BackColor = Ui.Surface;
            ForeColor = Ui.Text;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Controls.Add(Lead("覆盖密码不需要原密码——这是管理员重置，不是「修改密码」。", 18));
            Controls.Add(Lead("共享授权绑的是账号本身，改密码不会动已经建好的共享。", 38));

            Controls.Add(UiForm.Field("账号", 24, 76, 200));

            _who = new ComboBox();
            _who.DropDownStyle = ComboBoxStyle.DropDown;
            _who.FlatStyle = FlatStyle.Flat;
            _who.Font = Ui.Base;
            _who.BackColor = Ui.InputBg;
            _who.ForeColor = Ui.Text;
            _who.SetBounds(24, 98, 420, 28);
            _who.SelectedIndexChanged += delegate { ShowHint(); };
            _who.TextChanged += delegate { ShowHint(); };
            Controls.Add(_who);

            FlatButton refresh = UiForm.Button("刷新", false, 76, 28);
            refresh.SetBounds(456, 98, 76, 28);
            refresh.Click += delegate { Fill(_who.Text); };
            Controls.Add(refresh);

            _whoHint = Lead("", 132);
            Controls.Add(_whoHint);

            Controls.Add(UiForm.Field("新密码", 24, 164, 200));
            Controls.Add(UiForm.Field("再次输入", 316, 164, 200));

            _pwd = new FlatInput();
            _pwd.SetBounds(24, 186, 264, 34);
            _pwd.PasswordChar = '\u25CF';
            Controls.Add(_pwd);

            _pwd2 = new FlatInput();
            _pwd2.SetBounds(316, 186, 260, 34);
            _pwd2.PasswordChar = '\u25CF';
            Controls.Add(_pwd2);

            Controls.Add(Lead("至少 8 位、不含双引号；别用 12345678 这类。", 228));

            _show = new CheckBox();
            _show.Text = "显示密码";
            _show.Font = Ui.Small;
            _show.ForeColor = Ui.Text2;
            _show.BackColor = Ui.Surface;
            _show.SetBounds(484, 226, 92, 22);
            _show.CheckedChanged += delegate
            {
                char c = _show.Checked ? '\0' : '\u25CF';
                _pwd.PasswordChar = c;
                _pwd2.PasswordChar = c;
            };
            Controls.Add(_show);

            _deny = new CheckBox();
            _deny.Text = "禁止这个账号在登录界面登录（推荐）";
            _deny.Font = Ui.Base;
            _deny.ForeColor = Ui.Text;
            _deny.BackColor = Ui.Surface;
            _deny.Checked = true;
            _deny.SetBounds(24, 252, 420, 22);
            Controls.Add(_deny);

            Controls.Add(Lead("勾选后它只用于共享访问，锁屏和欢迎界面不会出现，也没法用它登录这台电脑。", 276));
            Controls.Add(Lead("改完密码后，别人的电脑要断开重连才会用新密码；本机可用「清理凭据缓存」。", 296));

            _err = new Label();
            _err.AutoSize = false;
            _err.SetBounds(24, 320, 552, 18);
            _err.Font = Ui.Small;
            _err.ForeColor = Ui.Danger;
            _err.BackColor = Ui.Surface;
            Controls.Add(_err);

            Controls.Add(Lead("删除账号会让所有用它的共享立刻失去访问，需要重建账号再改授权。", 344));

            FlatButton ok = UiForm.Button("重置密码", true, 120, 38);
            ok.SetBounds(24, 364, 120, 38);
            ok.DialogResult = DialogResult.OK;
            ok.Click += delegate { if (!Check()) DialogResult = DialogResult.None; };
            Controls.Add(ok);
            AcceptButton = ok;

            FlatButton del = UiForm.Button("删除账号", false, 112, 38);
            del.SetBounds(152, 364, 112, 38);
            del.Click += delegate
            {
                _deleteMode = true;
                if (!Check()) { _deleteMode = false; return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(del);

            FlatButton cancel = UiForm.Button("取消", false, 96, 38);
            cancel.SetBounds(480, 364, 96, 38);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;

            Fill(null);
        }

        Label Lead(string text, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = false;
            l.SetBounds(24, y, 552, 18);
            l.Font = Ui.Small;
            l.ForeColor = Ui.Text2;
            l.BackColor = Ui.Surface;
            return l;
        }

        public string Account
        {
            get
            {
                ShareAccount a = _who.SelectedItem as ShareAccount;
                if (a != null && string.Equals(_who.Text.Trim(), a.ToString(), StringComparison.Ordinal))
                    return a.Name;
                return Convert.ToString(_who.Text).Trim();
            }
        }
        public string Password { get { return _pwd.Text; } }
        public bool DenyLogon { get { return _deny.Checked; } }
        public bool DeleteMode { get { return _deleteMode; } }
        public bool PlainAccount { get; private set; }

        void Fill(string keep)
        {
            _who.BeginUpdate();
            _who.Items.Clear();
            List<ShareAccount> list = AccountOps.List();
            foreach (ShareAccount a in list) _who.Items.Add(a);
            _who.EndUpdate();

            if (!string.IsNullOrEmpty(keep))
            {
                bool hit = false;
                for (int i = 0; i < _who.Items.Count; i++)
                {
                    ShareAccount a = _who.Items[i] as ShareAccount;
                    if (a != null && string.Equals(a.Name, keep.Trim(), StringComparison.OrdinalIgnoreCase))
                    { _who.SelectedIndex = i; hit = true; break; }
                }
                if (!hit) _who.Text = keep;
            }
            else if (_who.Items.Count > 0) _who.SelectedIndex = 0;
            ShowHint();
        }

        void ShowHint()
        {
            ShareAccount a = _who.SelectedItem as ShareAccount;
            string name = Account;
            PlainAccount = a == null || !a.ShareOnly;

            if (name.Length == 0)
            {
                _whoHint.Text = "本机没有可用的账号，先在「新建共享」里建一个。";
                _whoHint.ForeColor = Ui.Warn;
                return;
            }
            if (a == null)
            {
                _whoHint.Text = "手动输入的账号名，请确认拼写；改错了会影响别的账号。";
                _whoHint.ForeColor = Ui.Text3;
                return;
            }
            if (a.ShareOnly)
            {
                _whoHint.Text = "共享账号（本工具创建），改密码不影响开机登录。";
                _whoHint.ForeColor = Ui.Ok;
            }
            else
            {
                _whoHint.Text = "普通本机账号：改密码会同时改变这台电脑的登录密码。";
                _whoHint.ForeColor = Ui.Warn;
            }
        }

        /// <summary>返回 false 表示校验失败，模态窗口这次不关。</summary>
        bool Check()
        {
            _err.Text = "";
            string name = Account;
            string e;
            if (name.Length == 0) { _err.Text = "请选择或输入账号。"; return false; }
            if (_deleteMode) return true;

            if (!AccountOps.Validate(name, out e)) { _err.Text = e; return false; }
            if (!AccountOps.StrongEnough(Password, out e)) { _err.Text = e; return false; }
            if (Password != _pwd2.Text) { _err.Text = "两次输入的密码不一致。"; return false; }
            if (string.Equals(name, Environment.UserName, StringComparison.OrdinalIgnoreCase))
            { _err.Text = "这是当前登录的账号，不能改自己的密码。请用共享专用账号。"; return false; }

            if (_deny.Checked && AccountOps.InAdministrators(name))
            {
                _deny.Checked = false;
                _err.Text = "该账号在管理员组，禁止本地登录可能把自己锁在外面，已自动取消勾选。";
                return false;
            }
            return true;
        }
    }
}