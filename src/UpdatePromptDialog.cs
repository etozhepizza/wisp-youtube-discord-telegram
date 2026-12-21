using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace ZapretGUI
{
    public class UpdatePromptDialog : Form
    {
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly MultiUpdateReport _report;
        private readonly ZapretEngine _engine;
        private readonly TgWsProxyServer _tgProxy;
        private readonly Action _onZapretUpdated;
        private readonly Action _onRequestAppRestart;

        private readonly ComponentUpdateInfo[] _rows;
        private int _hoverRow = -1;
        private bool _isUpdating;
        private int _progressPct;
        private string _progressText = string.Empty;

        private Label _titleLabel;
        private Panel _rowsPanel;
        private Label _statusLabel;
        private Panel _progressTrack;
        private Panel _progressFill;
        private DarkButton _primaryBtn;
        private DarkButton _secondaryBtn;

        private Font _rowNameFont;
        private Font _rowSubFont;
        private Font _badgeFont;

        public UpdatePromptDialog(
            MultiUpdateReport report,
            ZapretEngine engine,
            TgWsProxyServer tgProxy,
            Action onZapretUpdated,
            Action onRequestAppRestart)
        {
            _report = report ?? new MultiUpdateReport();
            _engine = engine;
            _tgProxy = tgProxy;
            _onZapretUpdated = onZapretUpdated;
            _onRequestAppRestart = onRequestAppRestart;

            _rows = new ComponentUpdateInfo[]
            {
                _report.Wisp,
                _report.Zapret,
                _report.TgWs
            };

            _rowNameFont = UiFonts.CreateText(8.8f, true);
            _rowSubFont = UiFonts.CreateSmall(7.4f, false);
            _badgeFont = UiFonts.CreateSmall(7.4f, true);

            Text = WispStrings.UpdateDialogCaption;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = UiTheme.IsLight ? UiTheme.Surface : Color.FromArgb(15, 15, 20);
            ForeColor = UiTheme.TextPrimary;
            ClientSize = UiScale.Sz(348, 304);
            DoubleBuffered = true;
            KeyPreview = true;

            bool hasAny = _report.HasAnyUpdate;

            _titleLabel = new Label();
            _titleLabel.Text = hasAny ? WispStrings.UpdateDialogTitleAvailable : WispStrings.UpdateDialogTitleUpToDate;
            _titleLabel.Font = UiFonts.CreateDisplay(11.4f, true);
            _titleLabel.ForeColor = UiTheme.TextPrimary;
            _titleLabel.BackColor = Color.Transparent;
            _titleLabel.AutoSize = false;
            _titleLabel.SetBounds(UiScale.Px(52), UiScale.Px(18), UiScale.Px(276), UiScale.Px(24));
            _titleLabel.MouseDown += OnDragMouseDown;

            _rowsPanel = new Panel();
            _rowsPanel.SetBounds(UiScale.Px(18), UiScale.Px(56), UiScale.Px(312), UiScale.Px(156));
            _rowsPanel.BackColor = Color.Transparent;
            _rowsPanel.Cursor = Cursors.Hand;
            _rowsPanel.Paint += OnRowsPanelPaint;
            _rowsPanel.MouseMove += OnRowsPanelMouseMove;
            _rowsPanel.MouseLeave += delegate(object s, EventArgs e) { _hoverRow = -1; _rowsPanel.Invalidate(); };
            _rowsPanel.MouseDown += OnRowsPanelMouseDown;

            _statusLabel = new Label();
            _statusLabel.Font = UiFonts.CreateSmall(7.6f, false);
            _statusLabel.ForeColor = UiTheme.TextMuted;
            _statusLabel.BackColor = Color.Transparent;
            _statusLabel.AutoEllipsis = true;
            _statusLabel.AutoSize = false;
            _statusLabel.SetBounds(UiScale.Px(20), UiScale.Px(218), UiScale.Px(308), UiScale.Px(16));
            _statusLabel.Visible = false;

            _progressTrack = new Panel();
            _progressTrack.SetBounds(UiScale.Px(20), UiScale.Px(236), UiScale.Px(308), Math.Max(3, UiScale.Px(5)));
            _progressTrack.BackColor = UiTheme.TrackBg;
            _progressTrack.Visible = false;

            _progressFill = new Panel();
            _progressFill.SetBounds(0, 0, 0, Math.Max(3, UiScale.Px(5)));
            _progressFill.BackColor = UiTheme.OnlineMint;
            _progressTrack.Controls.Add(_progressFill);

            bool hasWisp = _report.Wisp != null && _report.Wisp.HasUpdate;
            bool hasZapret = _report.Zapret != null && _report.Zapret.HasUpdate;
            bool hasTg = _report.TgWs != null && _report.TgWs.HasUpdate;

            _primaryBtn = new DarkButton();
            _primaryBtn.ButtonStyle = DarkButtonStyle.Primary;

            _secondaryBtn = new DarkButton();
            _secondaryBtn.ButtonStyle = DarkButtonStyle.Secondary;

            if (hasWisp || hasZapret)
            {
                _primaryBtn.Text = WispStrings.UpdateActionAuto;
                _primaryBtn.SetBounds(UiScale.Px(20), UiScale.Px(250), UiScale.Px(150), UiScale.Px(36));
                _primaryBtn.Click += OnPrimaryUpdateClick;

                _secondaryBtn.Text = WispStrings.UpdateDialogNoBtn;
                _secondaryBtn.SetBounds(UiScale.Px(178), UiScale.Px(250), UiScale.Px(150), UiScale.Px(36));
                _secondaryBtn.Click += delegate(object s, EventArgs e)
                {
                    DialogResult = DialogResult.No;
                    Close();
                };
            }
            else if (hasTg)
            {
                _primaryBtn.Text = WispStrings.UpdateActionOpenGitHub;
                _primaryBtn.SetBounds(UiScale.Px(20), UiScale.Px(250), UiScale.Px(174), UiScale.Px(36));
                _primaryBtn.Click += OnTelegramUpdateClick;

                _secondaryBtn.Text = WispStrings.UpdateDialogCloseBtn;
                _secondaryBtn.SetBounds(UiScale.Px(202), UiScale.Px(250), UiScale.Px(126), UiScale.Px(36));
                _secondaryBtn.Click += delegate(object s, EventArgs e)
                {
                    DialogResult = DialogResult.No;
                    Close();
                };
            }
            else
            {
                _primaryBtn.Text = WispStrings.UpdateActionClose;
                _primaryBtn.SetBounds(UiScale.Px(74), UiScale.Px(250), UiScale.Px(200), UiScale.Px(36));
                _primaryBtn.Click += delegate(object s, EventArgs e)
                {
                    DialogResult = DialogResult.OK;
                    Close();
                };
                _secondaryBtn.Visible = false;
            }

            Controls.Add(_titleLabel);
            Controls.Add(_rowsPanel);
            Controls.Add(_statusLabel);
            Controls.Add(_progressTrack);
            Controls.Add(_primaryBtn);
            Controls.Add(_secondaryBtn);
        }

        private string GetRowTitle(ComponentUpdateInfo info, int index)
        {
            if (info == null)
            {
                if (index == 0) return WispStrings.UpdateCompWisp;
                if (index == 1) return WispStrings.UpdateCompZapret;
                return WispStrings.UpdateCompTgWs;
            }
            switch (info.Kind)
            {
                case UpdateComponentKind.WispApp: return WispStrings.UpdateCompWisp;
                case UpdateComponentKind.ZapretCore: return WispStrings.UpdateCompZapret;
                default: return WispStrings.UpdateCompTgWs;
            }
        }

        private void OnRowsPanelPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            using (StringFormat nearSf = new StringFormat())
            using (StringFormat rightSf = new StringFormat())
            {
                nearSf.Alignment = StringAlignment.Near;
                nearSf.LineAlignment = StringAlignment.Center;
                nearSf.Trimming = StringTrimming.EllipsisCharacter;

                rightSf.Alignment = StringAlignment.Center;
                rightSf.LineAlignment = StringAlignment.Center;

                float s = UiScale.Factor;
                for (int i = 0; i < 3; i++)
                {
                    ComponentUpdateInfo info = _rows[i];
                    float y = i * 52f * s;
                    RectangleF card = new RectangleF(0.5f, y + 0.5f, _rowsPanel.Width - 1.5f, 46f * s);
                    bool hov = (_hoverRow == i);
                    bool hasUpd = info != null && info.HasUpdate;

                    Color bg = hov ? UiTheme.SurfaceElevated : UiTheme.Surface;
                    Color br = hasUpd
                        ? Color.FromArgb(hov ? 225 : 155, UiTheme.OnlineMint)
                        : (hov ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder);

                    using (GraphicsPath cp = GraphicsHelper.CreateRoundedRect(card, 11f * s))
                    using (SolidBrush cb = new SolidBrush(bg))
                    using (Pen cpen = new Pen(br, (hasUpd ? 1.2f : 1.0f) * s))
                    {
                        g.FillPath(cb, cp);
                        g.DrawPath(cpen, cp);
                    }

                    // Left status dot
                    Color dotColor = UiTheme.TextMuted;
                    if (info != null)
                    {
                        if (info.Status == UpdateCheckStatus.UpdateAvailable) dotColor = UiTheme.OnlineMint;
                        else if (info.Status == UpdateCheckStatus.UpToDate) dotColor = Color.FromArgb(108, 224, 174);
                        else if (info.Status == UpdateCheckStatus.NotPublished) dotColor = UiTheme.Amber;
                    }
                    using (SolidBrush db = new SolidBrush(dotColor))
                    {
                        g.FillEllipse(db, 14f * s, y + 19.5f * s, 7.5f * s, 7.5f * s);
                    }

                    string title = GetRowTitle(info, i);
                    string localVer = (info != null && !string.IsNullOrEmpty(info.LocalVersion)) ? ("v" + info.LocalVersion) : "—";
                    string repoText = (info != null && !string.IsNullOrEmpty(info.RepoSlug)) ? info.RepoSlug : string.Empty;
                    string subText = localVer + (string.IsNullOrEmpty(repoText) ? string.Empty : ("  \u00B7  " + repoText));

                    using (SolidBrush tb = new SolidBrush(UiTheme.TextPrimary))
                    using (SolidBrush sb = new SolidBrush(UiTheme.TextMuted))
                    {
                        g.DrawString(title, _rowNameFont, tb, new RectangleF(30f * s, y + 5f * s, 166f * s, 19f * s), nearSf);
                        g.DrawString(subText, _rowSubFont, sb, new RectangleF(30f * s, y + 24f * s, 172f * s, 16f * s), nearSf);
                    }

                    // Right status badge
                    string badgeText = WispStrings.UpdateStatusOffline;
                    Color badgeCol = UiTheme.TextMuted;
                    if (info != null)
                    {
                        if (info.Status == UpdateCheckStatus.UpdateAvailable)
                        {
                            badgeText = WispStrings.UpdateStatusAvailable(info.RemoteVersion);
                            badgeCol = UiTheme.OnlineMint;
                        }
                        else if (info.Status == UpdateCheckStatus.UpToDate)
                        {
                            badgeText = WispStrings.UpdateStatusUpToDate;
                            badgeCol = Color.FromArgb(118, 224, 178);
                        }
                        else if (info.Status == UpdateCheckStatus.NotPublished)
                        {
                            badgeText = WispStrings.UpdateStatusUnpublished;
                            badgeCol = UiTheme.Amber;
                        }
                    }

                    RectangleF badgeRect = new RectangleF(_rowsPanel.Width - 104f * s, y + 12f * s, 92f * s, 22f * s);
                    using (GraphicsPath bp = GraphicsHelper.CreateRoundedRect(badgeRect, 7f * s))
                    using (SolidBrush bbg = new SolidBrush(Color.FromArgb(UiTheme.IsLight ? 28 : 34, badgeCol)))
                    using (Pen bpen = new Pen(Color.FromArgb(110, badgeCol), 0.9f * s))
                    using (SolidBrush btxt = new SolidBrush(badgeCol))
                    {
                        g.FillPath(bbg, bp);
                        g.DrawPath(bpen, bp);
                        g.DrawString(badgeText, _badgeFont, btxt, badgeRect, rightSf);
                    }
                }
            }
        }

        private void OnRowsPanelMouseMove(object sender, MouseEventArgs e)
        {
            float stride = 52f * UiScale.Factor;
            float cardH = 46f * UiScale.Factor;
            int idx = (int)(e.Y / stride);
            if (idx < 0 || idx > 2 || (e.Y - idx * stride) > cardH) idx = -1;
            if (idx != _hoverRow)
            {
                _hoverRow = idx;
                _rowsPanel.Invalidate();
            }
        }

        private void OnRowsPanelMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            float stride = 52f * UiScale.Factor;
            float cardH = 46f * UiScale.Factor;
            int idx = (int)(e.Y / stride);
            if (idx < 0 || idx > 2 || (e.Y - idx * stride) > cardH) return;
            ComponentUpdateInfo info = _rows[idx];
            if (info == null) return;
            OpenSafeReleasePage(info.ReleaseUrl, info.RepoSlug);
        }

        private static void OpenSafeReleasePage(string url, string repoSlug)
        {
            string target = WispUpdater.IsAllowedRepoReleaseUrl(url, repoSlug)
                ? url
                : ("https://github.com/" + repoSlug + "/releases/latest");
            if (!WispUpdater.IsAllowedRepoReleaseUrl(target, repoSlug)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(target);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
            }
        }

        private void SetProgressUi(int pct, string text)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                BeginInvoke((MethodInvoker)delegate { SetProgressUi(pct, text); });
                return;
            }
            _progressPct = Math.Max(0, Math.Min(100, pct));
            _progressText = text ?? string.Empty;
            _statusLabel.Text = _progressText;
            _statusLabel.Visible = true;
            _progressTrack.Visible = true;
            _progressFill.Width = (int)Math.Round(_progressTrack.Width * (_progressPct / 100.0));
        }

        private void OnTelegramUpdateClick(object sender, EventArgs e)
        {
            if (_tgProxy != null) _tgProxy.RefreshCloudflareDomainsAsync();
            if (_report.TgWs != null) OpenSafeReleasePage(_report.TgWs.ReleaseUrl, _report.TgWs.RepoSlug);
            _statusLabel.Text = WispStrings.UpdateTgRefreshedNote;
            _statusLabel.Visible = true;
        }

        private void OnPrimaryUpdateClick(object sender, EventArgs e)
        {
            if (_isUpdating) return;

            bool wispUpd = _report.Wisp != null && _report.Wisp.HasUpdate;
            bool zapretUpd = _report.Zapret != null && _report.Zapret.HasUpdate;
            bool canAutoWisp = wispUpd && !string.IsNullOrEmpty(_report.Wisp.AssetDownloadUrl);
            bool canAutoZapret = zapretUpd && !string.IsNullOrEmpty(_report.Zapret.AssetDownloadUrl) && _engine != null;

            if (!canAutoWisp && !canAutoZapret)
            {
                if (wispUpd) OpenSafeReleasePage(_report.Wisp.ReleaseUrl, _report.Wisp.RepoSlug);
                if (zapretUpd) OpenSafeReleasePage(_report.Zapret.ReleaseUrl, _report.Zapret.RepoSlug);
                DialogResult = DialogResult.Yes;
                Close();
                return;
            }

            _isUpdating = true;
            _primaryBtn.Enabled = false;
            _secondaryBtn.Enabled = false;
            SetProgressUi(5, WispStrings.UpdateProgressDownloading);

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    if (canAutoZapret)
                    {
                        WispUpdater.ApplyZapretCoreUpdate(_report.Zapret, _engine, SetProgressUi);
                        if (_onZapretUpdated != null && !IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((MethodInvoker)delegate { _onZapretUpdated(); });
                        }
                    }

                    if (_report.TgWs != null && _report.TgWs.HasUpdate && _tgProxy != null)
                    {
                        _tgProxy.RefreshCloudflareDomainsAsync();
                    }

                    if (canAutoWisp)
                    {
                        bool launched = WispUpdater.StageAndLaunchWispSelfUpdate(_report.Wisp, SetProgressUi);
                        if (launched && _onRequestAppRestart != null && !IsDisposed && IsHandleCreated)
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                DialogResult = DialogResult.Yes;
                                Close();
                                _onRequestAppRestart();
                            });
                            return;
                        }
                    }

                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _isUpdating = false;
                            SetProgressUi(100, WispStrings.UpdateProgressDone);
                            _primaryBtn.Text = WispStrings.UpdateActionClose;
                            _primaryBtn.Enabled = true;
                            _primaryBtn.Click -= OnPrimaryUpdateClick;
                            _primaryBtn.Click += delegate(object s2, EventArgs e2)
                            {
                                DialogResult = DialogResult.OK;
                                Close();
                            };
                            _secondaryBtn.Visible = false;
                            _primaryBtn.SetBounds(74, 250, 200, 36);
                            _rowsPanel.Invalidate();
                        });
                    }
                }
                catch (Exception ex)
                {
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _isUpdating = false;
                            _primaryBtn.Enabled = true;
                            _secondaryBtn.Enabled = true;
                            _statusLabel.ForeColor = UiTheme.DangerHover;
                            _statusLabel.Text = WispStrings.UpdateErrorPrefix + ex.Message;
                            _statusLabel.Visible = true;
                        });
                    }
                }
            });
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
            CloseChoiceDialog.ApplyDarkTitleBar(Handle);
            CloseChoiceDialog.ApplyRoundedCorners(Handle);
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
                19f * s,
                20f * s,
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
            if (e.KeyCode == Keys.Escape && !_isUpdating)
            {
                DialogResult = DialogResult.No;
                Close();
                e.Handled = true;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_rowNameFont != null) { _rowNameFont.Dispose(); _rowNameFont = null; }
                if (_rowSubFont != null) { _rowSubFont.Dispose(); _rowSubFont = null; }
                if (_badgeFont != null) { _badgeFont.Dispose(); _badgeFont = null; }
            }
            base.Dispose(disposing);
        }
    }
}
