using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZapretGUI
{
    public class TooltipContent
    {
        public string Title { get; set; }
        public string Body { get; set; }
        public Color AccentColor { get; set; }

        public TooltipContent(string title, string body, Color accentColor)
        {
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
            AccentColor = accentColor;
        }
    }

    public delegate TooltipContent TooltipContentProvider();

    public class WispTooltipPopup : Form
    {
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOPMOST = 0x00000008;

        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_HIDE = 0;
        private const uint LWA_ALPHA = 0x00000002;

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        private string _title = string.Empty;
        private string _body = string.Empty;
        private Color _accentColor = UiTheme.OfflineRose;
        private Font _titleFont;
        private Font _bodyFont;
        private bool _isShowing;
        private byte _alphaByte;

        private RectangleF _titleRect;
        private RectangleF _bodyRect;

        public WispTooltipPopup()
        {
            _titleFont = UiFonts.CreateText(8.5f, true);
            _bodyFont = UiFonts.CreateSmall(7.85f, false);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = UiTheme.Surface;
        }

        public bool IsPopupShowing
        {
            get { return _isShowing; }
        }

        public byte AlphaByte
        {
            get { return _alphaByte; }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT | WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CloseChoiceDialog.ApplyRoundedCorners(Handle);
        }

        public void SetContentAndMeasure(TooltipContent content)
        {
            _title = (content != null && content.Title != null) ? content.Title : string.Empty;
            _body = (content != null && content.Body != null) ? content.Body : string.Empty;
            _accentColor = (content != null && !content.AccentColor.IsEmpty) ? content.AccentColor : UiTheme.StateAccent;
            BackColor = UiTheme.IsLight ? Color.FromArgb(255, 255, 255) : Color.FromArgb(24, 24, 31);

            float s = UiScale.Factor;
            float padLeft = 14f * s;
            float padRight = 14f * s;
            float padTop = 10f * s;
            float padBottom = 11f * s;
            float maxTextWidth = 236f * s;
            float dotIndent = 13f * s;

            float textWidth = 84f * s;
            float titleH = 0f;
            float bodyH = 0f;

            using (Graphics g = CreateGraphics())
            {
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                using (StringFormat sf = new StringFormat(StringFormatFlags.LineLimit))
                {
                    sf.Trimming = StringTrimming.Word;
                    if (!string.IsNullOrEmpty(_title))
                    {
                        SizeF ts = g.MeasureString(_title, _titleFont, (int)Math.Ceiling(maxTextWidth - dotIndent), sf);
                        textWidth = Math.Max(textWidth, ts.Width + dotIndent);
                        titleH = (float)Math.Ceiling(ts.Height);
                    }
                    if (!string.IsNullOrEmpty(_body))
                    {
                        SizeF bs = g.MeasureString(_body, _bodyFont, (int)Math.Ceiling(maxTextWidth), sf);
                        textWidth = Math.Max(textWidth, bs.Width);
                        bodyH = (float)Math.Ceiling(bs.Height);
                    }
                }
            }

            float contentW = Math.Min(maxTextWidth, Math.Max(118f * s, (float)Math.Ceiling(textWidth) + 2f * s));
            float gap = (!string.IsNullOrEmpty(_title) && !string.IsNullOrEmpty(_body)) ? (5f * s) : 0f;

            _titleRect = new RectangleF(padLeft + dotIndent, padTop, Math.Max(40f * s, contentW - dotIndent), titleH + 2f * s);
            _bodyRect = new RectangleF(padLeft, padTop + titleH + gap, contentW, bodyH + 2f * s);

            int winW = (int)Math.Ceiling(padLeft + contentW + padRight);
            int winH = (int)Math.Ceiling(padTop + titleH + gap + bodyH + padBottom);
            ClientSize = new Size(winW, winH);
            Invalidate();
        }

        public void ShowNoActivateAt(int x, int y)
        {
            if (!IsHandleCreated)
            {
                CreateHandle();
            }
            _alphaByte = 24;
            SetLayeredWindowAttributes(Handle, 0, _alphaByte, LWA_ALPHA);
            SetWindowPos(Handle, new IntPtr(-1), x, y, Width, Height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
            _isShowing = true;
            Invalidate();
            Update();
        }

        public bool StepFadeIn()
        {
            if (!_isShowing || !IsHandleCreated)
            {
                return false;
            }
            if (_alphaByte >= 248)
            {
                return false;
            }
            int next = _alphaByte + 38;
            if (next >= 248) next = 248;
            _alphaByte = (byte)next;
            SetLayeredWindowAttributes(Handle, 0, _alphaByte, LWA_ALPHA);
            return _alphaByte < 248;
        }

        public void HideImmediate()
        {
            if (_isShowing && IsHandleCreated)
            {
                ShowWindow(Handle, SW_HIDE);
            }
            _isShowing = false;
            _alphaByte = 0;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool light = UiTheme.IsLight;
            Color bgTop = UiTheme.TooltipBgTop;
            Color bgBot = UiTheme.TooltipBgBot;
            Color baseBorder = UiTheme.SurfaceBorderStrong;
            Color border = GraphicsHelper.LerpColor(baseBorder, _accentColor, light ? 0.20f : 0.24f);
            Color titleCol = UiTheme.TextPrimary;
            Color bodyCol = UiTheme.TextSecondary;

            float s = UiScale.Factor;
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(outer, 11f * s))
            {
                using (LinearGradientBrush bgBrush = new LinearGradientBrush(
                    new PointF(0f, 0f),
                    new PointF(0f, Math.Max(1f, Height)),
                    bgTop,
                    bgBot))
                {
                    g.FillPath(bgBrush, path);
                }

                // Delicate top-left ambient accent glow + crisp inner top edge highlight
                GraphicsState st = g.Save();
                g.SetClip(path);
                float dotCx = 18.5f * s;
                float dotCy = 18.5f * s;
                float glowR = 64f * s;
                using (GraphicsPath glowPath = new GraphicsPath())
                {
                    glowPath.AddEllipse(dotCx - glowR, dotCy - glowR, glowR * 2f, glowR * 2f);
                    using (PathGradientBrush gb = new PathGradientBrush(glowPath))
                    {
                        gb.CenterColor = Color.FromArgb(light ? 14 : 26, _accentColor);
                        gb.SurroundColors = new Color[] { Color.FromArgb(0, _accentColor) };
                        g.FillPath(gb, glowPath);
                    }
                }
                if (!light)
                {
                    using (Pen topHi = new Pen(Color.FromArgb(20, 255, 255, 255), Math.Max(1f, 1f * s)))
                    {
                        g.DrawLine(topHi, 10f * s, 1.5f * s, Width - 10f * s, 1.5f * s);
                    }
                }
                g.Restore(st);

                using (Pen bp = new Pen(border, Math.Max(1f, 1f * s)))
                {
                    g.DrawPath(bp, path);
                }
            }

            // Neon mini accent dot beside the title
            if (!string.IsNullOrEmpty(_title))
            {
                float dotCx = 18.5f * s;
                float dotCy = _titleRect.Y + Math.Min(16f * s, _titleRect.Height) * 0.48f;
                float haloR = 6.5f * s;
                using (GraphicsPath hp = new GraphicsPath())
                {
                    hp.AddEllipse(dotCx - haloR, dotCy - haloR, haloR * 2f, haloR * 2f);
                    using (PathGradientBrush hb = new PathGradientBrush(hp))
                    {
                        hb.CenterColor = Color.FromArgb(light ? 95 : 135, _accentColor);
                        hb.SurroundColors = new Color[] { Color.FromArgb(0, _accentColor) };
                        g.FillPath(hb, hp);
                    }
                }
                float dotR = 2.6f * s;
                using (SolidBrush db = new SolidBrush(_accentColor))
                {
                    g.FillEllipse(db, dotCx - dotR, dotCy - dotR, dotR * 2f, dotR * 2f);
                }
            }

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Near;
                sf.Trimming = StringTrimming.Word;

                if (!string.IsNullOrEmpty(_title))
                {
                    using (SolidBrush tb = new SolidBrush(titleCol))
                    {
                        g.DrawString(_title, _titleFont, tb, _titleRect, sf);
                    }
                }
                if (!string.IsNullOrEmpty(_body))
                {
                    using (SolidBrush bb = new SolidBrush(bodyCol))
                    {
                        g.DrawString(_body, _bodyFont, bb, _bodyRect, sf);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null) { _titleFont.Dispose(); _titleFont = null; }
                if (_bodyFont != null) { _bodyFont.Dispose(); _bodyFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class WispTooltipManager : IDisposable
    {
        private const uint GA_ROOT = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        private readonly Form _ownerForm;
        private readonly List<Control> _registeredOrder = new List<Control>();
        private readonly Dictionary<Control, TooltipContentProvider> _providers = new Dictionary<Control, TooltipContentProvider>();
        private readonly Timer _pollTimer;
        private readonly Timer _fadeTimer;

        private WispTooltipPopup _popup;
        private Control _hoverControl;
        private Control _activeControl;
        private Control _timedHintControl;
        private int _hoverElapsedMs;
        private bool _isPinned;
        private bool _isTimedHint;
        private DateTime _timedHintUntilUtc;
        private bool _disposed;

        public WispTooltipManager(Form ownerForm)
        {
            _ownerForm = ownerForm;

            _pollTimer = new Timer();
            _pollTimer.Interval = 60;
            _pollTimer.Tick += OnPollTick;

            _fadeTimer = new Timer();
            _fadeTimer.Interval = 15;
            _fadeTimer.Tick += OnFadeTick;
        }

        public bool IsPinnedOpen
        {
            get { return _isPinned; }
        }

        public bool IsTimedHintOpen
        {
            get { return _isTimedHint; }
        }

        public void ShowTimedHintForControl(Control ctrl, TooltipContent content, int durationMs)
        {
            if (_disposed || ctrl == null || ctrl.IsDisposed || !ctrl.IsHandleCreated ||
                !IsEffectivelyVisible(ctrl) || content == null || _isPinned)
            {
                return;
            }

            HideNow();
            _isTimedHint = true;
            _timedHintControl = ctrl;
            _timedHintUntilUtc = DateTime.UtcNow.AddMilliseconds(Math.Max(600, durationMs));

            if (_popup == null || _popup.IsDisposed)
            {
                _popup = new WispTooltipPopup();
            }

            _popup.SetContentAndMeasure(content);
            ShowPopupAnchoredToRect(ctrl.RectangleToScreen(ctrl.ClientRectangle));
        }

        public void TogglePinnedForRect(Rectangle screenAnchorRect, TooltipContent content)
        {
            if (_disposed || content == null) return;
            if (_isPinned)
            {
                HideNow();
                return;
            }

            HideNow();
            _isPinned = true;
            _hoverControl = null;
            _activeControl = null;

            if (_popup == null || _popup.IsDisposed)
            {
                _popup = new WispTooltipPopup();
            }

            _popup.SetContentAndMeasure(content);
            ShowPopupAnchoredToRect(screenAnchorRect);
        }

        public bool IsRegistered(Control control)
        {
            return control != null && _providers.ContainsKey(control);
        }

        public void Register(Control control, TooltipContentProvider provider)
        {
            if (control == null || provider == null) return;

            if (!_providers.ContainsKey(control))
            {
                _registeredOrder.Add(control);
                control.MouseDown += OnControlMouseDown;
                control.VisibleChanged += OnControlVisibleChanged;
                control.Disposed += OnControlDisposed;
            }
            _providers[control] = provider;
        }

        public void StartTracking()
        {
            if (!_disposed && !_pollTimer.Enabled)
            {
                _pollTimer.Start();
            }
        }

        public void StopTracking()
        {
            _pollTimer.Stop();
            HideNow();
        }

        private void OnControlMouseDown(object sender, MouseEventArgs e)
        {
            HideNow();
            _hoverElapsedMs = -360;
        }

        private void OnControlVisibleChanged(object sender, EventArgs e)
        {
            Control ctrl = sender as Control;
            if (ctrl == _activeControl || ctrl == _hoverControl)
            {
                HideNow();
            }
        }

        private void OnControlDisposed(object sender, EventArgs e)
        {
            Control ctrl = sender as Control;
            if (ctrl != null)
            {
                ctrl.MouseDown -= OnControlMouseDown;
                ctrl.VisibleChanged -= OnControlVisibleChanged;
                ctrl.Disposed -= OnControlDisposed;
                _providers.Remove(ctrl);
                _registeredOrder.Remove(ctrl);
                if (ctrl == _activeControl || ctrl == _hoverControl) HideNow();
            }
        }

        private static bool IsEffectivelyVisible(Control ctrl)
        {
            Control cur = ctrl;
            while (cur != null)
            {
                if (!cur.Visible || cur.IsDisposed) return false;
                cur = cur.Parent;
            }
            return true;
        }

        public static bool IsCursorOverRootWindow(IntPtr rootHandle, Point screenPt)
        {
            if (rootHandle == IntPtr.Zero || !IsWindowVisible(rootHandle)) return false;
            try
            {
                POINT pt;
                pt.X = screenPt.X;
                pt.Y = screenPt.Y;
                IntPtr hitHwnd = WindowFromPoint(pt);
                if (hitHwnd == IntPtr.Zero) return false;
                if (hitHwnd == rootHandle) return true;
                IntPtr topHwnd = GetAncestor(hitHwnd, GA_ROOT);
                return topHwnd == rootHandle;
            }
            catch
            {
                return false;
            }
        }

        private Control HitTestRegistered(Point screenPt)
        {
            for (int i = _registeredOrder.Count - 1; i >= 0; i--)
            {
                Control ctrl = _registeredOrder[i];
                if (!IsEffectivelyVisible(ctrl) || !ctrl.IsHandleCreated) continue;
                try
                {
                    Rectangle r = ctrl.RectangleToScreen(ctrl.ClientRectangle);
                    if (r.Contains(screenPt))
                    {
                        return ctrl;
                    }
                }
                catch
                {
                }
            }
            return null;
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (_disposed || _ownerForm == null || _ownerForm.IsDisposed ||
                !_ownerForm.Visible || _ownerForm.WindowState == FormWindowState.Minimized ||
                !_ownerForm.IsHandleCreated)
            {
                HideNow();
                return;
            }

            if (_isPinned)
            {
                return;
            }

            if (_isTimedHint)
            {
                if (DateTime.UtcNow >= _timedHintUntilUtc || Control.MouseButtons != MouseButtons.None)
                {
                    HideNow();
                    return;
                }
                Point curHint = Cursor.Position;
                if (IsCursorOverRootWindow(_ownerForm.Handle, curHint))
                {
                    Control hitHint = HitTestRegistered(curHint);
                    if (hitHint != null && !object.ReferenceEquals(hitHint, _timedHintControl))
                    {
                        HideNow();
                    }
                    else
                    {
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            if (Control.MouseButtons != MouseButtons.None)
            {
                if (_activeControl != null) HideNow();
                _hoverElapsedMs = 0;
                return;
            }

            Point cur = Cursor.Position;
            if (!IsCursorOverRootWindow(_ownerForm.Handle, cur))
            {
                if (_hoverControl != null || _activeControl != null) HideNow();
                _hoverControl = null;
                _hoverElapsedMs = 0;
                return;
            }

            Control hit = HitTestRegistered(cur);
            if (hit == null)
            {
                if (_hoverControl != null || _activeControl != null)
                {
                    HideNow();
                }
                _hoverControl = null;
                _hoverElapsedMs = 0;
                return;
            }

            if (!object.ReferenceEquals(hit, _hoverControl))
            {
                HideNow();
                _hoverControl = hit;
                _hoverElapsedMs = 0;
                return;
            }

            if (!object.ReferenceEquals(_activeControl, _hoverControl))
            {
                _hoverElapsedMs += _pollTimer.Interval;
                if (_hoverElapsedMs >= 300)
                {
                    TooltipContentProvider provider;
                    if (_providers.TryGetValue(_hoverControl, out provider))
                    {
                        TooltipContent content = provider();
                        if (content != null && (!string.IsNullOrEmpty(content.Title) || !string.IsNullOrEmpty(content.Body)))
                        {
                            ShowForControl(_hoverControl, content);
                        }
                    }
                }
            }
        }

        private void ShowForControl(Control ctrl, TooltipContent content)
        {
            if (_popup == null || _popup.IsDisposed)
            {
                _popup = new WispTooltipPopup();
            }

            _activeControl = ctrl;
            _popup.SetContentAndMeasure(content);

            Rectangle ctrlScreen = ctrl.RectangleToScreen(ctrl.ClientRectangle);
            ShowPopupAnchoredToRect(ctrlScreen);
        }

        private void ShowPopupAnchoredToRect(Rectangle anchorScreen)
        {
            Rectangle work = (_ownerForm != null && !_ownerForm.IsDisposed)
                ? Screen.FromControl(_ownerForm).WorkingArea
                : Screen.FromPoint(anchorScreen.Location).WorkingArea;

            int popW = _popup.Width;
            int popH = _popup.Height;
            int gap = UiScale.Px(8);

            int x = anchorScreen.Left + (anchorScreen.Width - popW) / 2;
            int y = anchorScreen.Top - popH - gap;

            if (y < work.Top + 6)
            {
                y = anchorScreen.Bottom + gap;
                if (y + popH > work.Bottom - 6)
                {
                    int rightX = anchorScreen.Right + gap;
                    int leftX = anchorScreen.Left - popW - gap;
                    x = (rightX + popW <= work.Right - 6) ? rightX : leftX;
                    y = anchorScreen.Top + (anchorScreen.Height - popH) / 2;
                }
            }

            if (x < work.Left + 8) x = work.Left + 8;
            if (x + popW > work.Right - 8) x = work.Right - 8 - popW;
            if (y < work.Top + 8) y = work.Top + 8;
            if (y + popH > work.Bottom - 8) y = work.Bottom - 8 - popH;

            _popup.ShowNoActivateAt(x, y);
            _fadeTimer.Start();
        }

        private void OnFadeTick(object sender, EventArgs e)
        {
            if (_popup == null || _popup.IsDisposed || !_popup.IsPopupShowing)
            {
                _fadeTimer.Stop();
                return;
            }

            if (!_popup.StepFadeIn())
            {
                _fadeTimer.Stop();
            }
        }

        public void HideNow()
        {
            _fadeTimer.Stop();
            _isPinned = false;
            _isTimedHint = false;
            _timedHintControl = null;
            _activeControl = null;
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.HideImmediate();
            }
        }

        public void RefreshHoverNow()
        {
            if (_activeControl == null || _isPinned || _isTimedHint) return;
            TooltipContentProvider provider;
            if (_providers.TryGetValue(_activeControl, out provider))
            {
                TooltipContent content = provider();
                if (content != null && (!string.IsNullOrEmpty(content.Title) || !string.IsNullOrEmpty(content.Body)))
                {
                    ShowForControl(_activeControl, content);
                }
                else
                {
                    HideNow();
                }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _pollTimer.Stop();
            _pollTimer.Dispose();
            _fadeTimer.Stop();
            _fadeTimer.Dispose();

            for (int i = 0; i < _registeredOrder.Count; i++)
            {
                Control ctrl = _registeredOrder[i];
                ctrl.MouseDown -= OnControlMouseDown;
                ctrl.VisibleChanged -= OnControlVisibleChanged;
                ctrl.Disposed -= OnControlDisposed;
            }
            _registeredOrder.Clear();
            _providers.Clear();

            if (_popup != null)
            {
                _popup.Dispose();
                _popup = null;
            }
        }
    }
}
