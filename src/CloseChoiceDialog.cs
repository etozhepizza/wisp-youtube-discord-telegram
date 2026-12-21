using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZapretGUI
{
    public enum CloseAction
    {
        Cancel,
        MinimizeToTray,
        ExitAndKill
    }

    public class CloseChoiceDialog : Form
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                int useDark = UiTheme.IsLight ? 0 : 1;
                if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
                }
            }
            catch
            {
            }
        }

        public static void ApplyRoundedCorners(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                int pref = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(handle, 33, ref pref, sizeof(int));
            }
            catch
            {
            }
        }

        public CloseAction SelectedAction { get; private set; }

        public CloseChoiceDialog(bool isRunning, string profileLabel)
        {
            SelectedAction = CloseAction.Cancel;

            Text = WispStrings.CloseDialogCaption;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = UiTheme.IsLight ? UiTheme.Surface : Color.FromArgb(15, 15, 19);
            ForeColor = UiTheme.TextPrimary;
            ClientSize = UiScale.Sz(332, 240);
            DoubleBuffered = true;
            KeyPreview = true;

            Label titleLabel = new Label();
            titleLabel.Text = WispStrings.CloseDialogTitle;
            titleLabel.Font = UiFonts.CreateDisplay(12.0f, true);
            titleLabel.ForeColor = UiTheme.TextPrimary;
            titleLabel.BackColor = Color.Transparent;
            titleLabel.AutoSize = false;
            titleLabel.SetBounds(UiScale.Px(50), UiScale.Px(21), UiScale.Px(258), UiScale.Px(24));
            titleLabel.MouseDown += OnDragMouseDown;

            Label subLabel = new Label();
            if (isRunning)
            {
                subLabel.Text = WispStrings.CloseDialogSubRunning(profileLabel);
            }
            else
            {
                subLabel.Text = WispStrings.CloseDialogSubIdle;
            }
            subLabel.Font = UiFonts.CreateText(9.0f, false);
            subLabel.ForeColor = UiTheme.TextMuted;
            subLabel.BackColor = Color.Transparent;
            subLabel.AutoSize = false;
            subLabel.SetBounds(UiScale.Px(22), UiScale.Px(54), UiScale.Px(288), UiScale.Px(38));
            subLabel.MouseDown += OnDragMouseDown;

            DarkButton minimizeBtn = new DarkButton();
            minimizeBtn.Text = WispStrings.CloseDialogMinBtn;
            minimizeBtn.ButtonStyle = DarkButtonStyle.Primary;
            minimizeBtn.SetBounds(UiScale.Px(22), UiScale.Px(102), UiScale.Px(288), UiScale.Px(38));
            minimizeBtn.Click += delegate(object sender, EventArgs e)
            {
                SelectedAction = CloseAction.MinimizeToTray;
                DialogResult = DialogResult.OK;
                Close();
            };

            DarkButton exitBtn = new DarkButton();
            exitBtn.Text = WispStrings.CloseDialogExitBtn;
            exitBtn.ButtonStyle = DarkButtonStyle.Danger;
            exitBtn.SetBounds(UiScale.Px(22), UiScale.Px(148), UiScale.Px(288), UiScale.Px(38));
            exitBtn.Click += delegate(object sender, EventArgs e)
            {
                SelectedAction = CloseAction.ExitAndKill;
                DialogResult = DialogResult.OK;
                Close();
            };

            DarkButton cancelBtn = new DarkButton();
            cancelBtn.Text = WispStrings.CloseDialogCancelBtn;
            cancelBtn.ButtonStyle = DarkButtonStyle.Secondary;
            cancelBtn.SetBounds(UiScale.Px(22), UiScale.Px(194), UiScale.Px(288), UiScale.Px(30));
            cancelBtn.Click += delegate(object sender, EventArgs e)
            {
                SelectedAction = CloseAction.Cancel;
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.Add(titleLabel);
            Controls.Add(subLabel);
            Controls.Add(minimizeBtn);
            Controls.Add(exitBtn);
            Controls.Add(cancelBtn);
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            OnDragMouseDown(this, e);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkTitleBar(Handle);
            ApplyRoundedCorners(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float s = UiScale.Factor;
            WispGhostVector.DrawGhost(
                g,
                22f * s,
                21f * s,
                21f * s,
                Color.White,
                Color.FromArgb(18, 18, 22),
                true,
                1.2f * s);

            using (Pen borderPen = new Pen(UiTheme.SurfaceBorder, 1f))
            {
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                SelectedAction = CloseAction.Cancel;
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true;
            }
        }
    }
}
