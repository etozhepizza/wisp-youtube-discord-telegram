using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ZapretGUI
{
    internal class ThemeHostPanel : Panel
    {
        public ThemeHostPanel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
        }
    }

    public class MainForm : Form
    {
        private const int WM_ENTERSIZEMOVE = 0x0231;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_SETREDRAW = 0x000B;
        private const uint RDW_INVALIDATE = 0x0001;
        private const uint RDW_ALLCHILDREN = 0x0080;
        private const uint RDW_UPDATENOW = 0x0100;
        private const uint RDW_FRAME = 0x0400;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const float FlipDurationSec = 0.48f;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmFlush();

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        private readonly ZapretEngine _engine;
        private readonly ZapretSettings _settings;
        private readonly Stopwatch _animWatch = new Stopwatch();
        private readonly Stopwatch _flipWatch = new Stopwatch();
        private readonly Matrix _borderMatrix = new Matrix();
        private readonly MethodInvoker _vsyncTickDelegate;

        private sealed class BorderThemePack : IDisposable
        {
            public int Revision;
            public Bitmap TexOffline;
            public Bitmap TexConnecting;
            public Bitmap TexOnline;
            public TextureBrush BrushOffline;
            public TextureBrush BrushConnecting;
            public TextureBrush BrushOnline;
            public Pen BaseBorderPen;
            public Pen SoftOfflinePen;
            public Pen CrispOfflinePen;
            public Pen SoftOnlinePen;
            public Pen CrispOnlinePen;
            public Pen SoftConnPen;
            public Pen CrispConnPen;
            public SolidBrush FlipBgBrush;

            public void Dispose()
            {
                if (BaseBorderPen != null) { BaseBorderPen.Dispose(); BaseBorderPen = null; }
                if (SoftOfflinePen != null) { SoftOfflinePen.Dispose(); SoftOfflinePen = null; }
                if (CrispOfflinePen != null) { CrispOfflinePen.Dispose(); CrispOfflinePen = null; }
                if (SoftOnlinePen != null) { SoftOnlinePen.Dispose(); SoftOnlinePen = null; }
                if (CrispOnlinePen != null) { CrispOnlinePen.Dispose(); CrispOnlinePen = null; }
                if (SoftConnPen != null) { SoftConnPen.Dispose(); SoftConnPen = null; }
                if (CrispConnPen != null) { CrispConnPen.Dispose(); CrispConnPen = null; }
                if (FlipBgBrush != null) { FlipBgBrush.Dispose(); FlipBgBrush = null; }
                if (BrushOffline != null) { BrushOffline.Dispose(); BrushOffline = null; }
                if (BrushConnecting != null) { BrushConnecting.Dispose(); BrushConnecting = null; }
                if (BrushOnline != null) { BrushOnline.Dispose(); BrushOnline = null; }
                if (TexOffline != null) { TexOffline.Dispose(); TexOffline = null; }
                if (TexConnecting != null) { TexConnecting.Dispose(); TexConnecting = null; }
                if (TexOnline != null) { TexOnline.Dispose(); TexOnline = null; }
            }
        }

        private readonly Dictionary<WispThemeId, BorderThemePack> _borderPacks = new Dictionary<WispThemeId, BorderThemePack>();
        private Bitmap _winTexOffline;
        private Bitmap _winTexConnecting;
        private Bitmap _winTexOnline;
        private TextureBrush _winBrushOffline;
        private TextureBrush _winBrushConnecting;
        private TextureBrush _winBrushOnline;
        private Pen _winBaseBorderPen;
        private Pen _winSoftOfflinePen;
        private Pen _winCrispOfflinePen;
        private Pen _winSoftOnlinePen;
        private Pen _winCrispOnlinePen;
        private Pen _winSoftConnPen;
        private Pen _winCrispConnPen;
        private ImageAttributes _borderIa;
        private ColorMatrix _borderCm;
        private GraphicsPath _windowBorderPath;
        private Region _borderRegion;

        private float _borderAngleDeg;
        private float _borderSpeedDeg;
        private float _borderOnlineBlend;
        private float _borderConnBlend;

        private ThemeHostPanel _frontHost;
        private ThemeHostPanel _settingsHost;
        private WispSplashOverlay _splashOverlay;
        private WispTooltipManager _wispTooltips;

        // Front face controls
        private DarkWindowButton _settingsBtn;
        private DarkWindowButton _minBtn;
        private DarkWindowButton _closeBtn;
        private WispToggleButton _toggleButton;
        private Label _statusCaptionLabel;
        private ServiceLampPill _discordLamp;
        private ServiceLampPill _youtubeLamp;
        private ServiceLampPill _telegramLamp;
        private readonly TgWsProxyServer _tgProxy = new TgWsProxyServer();
        private RoundedPanel _profileCard;
        private WispRadialDial _profileDial;
        private LinkLabel _footerCreditsLabel;

        private enum SettingsSubView
        {
            Main = 0,
            Lists = 1,
            ThemeStudio = 2
        }

        // Settings back face controls
        private DarkWindowButton _backBtn;
        private DarkWindowButton _settingsMinBtn;
        private DarkWindowButton _settingsCloseBtn;
        private RoundedPanel _prefsCard;
        private Label _themeTitleLabel;
        private ThemeSegmentedSwitch _themeModeSwitch;
        private WispPaletteButton _customizeThemeBtn;
        private Label _langTitleLabel;
        private ThemeSegmentedSwitch _langSwitch;
        private Font _listsHeaderTitleFont;
        private Font _listsHeaderSubFont;
        private StringFormat _listsHeaderSf;
        private SolidBrush _flipBgBrush;
        private float _borderInvalidateAccum;
        private volatile bool _isForeground = true;
        private volatile bool _wardrobeHighMotion;
        private readonly WispProgressState _progress = new WispProgressState();
        private WispCustomPalette _customPalette;
        private Panel _settingsMainView;
        private Panel _listsViewPanel;
        private Panel _themeStudioPanel;
        private SettingsSubView _subView;
        private Label _listsViewTitleLabel;
        private LinkLabel _resetThemeLink;
        private RoundedPanel _wardrobeCard;
        private Panel _wardrobeHeaderBar;
        private WispWardrobeStrip _wardrobeStrip;
        private int _wardrobeArrowHover; // 0=none, 1=up, 2=down
        private RoundedPanel _listsEntryCard;
        private bool _listsEntryHovered;
        private Label _settingsVersionLabel;
        private WispFooterShortcutButton _shortcutBtn;
        private System.Windows.Forms.Timer _shortcutResetTimer;
        private WispFooterUpdateButton _checkUpdatesBtn;
        private string _cachedZapretVersion = string.Empty;
        private int _usageSaveAccumSec;
        private RoundedPanel _listsFullCard;
        private LinkLabel _openListsFolderLink;
        private WispListFileGrid _listsFileGrid;
        private RoundedPanel _themeStudioCard;
        private WispThemeSlotStrip _themeSlotStrip;
        private WispColorWheel _colorWheel;
        private WispBrightnessBar _brightnessBar;
        private Label _colorHexLabel;
        private Label _presetsTitleLabel;
        private DarkButton[] _presetBtns;
        private Label _savedPresetsTitleLabel;
        private WispSavedPresetsStrip _savedPresetsStrip;
        private bool _suppressWheelEvents;
        private AccentNoticeBanner _listsWarningBanner;
        private Panel _listEditorOuter;
        private Panel _listEditorInner;
        private TextBox _listEditorBox;
        private Label _listStatusLabel;
        private DarkButton _saveListBtn;

        private List<ZapretListFile> _listFiles = new List<ZapretListFile>();
        private ZapretListFile _currentListFile;
        private bool _listDirty;
        private bool _suppressListChange;

        // 3D card-flip state
        private bool _isInSettings;
        private bool _isFlipping;
        private bool _flipToSettings;
        private float _flipProgress;
        private Bitmap _flipFrontBmp;
        private Bitmap _flipBackBmp;

        private bool _highResTimerActive;
        private int _probeGeneration;
        private int _tgProbeGeneration;
        private int _dialSwitchCount;
        private int _lastCommittedProfileIndex = -1;
        private bool _tgHintShown;
        private System.Windows.Forms.Timer _tgHintDelayTimer;

        // Startup update prompt state
        private MultiUpdateReport _startupUpdateResult;
        private bool _startupUpdateShown;
        private bool _manualUpdateChecking;
        private bool _isPreviewMode;

        // Tray
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayOpenItem;
        private ToolStripMenuItem _trayToggleItem;
        private ToolStripMenuItem _trayProfileMenu;
        private ToolStripMenuItem _trayTelegramItem;
        private ToolStripMenuItem _trayExitItem;

        private Thread _vsyncThread;
        private volatile bool _vsyncRunning;
        private int _vsyncFramePending;
        private System.Windows.Forms.Timer _healthTimer;
        private WheelMessageFilter _wheelFilter;
        private Icon _currentTrayIcon;
        private IntPtr _currentTrayIconHandle = IntPtr.Zero;

        private sealed class WheelMessageFilter : IMessageFilter
        {
            private readonly MainForm _owner;

            public WheelMessageFilter(MainForm owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL || _owner == null || _owner.IsDisposed || !_owner.Visible)
                {
                    return false;
                }
                if (_owner._isInSettings)
                {
                    if (_owner._isFlipping || _owner._subView != SettingsSubView.Main)
                    {
                        return false;
                    }
                    Point curSettings = Cursor.Position;
                    if (!WispTooltipManager.IsCursorOverRootWindow(_owner.Handle, curSettings))
                    {
                        return false;
                    }
                    RoundedPanel wCard = _owner._wardrobeCard;
                    WispWardrobeStrip wStrip = _owner._wardrobeStrip;
                    if (wCard != null && wStrip != null && wCard.Visible && wCard.IsHandleCreated)
                    {
                        Rectangle cardScreen = wCard.RectangleToScreen(wCard.ClientRectangle);
                        if (cardScreen.Contains(curSettings))
                        {
                            short wDelta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                            if (_owner._wispTooltips != null) _owner._wispTooltips.HideNow();
                            wStrip.ApplyExternalWheelDelta(wDelta);
                            return true;
                        }
                    }
                    return false;
                }
                if (_owner._isFlipping)
                {
                    return false;
                }
                if (_owner._splashOverlay != null && !_owner._splashOverlay.IsFinished)
                {
                    return false;
                }

                Point cur = Cursor.Position;
                if (!WispTooltipManager.IsCursorOverRootWindow(_owner.Handle, cur))
                {
                    return false;
                }

                WispRadialDial dial = _owner._profileDial;
                if (dial == null || !dial.Visible || !dial.IsHandleCreated)
                {
                    return false;
                }

                Rectangle dialScreen = dial.RectangleToScreen(dial.ClientRectangle);
                if (!dialScreen.Contains(cur))
                {
                    return false;
                }

                short wheelDelta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                _owner.DismissPinnedHelp();
                dial.ApplyExternalWheelDelta(wheelDelta);
                return true;
            }
        }

        private PillVisualState _visualState;
        private bool _isBypassActive;
        private bool _isTransitioning;
        private bool _isCustomDragging;
        private Point _dragStartScreen;
        private Point _dragStartFormLoc;
        private Control _dragCaptureControl;
        private bool _allowExit;
        private bool _shownTrayBalloon;
        private string _errorCaption;

        public MainForm(ZapretEngine engine, ZapretSettings settings) : this(engine, settings, false)
        {
        }

        public MainForm(ZapretEngine engine, ZapretSettings settings, bool skipSplash)
        {
            _engine = engine;
            _settings = settings;
            _isPreviewMode = skipSplash;
            _borderAngleDeg = 215f;
            _borderSpeedDeg = 28f;
            _vsyncTickDelegate = new MethodInvoker(OnVsyncTick);

            WispStrings.SetLanguage(_settings.IsEnglish);
            if (!TgWsProxyServer.IsValidSecretHex(_settings.TgProxySecret))
            {
                _settings.TgProxySecret = TgWsProxyServer.GenerateSecretHex();
                ZapretEngine.SaveSettings(_settings);
            }
            _progress.Load(_settings.EquippedCosmetic, _settings.TotalUsageSec, _settings.Achievements);
            WispCustomPalette defPal = WispCustomPalette.CreateDefault();
            _customPalette.Background = WispCustomPalette.ParseHex(_settings.CustomBg, defPal.Background);
            _customPalette.Surface = WispCustomPalette.ParseHex(_settings.CustomSurface, defPal.Surface);
            _customPalette.OfflineNeon = WispCustomPalette.ParseHex(_settings.CustomOffNeon, defPal.OfflineNeon);
            _customPalette.OnlineNeon = WispCustomPalette.ParseHex(_settings.CustomOnNeon, defPal.OnlineNeon);

            WispThemeId initialTheme = UiTheme.ParseThemeName(_settings.ThemeName);
            WispSounds.Enabled = true;
            UiTheme.ApplyCustomPalette(_customPalette, initialTheme == WispThemeId.Custom);
            if (initialTheme != WispThemeId.Custom)
            {
                UiTheme.ApplyTheme(WispThemeId.Classic);
            }
            try { _cachedZapretVersion = _engine.GetLocalZapretVersion(); } catch { _cachedZapretVersion = string.Empty; }

            if (!skipSplash)
            {
                WispSounds.InitializeAsync();
            }

            InitializeWindow();
            BuildBorderGeometry();
            RebuildWindowBorderTextures();

            InitializeFrontHost();
            _toggleButton.EquippedCosmetic = _progress.EquippedCosmetic;
            InitializeSettingsHost();
            InitializeTooltips();
            InitializeTray();
            SyncInitialProfile();
            LoadListsCatalog();
            ApplyVisualState(PillVisualState.Offline, null);
            ApplyLanguageToControls();
            ApplyThemeToControls();

            if (!skipSplash)
            {
                _splashOverlay = new WispSplashOverlay();
                int hostPadSplash = Math.Max(2, UiScale.Px(2));
                _splashOverlay.SetBounds(hostPadSplash, hostPadSplash, ClientSize.Width - hostPadSplash * 2, ClientSize.Height - hostPadSplash * 2);
                _splashOverlay.SplashFinished += OnSplashFinished;
                Controls.Add(_splashOverlay);
                _splashOverlay.BringToFront();
            }

            _engine.ProcessExitedUnexpectedly += OnEngineProcessExitedUnexpectedly;

            _healthTimer = new System.Windows.Forms.Timer();
            _healthTimer.Interval = 2000;
            _healthTimer.Tick += OnHealthTimerTick;
            _healthTimer.Start();

            if (!_isPreviewMode)
            {
                _wheelFilter = new WheelMessageFilter(this);
                Application.AddMessageFilter(_wheelFilter);
            }

            SystemEvents.SessionEnding += OnSessionEnding;
        }

        private void SetHighResTimer(bool enable)
        {
            if (enable && !_highResTimerActive)
            {
                try { timeBeginPeriod(1); _highResTimerActive = true; } catch { }
            }
            else if (!enable && _highResTimerActive)
            {
                try { timeEndPeriod(1); } catch { }
                _highResTimerActive = false;
            }
        }

        private void InitializeWindow()
        {
            Text = "WISP";
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.TextPrimary;
            ClientSize = UiScale.Sz(360, 496);
            DoubleBuffered = true;

            _wispTooltips = new WispTooltipManager(this);

            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null) Icon = exeIcon;
            }
            catch
            {
            }
        }

        private void BuildBorderGeometry()
        {
            float s = UiScale.Factor;
            int excl = UiScale.Px(8);
            if (_borderRegion != null) _borderRegion.Dispose();
            _borderRegion = new Region(new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
            _borderRegion.Exclude(new Rectangle(excl, excl, ClientSize.Width - excl * 2, ClientSize.Height - excl * 2));

            if (_windowBorderPath != null) _windowBorderPath.Dispose();
            float inset = 1.25f * s;
            RectangleF frameRect = new RectangleF(inset, inset, ClientSize.Width - inset * 2f, ClientSize.Height - inset * 2f);
            _windowBorderPath = GraphicsHelper.CreateRoundedRect(frameRect, 8.5f * s);
        }

        private void RebuildWindowBorderTextures()
        {
            WispThemeId tid = UiTheme.CurrentTheme;
            int rev = UiTheme.ThemeRevision;
            BorderThemePack pack;
            if (_borderPacks.TryGetValue(tid, out pack) && pack.Revision != rev)
            {
                pack.Dispose();
                _borderPacks.Remove(tid);
                pack = null;
            }
            if (pack == null)
            {
                pack = new BorderThemePack();
                pack.Revision = rev;
                bool light = UiTheme.IsLight;
                float maxAlpha = light ? 0.36f : 0.28f;
                pack.TexOffline = ConicCometBuilder.CreateWindowConicTexture(160, 0, maxAlpha, light);
                pack.TexConnecting = ConicCometBuilder.CreateWindowConicTexture(160, 1, maxAlpha + 0.04f, light);
                pack.TexOnline = ConicCometBuilder.CreateWindowConicTexture(160, 2, maxAlpha + 0.02f, light);

                pack.BrushOffline = new TextureBrush(pack.TexOffline, WrapMode.Clamp);
                pack.BrushConnecting = new TextureBrush(pack.TexConnecting, WrapMode.Clamp);
                pack.BrushOnline = new TextureBrush(pack.TexOnline, WrapMode.Clamp);

                float s = UiScale.Factor;
                pack.BaseBorderPen = new Pen(UiTheme.WindowBorder, Math.Max(1f, s));
                pack.SoftOfflinePen = new Pen(pack.BrushOffline, 4.0f * s);
                pack.SoftOfflinePen.LineJoin = LineJoin.Round;
                pack.CrispOfflinePen = new Pen(pack.BrushOffline, 1.4f * s);
                pack.CrispOfflinePen.LineJoin = LineJoin.Round;

                pack.SoftOnlinePen = new Pen(pack.BrushOnline, 4.0f * s);
                pack.SoftOnlinePen.LineJoin = LineJoin.Round;
                pack.CrispOnlinePen = new Pen(pack.BrushOnline, 1.4f * s);
                pack.CrispOnlinePen.LineJoin = LineJoin.Round;

                pack.SoftConnPen = new Pen(pack.BrushConnecting, 4.0f * s);
                pack.SoftConnPen.LineJoin = LineJoin.Round;
                pack.CrispConnPen = new Pen(pack.BrushConnecting, 1.4f * s);
                pack.CrispConnPen.LineJoin = LineJoin.Round;

                pack.FlipBgBrush = new SolidBrush(UiTheme.Background);
                _borderPacks[tid] = pack;
            }

            _winTexOffline = pack.TexOffline;
            _winTexConnecting = pack.TexConnecting;
            _winTexOnline = pack.TexOnline;
            _winBrushOffline = pack.BrushOffline;
            _winBrushConnecting = pack.BrushConnecting;
            _winBrushOnline = pack.BrushOnline;
            _winBaseBorderPen = pack.BaseBorderPen;
            _winSoftOfflinePen = pack.SoftOfflinePen;
            _winCrispOfflinePen = pack.CrispOfflinePen;
            _winSoftOnlinePen = pack.SoftOnlinePen;
            _winCrispOnlinePen = pack.CrispOnlinePen;
            _winSoftConnPen = pack.SoftConnPen;
            _winCrispConnPen = pack.CrispConnPen;
            _flipBgBrush = pack.FlipBgBrush;
        }

        private void DisposeWindowBorderTextures()
        {
            foreach (KeyValuePair<WispThemeId, BorderThemePack> kv in _borderPacks)
            {
                if (kv.Value != null) kv.Value.Dispose();
            }
            _borderPacks.Clear();
            _winBaseBorderPen = null;
            _winSoftOfflinePen = null;
            _winCrispOfflinePen = null;
            _winSoftOnlinePen = null;
            _winCrispOnlinePen = null;
            _winSoftConnPen = null;
            _winCrispConnPen = null;
            _flipBgBrush = null;
            _winBrushOffline = null;
            _winBrushConnecting = null;
            _winBrushOnline = null;
            _winTexOffline = null;
            _winTexConnecting = null;
            _winTexOnline = null;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                DismissPinnedHelp();
            }
            base.WndProc(ref m);
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            _isForeground = true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            _isForeground = false;
            DismissPinnedHelp();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            CloseChoiceDialog.ApplyDarkTitleBar(Handle);
            CloseChoiceDialog.ApplyRoundedCorners(Handle);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnsureWindowOnScreen();
            if (!_settingsHost.IsHandleCreated)
            {
                _settingsHost.CreateControl();
            }
            if (!_isPreviewMode)
            {
                Activate();
            }
            UpdateAnimationTimerState();

            if (!_isPreviewMode && _splashOverlay != null && !_splashOverlay.IsFinished)
            {
                try
                {
                    Bitmap revealBmp = new Bitmap(_frontHost.Width, _frontHost.Height, PixelFormat.Format32bppPArgb);
                    _frontHost.DrawToBitmap(revealBmp, new Rectangle(0, 0, _frontHost.Width, _frontHost.Height));
                    _splashOverlay.SetRevealBitmap(revealBmp);
                }
                catch
                {
                }

                ThreadPool.QueueUserWorkItem(delegate(object state)
                {
                    MultiUpdateReport res = WispUpdater.CheckAllUpdates(_engine, _settings, 3500);
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _startupUpdateResult = res;
                            if (_checkUpdatesBtn != null && res != null)
                            {
                                _checkUpdatesBtn.HasUpdateBadge = res.HasAnyUpdate;
                            }
                            MaybeShowStartupUpdatePrompt();
                        });
                    }
                });
            }
        }

        private void OnSplashFinished(object sender, EventArgs e)
        {
            if (_splashOverlay != null)
            {
                Controls.Remove(_splashOverlay);
                _splashOverlay.Dispose();
                _splashOverlay = null;
            }
            if (!_isPreviewMode)
            {
                Activate();
            }
            UpdateAnimationTimerState();
            MaybeShowStartupUpdatePrompt();
            ScheduleTelegramAutoHint();
        }

        private void ScheduleTelegramAutoHint()
        {
            if (_isPreviewMode || _tgHintShown || _isInSettings || _tgProxy.IsRunning) return;
            if (_tgHintDelayTimer != null)
            {
                _tgHintDelayTimer.Stop();
                _tgHintDelayTimer.Dispose();
                _tgHintDelayTimer = null;
            }
            _tgHintDelayTimer = new System.Windows.Forms.Timer();
            _tgHintDelayTimer.Interval = 300;
            _tgHintDelayTimer.Tick += delegate(object sender, EventArgs e)
            {
                if (_tgHintDelayTimer != null)
                {
                    _tgHintDelayTimer.Stop();
                    _tgHintDelayTimer.Dispose();
                    _tgHintDelayTimer = null;
                }
                if (IsDisposed || !Visible || _isPreviewMode || _tgHintShown || _isInSettings || _isFlipping || _tgProxy.IsRunning)
                {
                    return;
                }
                if (_wispTooltips == null || _wispTooltips.IsPinnedOpen || _telegramLamp == null) return;
                _tgHintShown = true;
                _wispTooltips.ShowTimedHintForControl(
                    _telegramLamp,
                    new TooltipContent(WispStrings.TgAutoHintTitle, WispStrings.TgAutoHintBody, Color.FromArgb(176, 184, 206)),
                    3800);
            };
            _tgHintDelayTimer.Start();
        }

        private void MaybeShowStartupUpdatePrompt()
        {
            if (_startupUpdateShown || _isPreviewMode) return;
            if (_splashOverlay != null && !_splashOverlay.IsFinished) return;
            if (_startupUpdateResult != null && _startupUpdateResult.HasAnyUpdate)
            {
                _startupUpdateShown = true;
                ShowUpdatePromptDialog(_startupUpdateResult);
            }
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            UpdateAnimationTimerState();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateAnimationTimerState();
        }

        private bool IsListsAnimating()
        {
            return false;
        }

        private void UpdateAnimationTimerState()
        {
            if (IsDisposed) return;
            bool shouldAnimate = Visible && WindowState != FormWindowState.Minimized && !_isPreviewMode && IsHandleCreated;
            _wardrobeHighMotion = shouldAnimate && _isInSettings && _subView == SettingsSubView.Main && _wardrobeStrip != null && _wardrobeStrip.IsScrolling;
            bool needHighRes = shouldAnimate && (_isFlipping || (_splashOverlay != null && !_splashOverlay.IsFinished) || (_profileDial != null && _profileDial.IsHighMotion) || _wardrobeHighMotion || IsListsAnimating());
            SetHighResTimer(needHighRes);

            if (shouldAnimate)
            {
                StartVsyncLoop();
                if (_wispTooltips != null) _wispTooltips.StartTracking();
            }
            else
            {
                StopVsyncLoop(false);
                if (_wispTooltips != null) _wispTooltips.StopTracking();
            }
        }

        private void StartVsyncLoop()
        {
            if (_vsyncRunning || IsDisposed || !IsHandleCreated) return;
            _vsyncRunning = true;
            Interlocked.Exchange(ref _vsyncFramePending, 0);
            _animWatch.Reset();
            _animWatch.Start();
            _vsyncThread = new Thread(VsyncWorkerLoop);
            _vsyncThread.IsBackground = true;
            _vsyncThread.Priority = ThreadPriority.AboveNormal;
            _vsyncThread.Start();
        }

        private void StopVsyncLoop(bool waitForExit)
        {
            _vsyncRunning = false;
            _animWatch.Stop();
            SetHighResTimer(false);
            if (waitForExit && _vsyncThread != null && _vsyncThread.IsAlive)
            {
                try { _vsyncThread.Join(120); } catch { }
                _vsyncThread = null;
            }
        }

        private void VsyncWorkerLoop()
        {
            Stopwatch paceSw = Stopwatch.StartNew();
            Stopwatch idleSw = Stopwatch.StartNew();

            while (_vsyncRunning && !IsDisposed)
            {
                paceSw.Restart();
                int hr = -1;
                try { hr = DwmFlush(); }
                catch { hr = -1; }

                if (hr != 0 || paceSw.ElapsedMilliseconds < 2)
                {
                    Thread.Sleep(10);
                }

                if (!_vsyncRunning || IsDisposed || !IsHandleCreated) break;

                bool highMotion = _isFlipping ||
                    (_splashOverlay != null && !_splashOverlay.IsFinished) ||
                    (_profileDial != null && _profileDial.IsHighMotion) ||
                    _wardrobeHighMotion ||
                    IsListsAnimating();

                double idleMinMs = _isForeground ? 15.5 : 33.3;
                if (!highMotion && idleSw.Elapsed.TotalMilliseconds < idleMinMs)
                {
                    continue;
                }

                if (Interlocked.CompareExchange(ref _vsyncFramePending, 1, 0) == 0)
                {
                    idleSw.Restart();
                    try
                    {
                        BeginInvoke(_vsyncTickDelegate);
                    }
                    catch
                    {
                        Interlocked.Exchange(ref _vsyncFramePending, 0);
                        break;
                    }
                }
            }
        }

        private void OnVsyncTick()
        {
            try
            {
                if (IsDisposed || !_vsyncRunning) return;
                StepAnimationFrame();
            }
            finally
            {
                Interlocked.Exchange(ref _vsyncFramePending, 0);
            }
        }

        private void StepAnimationFrame()
        {
            float dt = (float)_animWatch.Elapsed.TotalSeconds;
            _animWatch.Restart();
            if (dt <= 0f) dt = 0.012f;
            if (dt > 0.05f) dt = 0.05f;

            if (_splashOverlay != null && !_splashOverlay.IsFinished)
            {
                _splashOverlay.Step(dt);
                return;
            }

            if (_isFlipping)
            {
                _flipProgress = (float)(_flipWatch.Elapsed.TotalSeconds / FlipDurationSec);
                if (_flipProgress >= 1.0f)
                {
                    FinishCardFlip();
                }
                else
                {
                    Invalidate(false);
                    Update();
                }
                return;
            }

            // Expressive global mouse eye tracking across entire desktop
            if (!_isInSettings)
            {
                try
                {
                    Point pt = PointToClient(Cursor.Position);
                    float btnCx = _frontHost.Left + _toggleButton.Left + _toggleButton.Width * 0.5f;
                    float btnCy = _frontHost.Top + _toggleButton.Top + _toggleButton.Height * 0.5f;
                    float dx = pt.X - btnCx;
                    float dy = pt.Y - btnCy;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 0.5f)
                    {
                        float mag = dist / (float)Math.Sqrt(dist * dist + 115.0 * 115.0);
                        _toggleButton.SetGazeTarget((dx / dist) * mag, (dy / dist) * mag);
                    }
                    else
                    {
                        _toggleButton.SetGazeTarget(0f, 0f);
                    }
                }
                catch
                {
                }

                _toggleButton.StepAnimation(dt);
                _profileDial.StepAnimation(dt);
                _discordLamp.StepAnimation(dt);
                _youtubeLamp.StepAnimation(dt);
                _telegramLamp.StepAnimation(dt);
                _settingsBtn.StepAnimation(dt);
                _minBtn.StepAnimation(dt);
                _closeBtn.StepAnimation(dt);
            }
            else
            {
                _themeModeSwitch.StepAnimation(dt);
                _langSwitch.StepAnimation(dt);
                _backBtn.StepAnimation(dt);
                _settingsMinBtn.StepAnimation(dt);
                _settingsCloseBtn.StepAnimation(dt);
                _saveListBtn.StepAnimation(dt);
                if (_presetBtns != null)
                {
                    for (int i = 0; i < _presetBtns.Length; i++)
                    {
                        _presetBtns[i].StepAnimation(dt);
                    }
                }
                if (_subView == SettingsSubView.Main && _wardrobeStrip != null)
                {
                    _wardrobeStrip.StepAnimation(dt);
                    _wardrobeHighMotion = _wardrobeStrip.IsScrolling;
                }
                else
                {
                    _wardrobeHighMotion = false;
                }
            }

            if (_profileDial != null && _wispTooltips != null)
            {
                bool pinned = _wispTooltips.IsPinnedOpen;
                if (_profileDial.IsHelpActive != pinned)
                {
                    _profileDial.IsHelpActive = pinned;
                }
            }

            float targetBorderSpeed = (_visualState == PillVisualState.Connecting) ? 115f : 32f;
            _borderSpeedDeg += (targetBorderSpeed - _borderSpeedDeg) * (1f - (float)Math.Exp(-dt * 6.0));
            _borderAngleDeg = (_borderAngleDeg + _borderSpeedDeg * dt) % 360f;

            float targetOnline = (_visualState == PillVisualState.Online) ? 1f : (_visualState == PillVisualState.Offline ? 0f : _borderOnlineBlend);
            float targetConn = (_visualState == PillVisualState.Connecting) ? 1f : 0f;
            float kBlend = 1f - (float)Math.Exp(-dt * 8.0);
            _borderOnlineBlend += (targetOnline - _borderOnlineBlend) * kBlend;
            _borderConnBlend += (targetConn - _borderConnBlend) * kBlend;

            bool borderActive = (_visualState == PillVisualState.Connecting) ||
                IsListsAnimating() ||
                (_profileDial != null && _profileDial.IsHighMotion) ||
                Math.Abs(targetOnline - _borderOnlineBlend) > 0.01f ||
                Math.Abs(targetConn - _borderConnBlend) > 0.01f;

            _borderInvalidateAccum += dt;
            float borderInterval = _wardrobeHighMotion ? 0.064f : 0.032f;
            if (borderActive || _borderInvalidateAccum >= borderInterval)
            {
                _borderInvalidateAccum = 0f;
                if (_borderRegion != null)
                {
                    Invalidate(_borderRegion, false);
                }
                else
                {
                    Invalidate(false);
                }
            }
        }

        private void InitializeFrontHost()
        {
            int hostPad = Math.Max(2, UiScale.Px(2));
            _frontHost = new ThemeHostPanel();
            _frontHost.SetBounds(hostPad, hostPad, ClientSize.Width - hostPad * 2, ClientSize.Height - hostPad * 2);
            _frontHost.BackColor = UiTheme.Background;
            AttachDragHandlers(_frontHost);
            _frontHost.Paint += OnFrontHostPaint;

            _settingsBtn = new DarkWindowButton(WindowGlyphKind.Settings);
            _settingsBtn.Location = UiScale.Pt(244, 8);
            _settingsBtn.Click += delegate(object sender, EventArgs e)
            {
                if (!_isFlipping && !_isTransitioning)
                {
                    WispSounds.PlayUiClick();
                    StartCardFlip(true);
                }
            };

            _minBtn = new DarkWindowButton(WindowGlyphKind.Minimize);
            _minBtn.Location = UiScale.Pt(278, 8);
            _minBtn.Click += delegate(object sender, EventArgs e)
            {
                WindowState = FormWindowState.Minimized;
            };

            _closeBtn = new DarkWindowButton(WindowGlyphKind.Close);
            _closeBtn.Location = UiScale.Pt(312, 8);
            _closeBtn.Click += delegate(object sender, EventArgs e)
            {
                Close();
            };

            _toggleButton = new WispToggleButton();
            _toggleButton.Location = new Point((_frontHost.Width - _toggleButton.Width) / 2, UiScale.Px(22));
            _toggleButton.Click += OnToggleButtonClick;

            _statusCaptionLabel = new Label();
            _statusCaptionLabel.Font = UiFonts.CreateSmall(8.0f, false);
            _statusCaptionLabel.BackColor = Color.Transparent;
            _statusCaptionLabel.TextAlign = ContentAlignment.MiddleCenter;
            _statusCaptionLabel.AutoEllipsis = true;
            _statusCaptionLabel.AutoSize = false;
            _statusCaptionLabel.SetBounds(UiScale.Px(12), UiScale.Px(192), _frontHost.Width - UiScale.Px(24), UiScale.Px(20));
            AttachDragHandlers(_statusCaptionLabel);

            _discordLamp = new ServiceLampPill("Discord");
            _discordLamp.Location = UiScale.Pt(20, 232);
            _discordLamp.Click += OnLampClicked;

            _youtubeLamp = new ServiceLampPill("YouTube");
            _youtubeLamp.Location = UiScale.Pt(128, 232);
            _youtubeLamp.Click += OnLampClicked;

            _telegramLamp = new ServiceLampPill("Telegram");
            _telegramLamp.IsStandaloneToggle = true;
            _telegramLamp.Location = UiScale.Pt(236, 232);
            _telegramLamp.MouseUp += OnTelegramLampMouseUp;

            _profileCard = new RoundedPanel();
            _profileCard.SetBounds(UiScale.Px(20), UiScale.Px(274), UiScale.Px(316), UiScale.Px(162));

            _profileDial = new WispRadialDial();
            _profileDial.SetBounds(1, 1, _profileCard.Width - 2, _profileCard.Height - 2);
            _profileDial.SelectedIndexChanged += OnDialValueChanged;
            _profileDial.SelectedIndexCommitted += OnDialValueCommitted;
            _profileDial.DetentTicked += delegate(int detentIdx)
            {
                WispSounds.PlayDialTick(detentIdx);
            };
            _profileDial.HelpBadgeClicked += delegate(object sender, EventArgs e)
            {
                ToggleDialHelpPopover();
            };
            _profileDial.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (!_profileDial.HelpBadgeBounds.Contains(e.Location))
                {
                    DismissPinnedHelp();
                }
            };

            _profileCard.Controls.Add(_profileDial);

            string footerText = "zapret & tgws by Flowseal  \u00B7  gui by etozhepizza";
            _footerCreditsLabel = new LinkLabel();
            _footerCreditsLabel.UseMnemonic = false;
            _footerCreditsLabel.Text = footerText;
            _footerCreditsLabel.Links.Clear();
            int idxFlowseal = footerText.IndexOf("Flowseal");
            int idxPizza = footerText.IndexOf("etozhepizza");
            if (idxFlowseal >= 0) _footerCreditsLabel.Links.Add(idxFlowseal, "Flowseal".Length, "https://github.com/Flowseal");
            if (idxPizza >= 0) _footerCreditsLabel.Links.Add(idxPizza, "etozhepizza".Length, "https://github.com/etozhepizza");

            _footerCreditsLabel.Font = UiFonts.CreateSmall(8.0f, false);
            _footerCreditsLabel.LinkBehavior = LinkBehavior.HoverUnderline;
            _footerCreditsLabel.BackColor = Color.Transparent;
            _footerCreditsLabel.TextAlign = ContentAlignment.MiddleCenter;
            _footerCreditsLabel.AutoSize = false;
            _footerCreditsLabel.SetBounds(UiScale.Px(8), UiScale.Px(450), _frontHost.Width - UiScale.Px(16), UiScale.Px(22));
            _footerCreditsLabel.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e)
            {
                string url = e.Link != null ? (e.Link.LinkData as string) : null;
                if (!IsSafeHttpsUrl(url)) return;
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo(url);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    if (!_isPreviewMode)
                    {
                        UnlockAchievementAndNotify(WispAchievements.OpenSource);
                    }
                }
                catch
                {
                }
            };

            _frontHost.Controls.Add(_settingsBtn);
            _frontHost.Controls.Add(_minBtn);
            _frontHost.Controls.Add(_closeBtn);
            _frontHost.Controls.Add(_toggleButton);
            _frontHost.Controls.Add(_statusCaptionLabel);
            _frontHost.Controls.Add(_discordLamp);
            _frontHost.Controls.Add(_youtubeLamp);
            _frontHost.Controls.Add(_telegramLamp);
            _frontHost.Controls.Add(_profileCard);
            _frontHost.Controls.Add(_footerCreditsLabel);
            _settingsBtn.BringToFront();
            _minBtn.BringToFront();
            _closeBtn.BringToFront();
            _statusCaptionLabel.BringToFront();

            Controls.Add(_frontHost);
        }

        private void InitializeSettingsHost()
        {
            int hostPad = Math.Max(2, UiScale.Px(2));
            _settingsHost = new ThemeHostPanel();
            _settingsHost.SetBounds(hostPad, hostPad, ClientSize.Width - hostPad * 2, ClientSize.Height - hostPad * 2);
            _settingsHost.BackColor = UiTheme.Background;
            AttachDragHandlers(_settingsHost);
            _settingsHost.Visible = false;

            _backBtn = new DarkWindowButton(WindowGlyphKind.Back);
            _backBtn.Location = UiScale.Pt(16, 8);
            _backBtn.Click += delegate(object sender, EventArgs e)
            {
                if (_isFlipping) return;
                WispSounds.PlayUiClick();
                if (_subView != SettingsSubView.Main)
                {
                    SetSettingsSubView(SettingsSubView.Main);
                }
                else
                {
                    StartCardFlip(false);
                }
            };

            _listsViewTitleLabel = new Label();
            _listsViewTitleLabel.Font = UiFonts.CreateText(9.6f, true);
            _listsViewTitleLabel.BackColor = Color.Transparent;
            _listsViewTitleLabel.TextAlign = ContentAlignment.MiddleLeft;
            _listsViewTitleLabel.AutoSize = false;
            _listsViewTitleLabel.SetBounds(UiScale.Px(52), UiScale.Px(12), UiScale.Px(150), UiScale.Px(22));
            _listsViewTitleLabel.Visible = false;
            AttachDragHandlers(_listsViewTitleLabel);

            _resetThemeLink = new LinkLabel();
            _resetThemeLink.Font = UiFonts.CreateSmall(8.4f, false);
            _resetThemeLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _resetThemeLink.BackColor = Color.Transparent;
            _resetThemeLink.TextAlign = ContentAlignment.MiddleRight;
            _resetThemeLink.AutoSize = false;
            _resetThemeLink.SetBounds(UiScale.Px(204), UiScale.Px(15), UiScale.Px(68), UiScale.Px(18));
            _resetThemeLink.Visible = false;
            _resetThemeLink.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e)
            {
                WispSounds.PlayUiClick();
                ResetCustomTheme();
            };

            _openListsFolderLink = new LinkLabel();
            _openListsFolderLink.Font = UiFonts.CreateSmall(8.4f, false);
            _openListsFolderLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _openListsFolderLink.BackColor = Color.Transparent;
            _openListsFolderLink.TextAlign = ContentAlignment.MiddleRight;
            _openListsFolderLink.AutoSize = false;
            _openListsFolderLink.SetBounds(UiScale.Px(204), UiScale.Px(15), UiScale.Px(68), UiScale.Px(18));
            _openListsFolderLink.Visible = false;
            _openListsFolderLink.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e)
            {
                try
                {
                    string dir = Path.Combine(_engine.ZapretRoot, "lists");
                    if (Directory.Exists(dir))
                    {
                        string explorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                        ProcessStartInfo psi = new ProcessStartInfo(explorerPath, "\"" + dir + "\"");
                        psi.UseShellExecute = true;
                        Process.Start(psi);
                    }
                }
                catch
                {
                }
            };

            _settingsMinBtn = new DarkWindowButton(WindowGlyphKind.Minimize);
            _settingsMinBtn.Location = UiScale.Pt(278, 8);
            _settingsMinBtn.Click += delegate(object sender, EventArgs e)
            {
                WindowState = FormWindowState.Minimized;
            };

            _settingsCloseBtn = new DarkWindowButton(WindowGlyphKind.Close);
            _settingsCloseBtn.Location = UiScale.Pt(312, 8);
            _settingsCloseBtn.Click += delegate(object sender, EventArgs e)
            {
                Close();
            };

            _settingsMainView = new Panel();
            _settingsMainView.SetBounds(0, UiScale.Px(44), UiScale.Px(356), UiScale.Px(408));
            _settingsMainView.BackColor = Color.Transparent;
            AttachDragHandlers(_settingsMainView);

            // Card 1: Compact grouped preferences (Classic|Custom + Studio button, Language)
            _prefsCard = new RoundedPanel();
            _prefsCard.SetBounds(UiScale.Px(20), UiScale.Px(2), UiScale.Px(316), UiScale.Px(108));
            AttachDragHandlers(_prefsCard);
            _prefsCard.Paint += OnPrefsCardPaint;

            _themeTitleLabel = new Label();
            _themeTitleLabel.Font = UiFonts.CreateText(9.0f, true);
            _themeTitleLabel.BackColor = Color.Transparent;
            _themeTitleLabel.AutoSize = true;
            _themeTitleLabel.Location = UiScale.Pt(16, 16);
            AttachDragHandlers(_themeTitleLabel);

            _themeModeSwitch = new ThemeSegmentedSwitch();
            _themeModeSwitch.Size = UiScale.Sz(146, 30);
            _themeModeSwitch.SetInitialState(UiTheme.CurrentTheme == WispThemeId.Custom);
            _themeModeSwitch.Location = UiScale.Pt(114, 11);
            _themeModeSwitch.ThemeChanged += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                ApplyAppTheme(_themeModeSwitch.IsLightSelected ? WispThemeId.Custom : WispThemeId.Classic, true);
            };

            _customizeThemeBtn = new WispPaletteButton();
            _customizeThemeBtn.Location = UiScale.Pt(266, 11);
            _customizeThemeBtn.Click += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                if (UiTheme.CurrentTheme != WispThemeId.Custom)
                {
                    _themeModeSwitch.SetInitialState(true);
                    ApplyAppTheme(WispThemeId.Custom, false);
                }
                SyncThemeStudioControls();
                SetSettingsSubView(SettingsSubView.ThemeStudio);
            };

            _langTitleLabel = new Label();
            _langTitleLabel.Font = UiFonts.CreateText(9.0f, true);
            _langTitleLabel.BackColor = Color.Transparent;
            _langTitleLabel.AutoSize = true;
            _langTitleLabel.Location = UiScale.Pt(16, 69);
            AttachDragHandlers(_langTitleLabel);

            _langSwitch = new ThemeSegmentedSwitch();
            _langSwitch.Size = UiScale.Sz(104, 28);
            _langSwitch.SetLabels(WispStrings.LangRu, WispStrings.LangEn);
            _langSwitch.SetInitialState(_settings.IsEnglish);
            _langSwitch.Location = UiScale.Pt(196, 65);
            _langSwitch.ThemeChanged += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                ApplyAppLanguage(_langSwitch.IsLightSelected);
            };

            _prefsCard.Controls.Add(_themeTitleLabel);
            _prefsCard.Controls.Add(_themeModeSwitch);
            _prefsCard.Controls.Add(_customizeThemeBtn);
            _prefsCard.Controls.Add(_langTitleLabel);
            _prefsCard.Controls.Add(_langSwitch);

            _listsHeaderTitleFont = UiFonts.CreateText(9.2f, true);
            _listsHeaderSubFont = UiFonts.CreateSmall(8.0f, false);
            _listsHeaderSf = new StringFormat();
            _listsHeaderSf.Alignment = StringAlignment.Near;
            _listsHeaderSf.LineAlignment = StringAlignment.Center;

            // Card 2: Scrollable Ghost Wardrobe (uniform 4-column grid + HOLO GitHub card)
            _wardrobeCard = new RoundedPanel();
            _wardrobeCard.SetBounds(UiScale.Px(20), UiScale.Px(120), UiScale.Px(316), UiScale.Px(188));

            _wardrobeHeaderBar = new Panel();
            _wardrobeHeaderBar.SetBounds(0, 0, UiScale.Px(316), UiScale.Px(40));
            _wardrobeHeaderBar.BackColor = Color.Transparent;
            _wardrobeHeaderBar.Paint += OnWardrobeHeaderPaint;
            _wardrobeHeaderBar.MouseMove += OnWardrobeHeaderMouseMove;
            _wardrobeHeaderBar.MouseLeave += delegate(object sender, EventArgs e)
            {
                if (_wardrobeArrowHover != 0)
                {
                    _wardrobeArrowHover = 0;
                    _wardrobeHeaderBar.Cursor = Cursors.Default;
                    _wardrobeHeaderBar.Invalidate();
                }
            };
            _wardrobeHeaderBar.MouseDown += OnWardrobeHeaderMouseDown;

            _wardrobeStrip = new WispWardrobeStrip();
            _wardrobeStrip.Location = UiScale.Pt(16, 44);
            _wardrobeStrip.BindProgress(_progress);
            _wardrobeStrip.CosmeticSelected += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                _toggleButton.EquippedCosmetic = _progress.EquippedCosmetic;
                _settings.EquippedCosmetic = WispProgressState.ToKey(_progress.EquippedCosmetic);
                ZapretEngine.SaveSettings(_settings);
            };
            _wardrobeStrip.HoveredSlotChanged += delegate(object sender, EventArgs e)
            {
                if (_wispTooltips != null) _wispTooltips.RefreshHoverNow();
            };
            _wardrobeStrip.ScrollStateChanged += delegate(object sender, EventArgs e)
            {
                _wardrobeHeaderBar.Invalidate();
                UpdateAnimationTimerState();
            };
            _wardrobeStrip.ScrollStarted += delegate(object sender, EventArgs e)
            {
                if (_wispTooltips != null) _wispTooltips.HideNow();
            };

            _wardrobeCard.Controls.Add(_wardrobeHeaderBar);
            _wardrobeCard.Controls.Add(_wardrobeStrip);

            // Card 3: Clean Apple-style drill-down entry card to Lists Editor sub-view
            _listsEntryCard = new RoundedPanel();
            _listsEntryCard.SetBounds(UiScale.Px(20), UiScale.Px(320), UiScale.Px(316), UiScale.Px(56));
            _listsEntryCard.Cursor = Cursors.Hand;
            _listsEntryCard.Paint += OnListsEntryCardPaint;
            _listsEntryCard.MouseEnter += delegate(object sender, EventArgs e) { _listsEntryHovered = true; _listsEntryCard.Invalidate(); };
            _listsEntryCard.MouseLeave += delegate(object sender, EventArgs e) { _listsEntryHovered = false; _listsEntryCard.Invalidate(); };
            _listsEntryCard.Click += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                if (!_isPreviewMode)
                {
                    UnlockAchievementAndNotify(WispAchievements.ListsInspector);
                }
                SetSettingsSubView(SettingsSubView.Lists);
            };

            _settingsMainView.Controls.Add(_prefsCard);
            _settingsMainView.Controls.Add(_wardrobeCard);
            _settingsMainView.Controls.Add(_listsEntryCard);

            // Sub-view 2: Dedicated spacious Lists Editor (2-column chip grid + 188px editor)
            _listsViewPanel = new Panel();
            _listsViewPanel.SetBounds(0, UiScale.Px(44), UiScale.Px(356), UiScale.Px(408));
            _listsViewPanel.BackColor = Color.Transparent;
            _listsViewPanel.Visible = false;

            _listsFullCard = new RoundedPanel();
            _listsFullCard.SetBounds(UiScale.Px(20), UiScale.Px(2), UiScale.Px(316), UiScale.Px(404));

            _listsFileGrid = new WispListFileGrid();
            _listsFileGrid.Location = UiScale.Pt(16, 14);
            _listsFileGrid.SelectedIndexChanged += OnListsSelectorSelectedIndexChanged;
            _listsFileGrid.HoveredItemChanged += delegate(object sender, EventArgs e)
            {
                if (_wispTooltips != null) _wispTooltips.RefreshHoverNow();
            };

            _listsWarningBanner = new AccentNoticeBanner();
            _listsWarningBanner.Location = UiScale.Pt(16, 126);

            _listEditorOuter = new Panel();
            _listEditorOuter.SetBounds(UiScale.Px(16), UiScale.Px(164), UiScale.Px(284), UiScale.Px(188));
            _listEditorOuter.Padding = new Padding(Math.Max(1, UiScale.Px(1)));

            _listEditorInner = new Panel();
            _listEditorInner.Dock = DockStyle.Fill;
            _listEditorInner.Padding = UiScale.Pad(8, 6, 4, 6);

            _listEditorBox = new TextBox();
            _listEditorBox.Multiline = true;
            _listEditorBox.BorderStyle = BorderStyle.None;
            _listEditorBox.ScrollBars = ScrollBars.Vertical;
            _listEditorBox.AcceptsReturn = true;
            _listEditorBox.WordWrap = false;
            _listEditorBox.Dock = DockStyle.Fill;
            _listEditorBox.Font = UiFonts.CreateMono(8.6f);
            _listEditorBox.TextChanged += OnListEditorTextChanged;
            _listEditorBox.HandleCreated += delegate(object sender, EventArgs e)
            {
                try { SetWindowTheme(_listEditorBox.Handle, UiTheme.IsLight ? "Explorer" : "DarkMode_Explorer", null); } catch { }
            };

            _listEditorInner.Controls.Add(_listEditorBox);
            _listEditorOuter.Controls.Add(_listEditorInner);

            _listStatusLabel = new Label();
            _listStatusLabel.Font = UiFonts.CreateSmall(8.2f, false);
            _listStatusLabel.BackColor = Color.Transparent;
            _listStatusLabel.AutoEllipsis = true;
            _listStatusLabel.AutoSize = false;
            _listStatusLabel.SetBounds(UiScale.Px(16), UiScale.Px(366), UiScale.Px(164), UiScale.Px(20));

            _saveListBtn = new DarkButton();
            _saveListBtn.ButtonStyle = DarkButtonStyle.Primary;
            _saveListBtn.SetBounds(UiScale.Px(188), UiScale.Px(361), UiScale.Px(112), UiScale.Px(30));
            _saveListBtn.Click += OnSaveListButtonClick;

            _listsFullCard.Controls.Add(_listsFileGrid);
            _listsFullCard.Controls.Add(_listsWarningBanner);
            _listsFullCard.Controls.Add(_listEditorOuter);
            _listsFullCard.Controls.Add(_listStatusLabel);
            _listsFullCard.Controls.Add(_saveListBtn);

            _listsViewPanel.Controls.Add(_listsFullCard);

            // Sub-view 3: Custom Theme Studio (4 slots + HSV wheel + brightness + quick presets + saved presets + preview)
            _themeStudioPanel = new Panel();
            _themeStudioPanel.SetBounds(0, UiScale.Px(44), UiScale.Px(356), UiScale.Px(408));
            _themeStudioPanel.BackColor = Color.Transparent;
            _themeStudioPanel.Visible = false;

            _themeStudioCard = new RoundedPanel();
            _themeStudioCard.SetBounds(UiScale.Px(20), UiScale.Px(2), UiScale.Px(316), UiScale.Px(404));

            _themeSlotStrip = new WispThemeSlotStrip();
            _themeSlotStrip.Location = UiScale.Pt(16, 14);
            _themeSlotStrip.SetPalette(_customPalette);
            _themeSlotStrip.SelectedSlotChanged += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                SyncWheelToSelectedSlot();
            };

            _colorWheel = new WispColorWheel();
            _colorWheel.Location = UiScale.Pt(46, 76);
            _colorWheel.ColorChanging += OnColorWheelOrBarChanging;
            _colorWheel.ColorCommitted += delegate(object sender, EventArgs e)
            {
                CommitCustomTheme();
            };

            _brightnessBar = new WispBrightnessBar();
            _brightnessBar.Location = UiScale.Pt(222, 76);
            _brightnessBar.ValueChanging += OnColorWheelOrBarChanging;
            _brightnessBar.ValueCommitted += delegate(object sender, EventArgs e)
            {
                CommitCustomTheme();
            };

            _colorHexLabel = new Label();
            _colorHexLabel.Font = UiFonts.CreateMono(8.5f);
            _colorHexLabel.BackColor = Color.Transparent;
            _colorHexLabel.TextAlign = ContentAlignment.MiddleCenter;
            _colorHexLabel.AutoSize = false;
            _colorHexLabel.SetBounds(UiScale.Px(16), UiScale.Px(238), UiScale.Px(284), UiScale.Px(18));

            _presetsTitleLabel = new Label();
            _presetsTitleLabel.Font = UiFonts.CreateSmall(8.0f, true);
            _presetsTitleLabel.BackColor = Color.Transparent;
            _presetsTitleLabel.AutoSize = true;
            _presetsTitleLabel.Location = UiScale.Pt(16, 266);

            _presetBtns = new DarkButton[4];
            for (int i = 0; i < 4; i++)
            {
                int pIdx = i;
                DarkButton btn = new DarkButton();
                btn.ButtonStyle = DarkButtonStyle.Secondary;
                btn.Font = UiFonts.CreateSmall(7.8f, true);
                btn.SetBounds(UiScale.Px(16 + i * 72), UiScale.Px(286), UiScale.Px(68), UiScale.Px(28));
                btn.Click += delegate(object sender, EventArgs e)
                {
                    WispSounds.PlayUiClick();
                    ApplyCustomPreset(pIdx);
                };
                _presetBtns[i] = btn;
                _themeStudioCard.Controls.Add(btn);
            }

            _savedPresetsTitleLabel = new Label();
            _savedPresetsTitleLabel.Font = UiFonts.CreateSmall(8.0f, true);
            _savedPresetsTitleLabel.BackColor = Color.Transparent;
            _savedPresetsTitleLabel.AutoSize = true;
            _savedPresetsTitleLabel.Location = UiScale.Pt(16, 326);

            _savedPresetsStrip = new WispSavedPresetsStrip();
            _savedPresetsStrip.Location = UiScale.Pt(16, 346);
            _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            _savedPresetsStrip.ApplySlotRequested += delegate(object sender, WispSavedPresetEventArgs e)
            {
                WispSounds.PlayUiClick();
                ApplySavedPresetSlot(e.SlotIndex);
            };
            _savedPresetsStrip.SaveSlotRequested += delegate(object sender, WispSavedPresetEventArgs e)
            {
                WispSounds.PlayUiClick();
                SaveCustomPresetToSlot(e.SlotIndex, null);
            };
            _savedPresetsStrip.DeleteSlotRequested += delegate(object sender, WispSavedPresetEventArgs e)
            {
                WispSounds.PlayUiClick();
                DeleteSavedPresetSlot(e.SlotIndex);
            };

            _themeStudioCard.Controls.Add(_themeSlotStrip);
            _themeStudioCard.Controls.Add(_colorWheel);
            _themeStudioCard.Controls.Add(_brightnessBar);
            _themeStudioCard.Controls.Add(_colorHexLabel);
            _themeStudioCard.Controls.Add(_presetsTitleLabel);
            _themeStudioCard.Controls.Add(_savedPresetsTitleLabel);
            _themeStudioCard.Controls.Add(_savedPresetsStrip);
            _themeStudioPanel.Controls.Add(_themeStudioCard);

            _settingsVersionLabel = new Label();
            _settingsVersionLabel.Font = UiFonts.CreateSmall(7.4f, false);
            _settingsVersionLabel.BackColor = Color.Transparent;
            _settingsVersionLabel.TextAlign = ContentAlignment.MiddleLeft;
            _settingsVersionLabel.AutoEllipsis = true;
            _settingsVersionLabel.AutoSize = false;
            _settingsVersionLabel.SetBounds(UiScale.Px(20), UiScale.Px(461), UiScale.Px(140), UiScale.Px(20));
            AttachDragHandlers(_settingsVersionLabel);

            _shortcutBtn = new WispFooterShortcutButton();
            _shortcutBtn.Location = UiScale.Pt(164, 459);
            _shortcutBtn.Click += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                OnCreateShortcutClicked();
            };

            _checkUpdatesBtn = new WispFooterUpdateButton();
            _checkUpdatesBtn.Location = UiScale.Pt(238, 459);
            _checkUpdatesBtn.Click += delegate(object sender, EventArgs e)
            {
                WispSounds.PlayUiClick();
                RunManualUpdateCheck();
            };

            _settingsHost.Controls.Add(_backBtn);
            _settingsHost.Controls.Add(_listsViewTitleLabel);
            _settingsHost.Controls.Add(_openListsFolderLink);
            _settingsHost.Controls.Add(_resetThemeLink);
            _settingsHost.Controls.Add(_settingsMinBtn);
            _settingsHost.Controls.Add(_settingsCloseBtn);
            _settingsHost.Controls.Add(_settingsMainView);
            _settingsHost.Controls.Add(_listsViewPanel);
            _settingsHost.Controls.Add(_themeStudioPanel);
            _settingsHost.Controls.Add(_settingsVersionLabel);
            _settingsHost.Controls.Add(_shortcutBtn);
            _settingsHost.Controls.Add(_checkUpdatesBtn);

            Controls.Add(_settingsHost);
        }

        private void OnPrefsCardPaint(object sender, PaintEventArgs e)
        {
            float s = UiScale.Factor;
            float y = 53f * s;
            float pad = 16f * s;
            using (Pen p = new Pen(UiTheme.SurfaceBorder, Math.Max(1f, s)))
            {
                e.Graphics.DrawLine(p, pad, y, _prefsCard.Width - pad, y);
            }
        }

        private static RectangleF WardrobeUpArrowRect() { return UiScale.RectF(256f, 10f, 20f, 20f); }
        private static RectangleF WardrobeDownArrowRect() { return UiScale.RectF(280f, 10f, 20f, 20f); }

        private void OnWardrobeHeaderMouseMove(object sender, MouseEventArgs e)
        {
            int next = 0;
            if (WardrobeUpArrowRect().Contains(e.X, e.Y) && _wardrobeStrip.CanScrollUp) next = 1;
            else if (WardrobeDownArrowRect().Contains(e.X, e.Y) && _wardrobeStrip.CanScrollDown) next = 2;

            if (next != _wardrobeArrowHover)
            {
                _wardrobeArrowHover = next;
                _wardrobeHeaderBar.Cursor = (next != 0) ? Cursors.Hand : Cursors.Default;
                _wardrobeHeaderBar.Invalidate();
            }
        }

        private void OnWardrobeHeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (WardrobeUpArrowRect().Contains(e.X, e.Y) && _wardrobeStrip.CanScrollUp)
            {
                WispSounds.PlayUiClick();
                if (_wispTooltips != null) _wispTooltips.HideNow();
                _wardrobeStrip.ScrollByRows(-1);
                return;
            }
            if (WardrobeDownArrowRect().Contains(e.X, e.Y) && _wardrobeStrip.CanScrollDown)
            {
                WispSounds.PlayUiClick();
                if (_wispTooltips != null) _wispTooltips.HideNow();
                _wardrobeStrip.ScrollByRows(1);
                return;
            }
        }

        private void OnWardrobeHeaderPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float s = UiScale.Factor;
            string title = WispStrings.WardrobeCardTitle;
            using (SolidBrush tb = new SolidBrush(UiTheme.TextPrimary))
            using (SolidBrush sb = new SolidBrush(UiTheme.TextMuted))
            {
                g.DrawString(title, _listsHeaderTitleFont, tb, UiScale.RectF(16f, 5f, 195f, 20f), _listsHeaderSf);
                g.DrawString(WispStrings.WardrobeUnlockedCount(_progress.UnlockedCount(), WispProgressState.TotalCosmeticsCount), _listsHeaderSubFont, sb, UiScale.RectF(16f, 22f, 140f, 16f), _listsHeaderSf);
            }

            DrawWardrobeChevronBtn(g, WardrobeUpArrowRect(), true, _wardrobeStrip != null && _wardrobeStrip.CanScrollUp, _wardrobeArrowHover == 1, s);
            DrawWardrobeChevronBtn(g, WardrobeDownArrowRect(), false, _wardrobeStrip != null && _wardrobeStrip.CanScrollDown, _wardrobeArrowHover == 2, s);
        }

        private static void DrawWardrobeChevronBtn(Graphics g, RectangleF r, bool up, bool enabled, bool hovered, float s)
        {
            Color bg = hovered && enabled ? UiTheme.SurfaceElevated : UiTheme.TrackBg;
            Color br = hovered && enabled ? UiTheme.StateAccent : UiTheme.SurfaceBorder;
            Color fg = enabled ? (hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary) : UiTheme.TextWhisper;

            using (GraphicsPath p = GraphicsHelper.CreateRoundedRect(r, 6f * s))
            using (SolidBrush b = new SolidBrush(bg))
            using (Pen pen = new Pen(br, Math.Max(1f, s)))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }

            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float dy = (up ? 1.8f : -1.8f) * s;
            float dx = 3.6f * s;
            using (Pen cp = new Pen(fg, 1.55f * s))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                g.DrawLines(cp, new PointF[]
                {
                    new PointF(cx - dx, cy + dy),
                    new PointF(cx, cy - dy),
                    new PointF(cx + dx, cy + dy)
                });
            }
        }

        private void OnListsEntryCardPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            Color bg = _listsEntryHovered ? UiTheme.SurfaceElevated : UiTheme.Surface;
            Color border = _listsEntryHovered ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder;
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, _listsEntryCard.Width - 1.5f * penW, _listsEntryCard.Height - 1.5f * penW);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 14f * s))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(border, penW))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            using (SolidBrush tb = new SolidBrush(UiTheme.TextPrimary))
            using (SolidBrush sb = new SolidBrush(UiTheme.TextMuted))
            {
                g.DrawString(WispStrings.ListsCardTitle, _listsHeaderTitleFont, tb, UiScale.RectF(16f, 8f, 240f, 22f), _listsHeaderSf);
                g.DrawString(WispStrings.ListsEntrySubtitle(_listFiles.Count), _listsHeaderSubFont, sb, UiScale.RectF(16f, 28f, 245f, 18f), _listsHeaderSf);
            }

            float cx = _listsEntryCard.Width - 20f * s;
            float cy = _listsEntryCard.Height * 0.5f;
            float cdx = 2.5f * s;
            float cdy = 4.5f * s;
            Color chevCol = _listsEntryHovered ? UiTheme.StateAccent : UiTheme.TextMuted;
            using (Pen cp = new Pen(chevCol, 1.7f * s))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                g.DrawLine(cp, cx - cdx, cy - cdy, cx + cdx, cy);
                g.DrawLine(cp, cx + cdx, cy, cx - cdx, cy + cdy);
            }
        }

        private void SetSettingsSubView(SettingsSubView target)
        {
            if (_subView == target &&
                _settingsMainView.Visible == (target == SettingsSubView.Main) &&
                _listsViewPanel.Visible == (target == SettingsSubView.Lists) &&
                _themeStudioPanel.Visible == (target == SettingsSubView.ThemeStudio))
            {
                return;
            }

            _subView = target;
            if (_wispTooltips != null) _wispTooltips.HideNow();

            bool lockRedraw = IsHandleCreated && _settingsHost.Visible && !_isPreviewMode;
            if (lockRedraw) SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                _settingsMainView.Visible = (target == SettingsSubView.Main);
                _listsViewPanel.Visible = (target == SettingsSubView.Lists);
                _themeStudioPanel.Visible = (target == SettingsSubView.ThemeStudio);
                _listsViewTitleLabel.Visible = (target != SettingsSubView.Main);
                _listsViewTitleLabel.Text = (target == SettingsSubView.ThemeStudio)
                    ? WispStrings.ThemeStudioTitle
                    : WispStrings.ListsCardTitle;
                _openListsFolderLink.Visible = (target == SettingsSubView.Lists);
                _resetThemeLink.Visible = (target == SettingsSubView.ThemeStudio);
            }
            finally
            {
                if (lockRedraw)
                {
                    SendMessage(Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
                }
            }
        }

        private Color GetCustomSlotColor(int slot)
        {
            switch (slot)
            {
                case 0: return _customPalette.Background;
                case 1: return _customPalette.Surface;
                case 2: return _customPalette.OfflineNeon;
                default: return _customPalette.OnlineNeon;
            }
        }

        private void SetCustomSlotColor(int slot, Color c)
        {
            switch (slot)
            {
                case 0: _customPalette.Background = c; break;
                case 1: _customPalette.Surface = c; break;
                case 2: _customPalette.OfflineNeon = c; break;
                default: _customPalette.OnlineNeon = c; break;
            }
        }

        private string GetCustomSlotName(int slot)
        {
            switch (slot)
            {
                case 0: return WispStrings.ThemeSlotBg;
                case 1: return WispStrings.ThemeSlotCards;
                case 2: return WispStrings.ThemeSlotOffNeon;
                default: return WispStrings.ThemeSlotOnNeon;
            }
        }

        private void SyncWheelToSelectedSlot()
        {
            int slot = _themeSlotStrip.SelectedSlot;
            Color c = GetCustomSlotColor(slot);
            float h, s, v;
            WispColorMath.RgbToHsv(c, out h, out s, out v);
            _suppressWheelEvents = true;
            try
            {
                _colorWheel.SetHsv(h, s, v);
                _brightnessBar.SetHsv(h, s, v);
            }
            finally
            {
                _suppressWheelEvents = false;
            }
            _colorHexLabel.Text = WispCustomPalette.ToHex(c) + "  \u00B7  " + GetCustomSlotName(slot);
        }

        private void SyncThemeStudioControls()
        {
            _themeSlotStrip.SetPalette(_customPalette);
            _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            SyncWheelToSelectedSlot();
        }

        private void OnColorWheelOrBarChanging(object sender, EventArgs e)
        {
            if (_suppressWheelEvents) return;
            float h = _colorWheel.Hue;
            float s = _colorWheel.Saturation;
            float v = _brightnessBar.Value;

            _suppressWheelEvents = true;
            try
            {
                _colorWheel.SetHsv(h, s, v);
                _brightnessBar.SetHsv(h, s, v);
            }
            finally
            {
                _suppressWheelEvents = false;
            }

            Color picked = WispColorMath.HsvToRgb(h, s, v);
            int slot = _themeSlotStrip.SelectedSlot;
            SetCustomSlotColor(slot, picked);
            _colorHexLabel.Text = WispCustomPalette.ToHex(picked) + "  \u00B7  " + GetCustomSlotName(slot);

            UiTheme.ApplyCustomPalette(_customPalette, true);
            _themeModeSwitch.SetInitialState(true);
            _themeSlotStrip.SetPalette(_customPalette);
            _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            ApplyThemeToControls(false);
        }

        private void CommitCustomTheme()
        {
            _settings.ThemeName = "custom";
            _settings.IsLightTheme = false;
            _settings.CustomBg = WispCustomPalette.ToHex(_customPalette.Background);
            _settings.CustomSurface = WispCustomPalette.ToHex(_customPalette.Surface);
            _settings.CustomOffNeon = WispCustomPalette.ToHex(_customPalette.OfflineNeon);
            _settings.CustomOnNeon = WispCustomPalette.ToHex(_customPalette.OnlineNeon);
            ZapretEngine.SaveSettings(_settings);

            bool prevIsLight = UiTheme.IsLight;
            UiTheme.ApplyCustomPalette(_customPalette, true);
            if (prevIsLight != UiTheme.IsLight && IsHandleCreated)
            {
                CloseChoiceDialog.ApplyDarkTitleBar(Handle);
            }
            RebuildWindowBorderTextures();
            ApplyThemeToControls(true);
            SyncThemeStudioControls();
            if (!_isPreviewMode)
            {
                UnlockAchievementAndNotify(WispAchievements.CustomTheme);
            }
        }

        private void ApplyCustomPreset(int presetIndex)
        {
            switch (presetIndex)
            {
                case 0: _customPalette = WispCustomPalette.PresetAbyss(); break;
                case 1: _customPalette = WispCustomPalette.PresetEmber(); break;
                case 2: _customPalette = WispCustomPalette.PresetQuartz(); break;
                default: _customPalette = WispCustomPalette.PresetCyber(); break;
            }
            _themeModeSwitch.SetInitialState(true);
            CommitCustomTheme();
        }

        private void ResetCustomTheme()
        {
            _customPalette = WispCustomPalette.CreateDefault();
            _themeModeSwitch.SetInitialState(true);
            CommitCustomTheme();
        }

        private void SaveCustomPresetToSlot(int slotIndex, string explicitName)
        {
            if (slotIndex < 0 || slotIndex > 3) return;
            if (_settings.SavedPresets == null) _settings.SavedPresets = new WispNamedPreset[4];
            string fallback = WispStrings.ThemeStudioPresetDefaultName(slotIndex + 1);
            WispNamedPreset item = new WispNamedPreset();
            item.Name = WispNamedPreset.SanitizeName(explicitName, fallback);
            item.Palette = _customPalette;
            _settings.SavedPresets[slotIndex] = item;
            ZapretEngine.SaveSettings(_settings);
            _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            if (!_isPreviewMode)
            {
                UnlockAchievementAndNotify(WispAchievements.CustomTheme);
            }
        }

        private void ApplySavedPresetSlot(int slotIndex)
        {
            if (_settings.SavedPresets == null || slotIndex < 0 || slotIndex > 3) return;
            WispNamedPreset item = _settings.SavedPresets[slotIndex];
            if (item == null) return;
            _customPalette = item.Palette;
            _themeModeSwitch.SetInitialState(true);
            CommitCustomTheme();
        }

        private void DeleteSavedPresetSlot(int slotIndex)
        {
            if (_settings.SavedPresets == null || slotIndex < 0 || slotIndex > 3) return;
            _settings.SavedPresets[slotIndex] = null;
            ZapretEngine.SaveSettings(_settings);
            _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            if (!_isPreviewMode)
            {
                UnlockAchievementAndNotify(WispAchievements.CustomTheme);
            }
        }

        private void ToggleDialHelpPopover()
        {
            WispSounds.PlayUiClick();
            if (_wispTooltips == null || _profileDial == null || _profileDial.IsDisposed) return;

            Rectangle badgeLocal = _profileDial.HelpBadgeBounds;
            Rectangle badgeScreen = _profileDial.RectangleToScreen(badgeLocal);
            TooltipContent content = new TooltipContent(WispStrings.TipDialTitle, WispStrings.TipDialBody, UiTheme.StateAccent);
            _wispTooltips.TogglePinnedForRect(badgeScreen, content);
            _profileDial.IsHelpActive = _wispTooltips.IsPinnedOpen;
        }

        private void DismissPinnedHelp()
        {
            if (_wispTooltips != null && _wispTooltips.IsPinnedOpen)
            {
                _wispTooltips.HideNow();
            }
            if (_profileDial != null && _profileDial.IsHelpActive)
            {
                _profileDial.IsHelpActive = false;
            }
        }

        private void InitializeTooltips()
        {
            if (_wispTooltips == null) return;

            _wispTooltips.Register(_discordLamp, delegate()
            {
                return BuildLampTooltip("Discord", _discordLamp.State, _discordLamp.LatencyMs);
            });

            _wispTooltips.Register(_youtubeLamp, delegate()
            {
                return BuildLampTooltip("YouTube", _youtubeLamp.State, _youtubeLamp.LatencyMs);
            });

            _wispTooltips.Register(_telegramLamp, delegate()
            {
                return BuildTelegramTooltip();
            });

            _wispTooltips.Register(_wardrobeStrip, delegate()
            {
                if (_wardrobeStrip.HoveredIndex < 0) return null;
                if (_wardrobeStrip.IsHoveredMystery)
                {
                    return new TooltipContent(WispStrings.MysteryHatTitle, WispStrings.MysteryHatBody, UiTheme.TextMuted);
                }
                GhostCosmeticId cid = _wardrobeStrip.HoveredCosmetic;
                bool unlocked = _progress.IsUnlocked(cid);
                string title;
                string body;
                WispStrings.CosmeticTooltip(cid, unlocked, _progress.TotalUsageSeconds, out title, out body);
                return new TooltipContent(title, body, unlocked ? UiTheme.StateAccent : UiTheme.TextMuted);
            });

            _wispTooltips.Register(_listsFileGrid, delegate()
            {
                ZapretListFile target = _listsFileGrid.HoveredItem ?? _currentListFile;
                if (target == null) return null;
                return BuildListSelectorTooltip(target);
            });

            _wispTooltips.Register(_listsWarningBanner, delegate()
            {
                return new TooltipContent(WispStrings.TipBannerTitle, WispStrings.TipBannerBody, UiTheme.Amber);
            });

            _wispTooltips.Register(_openListsFolderLink, delegate()
            {
                return new TooltipContent(WispStrings.TipFolderTitle, WispStrings.TipFolderBody, UiTheme.StateAccent);
            });

            _wispTooltips.Register(_customizeThemeBtn, delegate()
            {
                return new TooltipContent(WispStrings.ThemeStudioTitle, WispStrings.ThemeStudioCustomizeTip, UiTheme.StateAccent);
            });

            _wispTooltips.Register(_saveListBtn, delegate()
            {
                return new TooltipContent(WispStrings.TipSaveTitle, WispStrings.TipSaveBody, UiTheme.StateAccent);
            });

            _wispTooltips.Register(_savedPresetsStrip, delegate()
            {
                return new TooltipContent(WispStrings.TipSavedPresetsTitle, WispStrings.TipSavedPresetsBody, UiTheme.StateAccent);
            });

            _wispTooltips.Register(_checkUpdatesBtn, delegate()
            {
                return new TooltipContent(WispStrings.TipUpdatesBtnTitle, WispStrings.TipUpdatesBtnBody, UiTheme.StateAccent);
            });

            _wispTooltips.Register(_shortcutBtn, delegate()
            {
                return new TooltipContent(WispStrings.TipShortcutBtnTitle, WispStrings.TipShortcutBtnBody, UiTheme.StateAccent);
            });
        }

        private static TooltipContent BuildLampTooltip(string serviceName, ServiceLampState state, int latencyMs)
        {
            string title;
            string body;
            WispStrings.LampTooltip(
                serviceName,
                state == ServiceLampState.Online,
                state == ServiceLampState.Checking,
                state == ServiceLampState.Failed,
                latencyMs,
                out title,
                out body);

            Color accent = UiTheme.TextMuted;
            if (state == ServiceLampState.Online) accent = UiTheme.IsLight ? Color.FromArgb(14, 168, 122) : UiTheme.OnlineMint;
            else if (state == ServiceLampState.Checking) accent = UiTheme.StateAccent;
            else if (state == ServiceLampState.Failed) accent = UiTheme.OfflineRose;

            return new TooltipContent(title, body, accent);
        }

        private TooltipContent BuildTelegramTooltip()
        {
            string title;
            string body;
            bool isOnline = _telegramLamp.State == ServiceLampState.Online;
            bool isChecking = _telegramLamp.State == ServiceLampState.Checking;
            bool isFailed = _telegramLamp.State == ServiceLampState.Failed;
            WispStrings.TelegramLampTooltip(
                isOnline,
                isChecking,
                isFailed,
                _telegramLamp.LatencyMs,
                _tgProxy.BoundPort,
                _tgProxy.IsRunning,
                out title,
                out body);

            Color accent = UiTheme.TextMuted;
            if (isOnline && _tgProxy.IsRunning) accent = UiTheme.OnlineMint;
            else if (isFailed) accent = UiTheme.OfflineRose;
            else if (isChecking) accent = UiTheme.Amber;
            return new TooltipContent(title, body, accent);
        }

        private static TooltipContent BuildListSelectorTooltip(ZapretListFile file)
        {
            string fileName = (file != null) ? file.FileName : null;
            string display = (file != null) ? file.DisplayName : null;
            string title;
            string body;
            WispStrings.ListSelectorTooltip(fileName, display, out title, out body);

            Color accent = UiTheme.StateAccent;
            if (!string.IsNullOrEmpty(fileName))
            {
                string lower = fileName.ToLowerInvariant();
                if (lower == "list-exclude-user.txt" || lower == "ipset-exclude-user.txt") accent = UiTheme.Amber;
                else if (lower == "list-exclude.txt" || lower == "ipset-exclude.txt") accent = UiTheme.TextMuted;
            }
            return new TooltipContent(title, body, accent);
        }

        private void OnLampClicked(object sender, EventArgs e)
        {
            DismissPinnedHelp();
            if (_isBypassActive && !_isTransitioning)
            {
                RunConnectivityProbes(false);
            }
        }

        private void OnTelegramLampMouseUp(object sender, MouseEventArgs e)
        {
            DismissPinnedHelp();
            if (e.Button == MouseButtons.Right)
            {
                CopyTelegramProxyLink();
            }
            else if (e.Button == MouseButtons.Left)
            {
                ToggleTelegramProxy();
            }
        }

        private void ToggleTelegramProxy()
        {
            DismissPinnedHelp();
            if (_wispTooltips != null) _wispTooltips.HideNow();

            if (_tgProxy.IsRunning)
            {
                WispSounds.PlayPowerOff();
                ++_tgProbeGeneration;
                _tgProxy.Stop();
                _telegramLamp.State = ServiceLampState.Idle;
                _telegramLamp.LatencyMs = 0;
                UpdateTelegramTrayMenu();
                return;
            }

            WispSounds.PlayPowerOn();
            _tgHintShown = true;
            if (_tgProxy.Start(_settings.TgProxySecret))
            {
                _telegramLamp.State = ServiceLampState.Checking;
                _telegramLamp.LatencyMs = 0;
                UpdateTelegramTrayMenu();
                OpenTelegramProxyLink();
                RunTelegramProbe();
                UnlockAchievementAndNotify(WispAchievements.FirstTelegram);
            }
            else
            {
                _telegramLamp.State = ServiceLampState.Failed;
                _telegramLamp.LatencyMs = 0;
                UpdateTelegramTrayMenu();
            }
        }

        private void RunTelegramProbe()
        {
            int tGen = ++_tgProbeGeneration;
            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                ServiceProbeResult tRes = _tgProxy.ProbeTelegram(4000);
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (tGen != _tgProbeGeneration || !_tgProxy.IsRunning) return;
                        _telegramLamp.State = tRes.IsReachable ? ServiceLampState.Online : ServiceLampState.Failed;
                        _telegramLamp.LatencyMs = tRes.LatencyMs;
                    });
                }
            });
        }

        private void UpdateTelegramTrayMenu()
        {
            if (_trayTelegramItem != null)
            {
                _trayTelegramItem.Text = _tgProxy.IsRunning ? WispStrings.TrayTgDisable : WispStrings.TrayTgEnable;
            }
        }

        private void OpenTelegramProxyLink()
        {
            string link = _tgProxy.ProxyLink;
            if (!TgWsProxyServer.IsSafeTgProxyLink(link)) return;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(link);
                psi.UseShellExecute = true;
                Process.Start(psi);
            }
            catch
            {
                CopyTelegramProxyLink();
            }
        }

        private void CopyTelegramProxyLink()
        {
            string link = _tgProxy.IsRunning
                ? _tgProxy.ProxyLink
                : string.Format("tg://proxy?server=127.0.0.1&port=1443&secret=dd{0}", _settings.TgProxySecret);
            if (!TgWsProxyServer.IsSafeTgProxyLink(link)) return;
            try
            {
                WispSounds.PlayUiClick();
                Clipboard.SetText(link);
                _statusCaptionLabel.Text = WispStrings.TgProxyLinkCopied;
                _statusCaptionLabel.ForeColor = UiTheme.StatusOnlineText;
            }
            catch
            {
            }
        }

        private void RunConnectivityProbes(bool initialDelay)
        {
            int gen = ++_probeGeneration;
            _discordLamp.State = ServiceLampState.Checking;
            _discordLamp.LatencyMs = 0;
            _youtubeLamp.State = ServiceLampState.Checking;
            _youtubeLamp.LatencyMs = 0;

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                if (initialDelay)
                {
                    Thread.Sleep(550);
                }
                if (IsDisposed || !IsHandleCreated) return;

                ThreadPool.QueueUserWorkItem(delegate(object s1)
                {
                    ServiceProbeResult dRes = ZapretEngine.ProbeDiscord(4000);
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (gen != _probeGeneration || !_isBypassActive) return;
                            _discordLamp.State = dRes.IsReachable ? ServiceLampState.Online : ServiceLampState.Failed;
                            _discordLamp.LatencyMs = dRes.LatencyMs;
                            CheckGrandLineAchievement();
                        });
                    }
                });

                ThreadPool.QueueUserWorkItem(delegate(object s2)
                {
                    ServiceProbeResult yRes = ZapretEngine.ProbeYouTube(4000);
                    if (!IsDisposed && IsHandleCreated)
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (gen != _probeGeneration || !_isBypassActive) return;
                            _youtubeLamp.State = yRes.IsReachable ? ServiceLampState.Online : ServiceLampState.Failed;
                            _youtubeLamp.LatencyMs = yRes.LatencyMs;
                            CheckGrandLineAchievement();
                        });
                    }
                });
            });
        }

        private void CheckGrandLineAchievement()
        {
            if (!_isPreviewMode && _isBypassActive &&
                _discordLamp.State == ServiceLampState.Online &&
                _youtubeLamp.State == ServiceLampState.Online)
            {
                UnlockAchievementAndNotify(WispAchievements.GrandLine);
            }
        }

        private void ResetConnectivityLamps()
        {
            ++_probeGeneration;
            _discordLamp.State = ServiceLampState.Idle;
            _discordLamp.LatencyMs = 0;
            _youtubeLamp.State = ServiceLampState.Idle;
            _youtubeLamp.LatencyMs = 0;
        }

        private void LoadListsCatalog()
        {
            _listFiles = _engine.GetListFiles();
            _listsFileGrid.SetItems(_listFiles);
            _listsEntryCard.Invalidate();
            if (_listFiles.Count == 0)
            {
                _listEditorBox.Text = string.Empty;
                _listEditorBox.Enabled = false;
                _saveListBtn.Enabled = false;
                _listStatusLabel.Text = WispStrings.ListsNoneFound;
            }
        }

        private void OnListsSelectorSelectedIndexChanged(object sender, EventArgs e)
        {
            ZapretListFile selected = _listsFileGrid.SelectedItem;
            if (selected == null) return;

            _currentListFile = selected;
            _suppressListChange = true;
            try
            {
                string content = _engine.ReadListFile(selected.FullPath);
                _listEditorBox.Text = content;
                _listDirty = false;
                UpdateListStatusCount(content, false, false);
            }
            catch (Exception ex)
            {
                _listEditorBox.Text = string.Empty;
                _listStatusLabel.Text = WispStrings.ListsReadErrorPrefix + ex.Message;
                _listStatusLabel.ForeColor = UiTheme.OfflineCoral;
            }
            finally
            {
                _suppressListChange = false;
            }
        }

        private void OnListEditorTextChanged(object sender, EventArgs e)
        {
            if (_suppressListChange) return;
            _listDirty = true;
            UpdateListStatusCount(_listEditorBox.Text, true, false);
        }

        private void UpdateListStatusCount(string text, bool dirty, bool justSaved)
        {
            if (justSaved)
            {
                _listStatusLabel.Text = WispStrings.ListsSaved;
                _listStatusLabel.ForeColor = UiTheme.StatusOnlineText;
                return;
            }

            if (dirty)
            {
                _listStatusLabel.Text = WispStrings.ListsUnsaved;
                _listStatusLabel.ForeColor = UiTheme.Amber;
                return;
            }

            int lines = 0;
            if (!string.IsNullOrEmpty(text))
            {
                string[] split = text.Split(new char[] { '\n' });
                for (int i = 0; i < split.Length; i++)
                {
                    if (split[i].Trim().Length > 0) lines++;
                }
            }
            _listStatusLabel.Text = WispStrings.ListsLinesCount(lines);
            _listStatusLabel.ForeColor = UiTheme.TextMuted;
        }

        private void OnSaveListButtonClick(object sender, EventArgs e)
        {
            if (_currentListFile == null) return;
            try
            {
                _engine.WriteListFile(_currentListFile.FullPath, _listEditorBox.Text);
                _listDirty = false;
                UpdateListStatusCount(_listEditorBox.Text, false, true);

                if (_isBypassActive && !_isTransitioning)
                {
                    LaunchProfileProcess();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    WispStrings.ListsSaveErrorPrefix + ex.Message,
                    "WISP",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void ApplyAppLanguage(bool isEnglish)
        {
            _settings.IsEnglish = isEnglish;
            ZapretEngine.SaveSettings(_settings);
            WispStrings.SetLanguage(isEnglish);
            ApplyLanguageToControls();
        }

        private void ApplyLanguageToControls()
        {
            _themeTitleLabel.Text = WispStrings.PrefsTheme;
            _themeModeSwitch.SetLabels(WispStrings.ThemeDark, WispStrings.ThemeCustom);
            _langTitleLabel.Text = WispStrings.PrefsLanguage;
            _langSwitch.SetLabels(WispStrings.LangRu, WispStrings.LangEn);
            _settingsVersionLabel.Text = WispStrings.SettingsVersionText(WispUpdater.AppVersion, _cachedZapretVersion);

            _listsViewTitleLabel.Text = (_subView == SettingsSubView.ThemeStudio)
                ? WispStrings.ThemeStudioTitle
                : WispStrings.ListsCardTitle;
            _openListsFolderLink.Text = WispStrings.ListsFolderLink;
            _resetThemeLink.Text = WispStrings.ThemeStudioReset;
            _presetsTitleLabel.Text = WispStrings.ThemeStudioPresetsLabel;
            _savedPresetsTitleLabel.Text = WispStrings.ThemeStudioSavedPresetsLabel;
            _shortcutBtn.Invalidate();
            _checkUpdatesBtn.Invalidate();
            if (_presetBtns != null && _presetBtns.Length == 4)
            {
                _presetBtns[0].Text = WispStrings.PresetAbyss;
                _presetBtns[1].Text = WispStrings.PresetEmber;
                _presetBtns[2].Text = WispStrings.PresetQuartz;
                _presetBtns[3].Text = WispStrings.PresetCyber;
            }
            _listsWarningBanner.NoticeText = WispStrings.ListsWarningBanner;
            _saveListBtn.Text = WispStrings.ListsSaveButton;
            SyncThemeStudioControls();

            ZapretEngine.RefreshListDisplayNames(_listFiles);
            _listsFileGrid.RefreshDisplayText();
            if (_listFiles.Count == 0)
            {
                _listStatusLabel.Text = WispStrings.ListsNoneFound;
            }
            else if (!_listDirty)
            {
                UpdateListStatusCount(_listEditorBox.Text, false, false);
            }
            else
            {
                UpdateListStatusCount(_listEditorBox.Text, true, false);
            }

            if (_trayOpenItem != null) _trayOpenItem.Text = WispStrings.TrayOpen;
            if (_trayToggleItem != null) _trayToggleItem.Text = _isBypassActive ? WispStrings.TrayDisable : WispStrings.TrayEnable;
            if (_trayProfileMenu != null) _trayProfileMenu.Text = WispStrings.TrayProfile;
            UpdateTelegramTrayMenu();
            if (_trayExitItem != null) _trayExitItem.Text = WispStrings.TrayExit;
            RebuildTrayProfileSubmenu();

            ZapretProfile prof = GetSelectedProfile();
            string profName = prof != null ? prof.DisplayName : "ALT";
            int trayMode = (_visualState == PillVisualState.Online) ? 2 : (_visualState == PillVisualState.Connecting ? 1 : 0);
            UpdateTrayStatusIcon(trayMode, profName);

            _profileDial.Invalidate();
            _wardrobeHeaderBar.Invalidate();
            _wardrobeStrip.Invalidate();
            _listsEntryCard.Invalidate();
            _listsFileGrid.Invalidate();
            UpdateProfileLabels();
            UpdateStatusCaptionColors();
        }

        private void ApplyAppTheme(bool isLight, bool animateCrossfade)
        {
            ApplyAppTheme(WispThemeId.Classic, animateCrossfade);
        }

        private void ApplyAppTheme(WispThemeId theme, bool animateCrossfade)
        {
            bool prevIsLight = UiTheme.IsLight;
            _settings.ThemeName = UiTheme.ToThemeName(theme);
            _settings.IsLightTheme = false;
            ZapretEngine.SaveSettings(_settings);

            bool lockRedraw = IsHandleCreated && !_isPreviewMode;
            if (lockRedraw) SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            try
            {
                if (theme == WispThemeId.Custom)
                {
                    UiTheme.ApplyCustomPalette(_customPalette, true);
                }
                else
                {
                    UiTheme.ApplyTheme(WispThemeId.Classic);
                }
                if (prevIsLight != UiTheme.IsLight && IsHandleCreated)
                {
                    CloseChoiceDialog.ApplyDarkTitleBar(Handle);
                }
                RebuildWindowBorderTextures();
                ApplyThemeToControls(prevIsLight != UiTheme.IsLight);
            }
            finally
            {
                if (lockRedraw)
                {
                    SendMessage(Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                    RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
                }
            }
            UpdateAnimationTimerState();
        }

        private void ApplyThemeToControls()
        {
            ApplyThemeToControls(true);
        }

        private void ApplyThemeToControls(bool refreshNativeScrollbars)
        {
            BackColor = UiTheme.Background;
            ForeColor = UiTheme.TextPrimary;

            _frontHost.BackColor = UiTheme.Background;
            _settingsHost.BackColor = UiTheme.Background;

            _footerCreditsLabel.ForeColor = UiTheme.TextWhisper;
            _footerCreditsLabel.LinkColor = UiTheme.LinkIdle;
            _footerCreditsLabel.ActiveLinkColor = UiTheme.StateAccent;
            _footerCreditsLabel.VisitedLinkColor = UiTheme.LinkIdle;

            _themeTitleLabel.ForeColor = UiTheme.TextPrimary;
            _langTitleLabel.ForeColor = UiTheme.TextPrimary;
            _listsViewTitleLabel.ForeColor = UiTheme.TextPrimary;
            _settingsVersionLabel.ForeColor = UiTheme.TextWhisper;
            _colorHexLabel.ForeColor = UiTheme.TextSecondary;
            _presetsTitleLabel.ForeColor = UiTheme.TextMuted;
            _savedPresetsTitleLabel.ForeColor = UiTheme.TextMuted;
            _shortcutBtn.Invalidate();
            _checkUpdatesBtn.Invalidate();
            _prefsCard.Invalidate(true);
            _wardrobeHeaderBar.Invalidate();
            _wardrobeStrip.Invalidate();
            _listsEntryCard.Invalidate();
            _listsFullCard.Invalidate(true);
            _themeStudioCard.Invalidate(true);

            _openListsFolderLink.LinkColor = UiTheme.LinkIdle;
            _openListsFolderLink.ActiveLinkColor = UiTheme.StateAccent;
            _openListsFolderLink.VisitedLinkColor = UiTheme.LinkIdle;

            _resetThemeLink.LinkColor = UiTheme.LinkIdle;
            _resetThemeLink.ActiveLinkColor = UiTheme.StateAccent;
            _resetThemeLink.VisitedLinkColor = UiTheme.LinkIdle;

            _listEditorOuter.BackColor = UiTheme.InputBorder;
            _listEditorInner.BackColor = UiTheme.InputBg;
            _listEditorBox.BackColor = UiTheme.InputBg;
            _listEditorBox.ForeColor = UiTheme.TextPrimary;

            if (refreshNativeScrollbars)
            {
                try
                {
                    string uxTheme = UiTheme.IsLight ? "Explorer" : "DarkMode_Explorer";
                    if (_listEditorBox.IsHandleCreated) SetWindowTheme(_listEditorBox.Handle, uxTheme, null);
                }
                catch
                {
                }
            }

            UpdateProfileLabels();
            UpdateStatusCaptionColors();
            if (!_listDirty) UpdateListStatusCount(_listEditorBox.Text, false, false);
            else _listStatusLabel.ForeColor = UiTheme.Amber;

            if (_trayMenu != null)
            {
                _trayMenu.Renderer = new DarkTrayMenuRenderer();
                _trayMenu.Invalidate(true);
            }

            Invalidate(true);
        }

        private static void EnsureHandlesRecursive(Control root)
        {
            if (root == null) return;
            if (!root.IsHandleCreated)
            {
                IntPtr unused = root.Handle;
                if (unused == IntPtr.Zero) return;
            }
            for (int i = 0; i < root.Controls.Count; i++)
            {
                EnsureHandlesRecursive(root.Controls[i]);
            }
        }

        private static void CaptureHostBitmap(ThemeHostPanel host, Bitmap target)
        {
            bool wasVisible = host.Visible;
            Point origLoc = host.Location;
            if (!wasVisible)
            {
                host.Location = new Point(-2000, origLoc.Y);
                host.Visible = true;
            }
            EnsureHandlesRecursive(host);
            host.PerformLayout();
            host.DrawToBitmap(target, new Rectangle(0, 0, host.Width, host.Height));
            if (!wasVisible)
            {
                host.Visible = false;
                host.Location = origLoc;
            }
        }

        private void StartCardFlip(bool toSettings)
        {
            DismissPinnedHelp();
            if (toSettings && _subView != SettingsSubView.Main)
            {
                SetSettingsSubView(SettingsSubView.Main);
            }

            _isFlipping = true;
            _flipToSettings = toSettings;
            _flipProgress = 0f;

            if (_flipFrontBmp != null) { _flipFrontBmp.Dispose(); _flipFrontBmp = null; }
            if (_flipBackBmp != null) { _flipBackBmp.Dispose(); _flipBackBmp = null; }

            _flipFrontBmp = new Bitmap(_frontHost.Width, _frontHost.Height, PixelFormat.Format32bppPArgb);
            _flipBackBmp = new Bitmap(_settingsHost.Width, _settingsHost.Height, PixelFormat.Format32bppPArgb);

            CaptureHostBitmap(_frontHost, _flipFrontBmp);
            CaptureHostBitmap(_settingsHost, _flipBackBmp);

            _frontHost.Visible = false;
            _settingsHost.Visible = false;
            _flipWatch.Reset();
            _flipWatch.Start();
            UpdateAnimationTimerState();
            _animWatch.Restart();
            Invalidate(false);
            if (!_isPreviewMode) Update();
        }

        private void FinishCardFlip()
        {
            _isFlipping = false;
            _isInSettings = _flipToSettings;
            _flipProgress = 0f;
            _flipWatch.Stop();

            if (_flipFrontBmp != null) { _flipFrontBmp.Dispose(); _flipFrontBmp = null; }
            if (_flipBackBmp != null) { _flipBackBmp.Dispose(); _flipBackBmp = null; }

            _frontHost.Visible = !_isInSettings;
            _settingsHost.Visible = _isInSettings;
            UpdateAnimationTimerState();
            Invalidate(true);
        }

        private void AttachDragHandlers(Control ctrl)
        {
            if (ctrl == null) return;
            ctrl.MouseDown += OnDragMouseDown;
            ctrl.MouseMove += OnDragMouseMove;
            ctrl.MouseUp += OnDragMouseUp;
        }

        private void OnDragMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && !_isFlipping)
            {
                DismissPinnedHelp();
                Control src = sender as Control;
                _isCustomDragging = true;
                _dragStartScreen = Cursor.Position;
                _dragStartFormLoc = Location;
                _dragCaptureControl = src ?? this;
                _dragCaptureControl.Capture = true;
            }
        }

        private void OnDragMouseMove(object sender, MouseEventArgs e)
        {
            if (!_isCustomDragging) return;
            if ((Control.MouseButtons & MouseButtons.Left) == 0)
            {
                EndCustomDrag();
                return;
            }
            Point cur = Cursor.Position;
            int nx = _dragStartFormLoc.X + (cur.X - _dragStartScreen.X);
            int ny = _dragStartFormLoc.Y + (cur.Y - _dragStartScreen.Y);
            if (nx != Left || ny != Top)
            {
                SetWindowPos(Handle, IntPtr.Zero, nx, ny, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
        }

        private void OnDragMouseUp(object sender, MouseEventArgs e)
        {
            if (_isCustomDragging)
            {
                EndCustomDrag();
            }
        }

        private void EndCustomDrag()
        {
            _isCustomDragging = false;
            if (_dragCaptureControl != null)
            {
                try { _dragCaptureControl.Capture = false; } catch { }
                _dragCaptureControl = null;
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            OnDragMouseDown(this, e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            OnDragMouseMove(this, e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            OnDragMouseUp(this, e);
        }

        private void OnFrontHostPaint(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float s = UiScale.Factor;
            WispGhostVector.DrawGhost(
                g,
                20f * s,
                13f * s,
                18f * s,
                Color.White,
                Color.FromArgb(16, 16, 20),
                true,
                1.0f);

            WispBrandMark.DrawWordmark(g, 44f * s, 18.0f * s, 8.0f * s, UiTheme.TextPrimary, UiTheme.StateAccent);
        }

        private void DrawConicWindowRim(Graphics g, GraphicsPath borderPath, TextureBrush cachedBrush, Pen softCachedPen, Pen crispCachedPen, Bitmap tex, float weight)
        {
            if (tex == null || weight <= 0.02f) return;

            float w = ClientSize.Width;
            float h = ClientSize.Height;
            float diag = (float)Math.Sqrt(w * w + h * h) + 8f;
            float scale = diag / tex.Width;

            _borderMatrix.Reset();
            _borderMatrix.Translate(w * 0.5f, h * 0.5f);
            _borderMatrix.Rotate(_borderAngleDeg);
            _borderMatrix.Scale(scale, scale);
            _borderMatrix.Translate(-tex.Width * 0.5f, -tex.Height * 0.5f);

            if (weight >= 0.98f && cachedBrush != null && softCachedPen != null && crispCachedPen != null)
            {
                cachedBrush.Transform = _borderMatrix;
                softCachedPen.Brush = cachedBrush;
                crispCachedPen.Brush = cachedBrush;
                g.DrawPath(softCachedPen, borderPath);
                g.DrawPath(crispCachedPen, borderPath);
                return;
            }

            if (_borderIa == null) _borderIa = new ImageAttributes();
            if (_borderCm == null) _borderCm = new ColorMatrix();
            _borderCm.Matrix33 = weight;
            _borderIa.SetColorMatrix(_borderCm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);

            using (TextureBrush tb = new TextureBrush(tex, new RectangleF(0f, 0f, tex.Width, tex.Height), _borderIa))
            {
                float s = UiScale.Factor;
                tb.WrapMode = WrapMode.Clamp;
                tb.Transform = _borderMatrix;
                using (Pen softPen = new Pen(tb, 4.0f * s))
                {
                    softPen.LineJoin = LineJoin.Round;
                    g.DrawPath(softPen, borderPath);
                }
                using (Pen crispPen = new Pen(tb, 1.4f * s))
                {
                    crispPen.LineJoin = LineJoin.Round;
                    g.DrawPath(crispPen, borderPath);
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_isFlipping)
            {
                return;
            }
            base.OnPaintBackground(e);
        }

        private void PaintCardFlipFrame(Graphics g)
        {
            float u = GraphicsHelper.Clamp01(_flipProgress);
            float ease = 0.5f - 0.5f * (float)Math.Cos(Math.PI * u);

            double theta = ease * Math.PI;
            bool showFirstHalf = ease < 0.5f;
            Bitmap face = showFirstHalf
                ? (_flipToSettings ? _flipFrontBmp : _flipBackBmp)
                : (_flipToSettings ? _flipBackBmp : _flipFrontBmp);

            int cw = ClientSize.Width;
            int ch = ClientSize.Height;

            if (face == null)
            {
                if (_flipBgBrush != null)
                {
                    g.FillRectangle(_flipBgBrush, 0, 0, cw, ch);
                }
                else
                {
                    using (SolidBrush bg = new SolidBrush(UiTheme.Background))
                    {
                        g.FillRectangle(bg, 0, 0, cw, ch);
                    }
                }
                return;
            }

            float cosA = (float)Math.Abs(Math.Cos(theta));
            float sinA = (float)Math.Sin(theta);
            int projW = Math.Max(3, (int)Math.Round(face.Width * cosA));
            int projH = Math.Max(40, (int)Math.Round(face.Height * (1f - 0.055f * sinA)));
            int cardX = (cw - projW) / 2;
            int cardY = (ch - projH) / 2;
            Rectangle destRect = new Rectangle(cardX, cardY, projW, projH);

            Brush bgBrush = _flipBgBrush;
            SolidBrush tempBgBrush = null;
            if (bgBrush == null)
            {
                tempBgBrush = new SolidBrush(UiTheme.Background);
                bgBrush = tempBgBrush;
            }
            try
            {
                if (cardY > 0) g.FillRectangle(bgBrush, 0, 0, cw, cardY);
                int botY = cardY + projH;
                if (botY < ch) g.FillRectangle(bgBrush, 0, botY, cw, ch - botY);
                if (cardX > 0) g.FillRectangle(bgBrush, 0, cardY, cardX, projH);
                int rightX = cardX + projW;
                if (rightX < cw) g.FillRectangle(bgBrush, rightX, cardY, cw - rightX, projH);
            }
            finally
            {
                if (tempBgBrush != null) tempBgBrush.Dispose();
            }

            g.CompositingMode = CompositingMode.SourceCopy;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(face, destRect);
            g.CompositingMode = CompositingMode.SourceOver;

            int maxShade = (int)Math.Round(sinA * (UiTheme.IsLight ? 58f : 92f));
            if (maxShade > 3 && projW > 8 && projH > 8)
            {
                int shadeW = Math.Max(4, projW / 2);
                Rectangle shadeRect = showFirstHalf
                    ? new Rectangle(cardX + projW - shadeW, cardY + 3, shadeW, projH - 6)
                    : new Rectangle(cardX, cardY + 3, shadeW, projH - 6);
                Color cLeft = showFirstHalf ? Color.FromArgb(0, 0, 0, 0) : Color.FromArgb(maxShade, 0, 0, 0);
                Color cRight = showFirstHalf ? Color.FromArgb(maxShade, 0, 0, 0) : Color.FromArgb(0, 0, 0, 0);
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new Point(shadeRect.Left - 1, shadeRect.Top),
                    new Point(shadeRect.Right + 1, shadeRect.Top),
                    cLeft,
                    cRight))
                {
                    g.FillRectangle(lgb, shadeRect);
                }
            }

            int specAlpha = (int)Math.Round(sinA * (UiTheme.IsLight ? 24f : 18f));
            if (specAlpha > 2 && projW > 8 && projH > 20)
            {
                float sx = showFirstHalf ? (cardX + 2f) : (cardX + projW - 2f);
                using (Pen specPen = new Pen(Color.FromArgb(specAlpha, 255, 255, 255), 2.0f))
                {
                    g.DrawLine(specPen, sx, cardY + 8f, sx, cardY + projH - 8f);
                }
            }

            float cornerR = Math.Min(10f, projW * 0.45f);
            RectangleF cardRectF = new RectangleF(cardX, cardY, projW, projH);
            using (GraphicsPath cardPath = GraphicsHelper.CreateRoundedRect(cardRectF, cornerR))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int rimAlpha = (int)Math.Round(42f + sinA * 82f);
                using (Pen rimPen = new Pen(Color.FromArgb(rimAlpha, UiTheme.StateAccent), 1.15f))
                {
                    g.DrawPath(rimPen, cardPath);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            if (_isFlipping)
            {
                PaintCardFlipFrame(g);
                return;
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (_windowBorderPath != null)
            {
                if (_winBaseBorderPen != null)
                {
                    g.DrawPath(_winBaseBorderPen, _windowBorderPath);
                }

                float baseWeight = 1.0f - _borderConnBlend;
                if (baseWeight > 0.02f)
                {
                    DrawConicWindowRim(g, _windowBorderPath, _winBrushOffline, _winSoftOfflinePen, _winCrispOfflinePen, _winTexOffline, baseWeight * (1.0f - _borderOnlineBlend));
                    DrawConicWindowRim(g, _windowBorderPath, _winBrushOnline, _winSoftOnlinePen, _winCrispOnlinePen, _winTexOnline, baseWeight * _borderOnlineBlend);
                }
                if (_borderConnBlend > 0.02f)
                {
                    DrawConicWindowRim(g, _windowBorderPath, _winBrushConnecting, _winSoftConnPen, _winCrispConnPen, _winTexConnecting, _borderConnBlend);
                }
            }
        }

        private void InitializeTray()
        {
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Renderer = new DarkTrayMenuRenderer();
            _trayMenu.ShowImageMargin = true;

            _trayOpenItem = new ToolStripMenuItem(WispStrings.TrayOpen);
            _trayOpenItem.Font = new Font(_trayMenu.Font, FontStyle.Bold);
            _trayOpenItem.Click += delegate(object sender, EventArgs e)
            {
                RestoreFromTray();
            };

            _trayToggleItem = new ToolStripMenuItem(WispStrings.TrayEnable);
            _trayToggleItem.Click += delegate(object sender, EventArgs e)
            {
                ToggleBypass();
            };

            _trayProfileMenu = new ToolStripMenuItem(WispStrings.TrayProfile);
            RebuildTrayProfileSubmenu();

            _trayTelegramItem = new ToolStripMenuItem(WispStrings.TrayTgEnable);
            _trayTelegramItem.Click += delegate(object sender, EventArgs e)
            {
                ToggleTelegramProxy();
            };

            _trayExitItem = new ToolStripMenuItem(WispStrings.TrayExit);
            _trayExitItem.Click += delegate(object sender, EventArgs e)
            {
                ExitCompletely();
            };

            _trayMenu.Items.Add(_trayOpenItem);
            _trayMenu.Items.Add(_trayToggleItem);
            _trayMenu.Items.Add(_trayProfileMenu);
            _trayMenu.Items.Add(_trayTelegramItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_trayExitItem);

            _trayIcon = new NotifyIcon();
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.MouseClick += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
            _trayIcon.DoubleClick += delegate(object sender, EventArgs e)
            {
                RestoreFromTray();
            };
        }

        private void RebuildTrayProfileSubmenu()
        {
            if (_trayProfileMenu == null) return;
            _trayProfileMenu.DropDownItems.Clear();

            List<ZapretProfile> profiles = _engine.Profiles;
            for (int i = 0; i < profiles.Count; i++)
            {
                ZapretProfile prof = profiles[i];
                int idxPos = i;
                string itemText = prof.DisplayName;
                ToolStripMenuItem item = new ToolStripMenuItem(itemText);
                item.Tag = prof.Index;
                item.Click += delegate(object sender, EventArgs e)
                {
                    SelectProfileFromTray(idxPos);
                };
                _trayProfileMenu.DropDownItems.Add(item);
            }
        }

        private void SyncInitialProfile()
        {
            List<ZapretProfile> profiles = _engine.Profiles;
            if (profiles.Count == 0)
            {
                _profileDial.SetProfiles(profiles, 0);
                _profileDial.Enabled = false;
                _toggleButton.Enabled = false;
                return;
            }

            int initialPos = 0;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i].Index == _settings.SelectedProfile)
                {
                    initialPos = i;
                    break;
                }
            }

            _profileDial.SetProfiles(profiles, initialPos);
            if (initialPos >= 0 && initialPos < profiles.Count)
            {
                _lastCommittedProfileIndex = profiles[initialPos].Index;
            }
            UpdateProfileLabels();
        }

        private ZapretProfile GetSelectedProfile()
        {
            List<ZapretProfile> profiles = _engine.Profiles;
            if (profiles.Count == 0) return null;

            int idx = _profileDial.SelectedIndex;
            if (idx < 0) idx = 0;
            if (idx >= profiles.Count) idx = profiles.Count - 1;
            return profiles[idx];
        }

        private void UpdateProfileLabels()
        {
            ZapretProfile prof = GetSelectedProfile();
            if (prof == null) return;

            _profileDial.Invalidate();

            if (_trayProfileMenu != null)
            {
                for (int i = 0; i < _trayProfileMenu.DropDownItems.Count; i++)
                {
                    ToolStripMenuItem item = _trayProfileMenu.DropDownItems[i] as ToolStripMenuItem;
                    if (item != null && item.Tag is int)
                    {
                        item.Checked = ((int)item.Tag == prof.Index);
                    }
                }
            }

            if (!_isTransitioning && string.IsNullOrEmpty(_errorCaption) && _isBypassActive)
            {
                _statusCaptionLabel.Text = WispStrings.StatusBypassActive(prof.DisplayName);
            }
        }

        private void OnDialValueChanged(object sender, EventArgs e)
        {
            _errorCaption = null;
            UpdateProfileLabels();

            ZapretProfile prof = GetSelectedProfile();
            if (prof != null)
            {
                _settings.SelectedProfile = prof.Index;
                ZapretEngine.SaveSettings(_settings);
            }
        }

        private void OnDialValueCommitted(object sender, EventArgs e)
        {
            ZapretProfile selected = GetSelectedProfile();
            if (!_isPreviewMode && selected != null && selected.Index != _lastCommittedProfileIndex)
            {
                _lastCommittedProfileIndex = selected.Index;
                _dialSwitchCount++;
                if (_dialSwitchCount >= 3)
                {
                    UnlockAchievementAndNotify(WispAchievements.DialExplorer);
                }
            }
            if (_isBypassActive && !_isTransitioning)
            {
                if (selected != null && (_engine.ActiveProfile == null || selected.Index != _engine.ActiveProfile.Index))
                {
                    LaunchProfileProcess();
                }
            }
        }

        private void SelectProfileFromTray(int listIndex)
        {
            if (_isTransitioning) return;
            _profileDial.SetInitialIndex(listIndex);
            OnDialValueChanged(this, EventArgs.Empty);
            OnDialValueCommitted(this, EventArgs.Empty);
        }

        private void OnToggleButtonClick(object sender, EventArgs e)
        {
            DismissPinnedHelp();
            ToggleBypass();
        }

        private void ToggleBypass()
        {
            if (_isTransitioning || _isFlipping) return;

            if (_isBypassActive)
            {
                WispSounds.PlayPowerOff();
                StopBypass(null);
            }
            else
            {
                WispSounds.PlayPowerOn();
                StartWithUpdateCheck();
            }
        }

        private void StartWithUpdateCheck()
        {
            ZapretProfile prof = GetSelectedProfile();
            if (prof == null) return;

            if (_engine.IsZapretServiceRunning())
            {
                MessageBox.Show(
                    this,
                    WispStrings.ServiceAlreadyRunning,
                    "WISP",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _errorCaption = null;
            _isTransitioning = true;
            _visualState = PillVisualState.Connecting;
            _toggleButton.State = PillVisualState.Connecting;
            _statusCaptionLabel.Text = WispStrings.CheckingUpdates;
            _statusCaptionLabel.ForeColor = UiTheme.StatusConnectingText;
            UpdateTrayStatusIcon(1, prof.DisplayName);

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                MultiUpdateReport upd = null;
                if (_startupUpdateResult != null && (DateTime.UtcNow - _startupUpdateResult.CheckedUtc).TotalSeconds < 60.0)
                {
                    upd = _startupUpdateResult;
                }
                else
                {
                    upd = WispUpdater.CheckAllUpdates(_engine, _settings, 2800);
                }

                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (_checkUpdatesBtn != null && upd != null)
                        {
                            _checkUpdatesBtn.HasUpdateBadge = upd.HasAnyUpdate;
                        }
                        if (upd != null && upd.HasAnyUpdate && !_startupUpdateShown)
                        {
                            _startupUpdateShown = true;
                            DialogResult choice = ShowUpdatePromptDialog(upd);
                            if (choice == DialogResult.Yes)
                            {
                                _isTransitioning = false;
                                ApplyVisualState(PillVisualState.Offline, null);
                                return;
                            }
                        }
                        LaunchProfileProcess();
                    });
                }
            });
        }

        private void OnCreateShortcutClicked()
        {
            if (_isPreviewMode) return;
            string err;
            if (WispShortcutHelper.CreateDesktopAndStartMenuShortcuts(Application.ExecutablePath, out err))
            {
                _shortcutBtn.ShowDoneState = true;
                if (_shortcutResetTimer == null)
                {
                    _shortcutResetTimer = new System.Windows.Forms.Timer();
                    _shortcutResetTimer.Interval = 2400;
                    _shortcutResetTimer.Tick += delegate(object s, EventArgs e)
                    {
                        _shortcutResetTimer.Stop();
                        if (!IsDisposed && _shortcutBtn != null)
                        {
                            _shortcutBtn.ShowDoneState = false;
                        }
                    };
                }
                _shortcutResetTimer.Stop();
                _shortcutResetTimer.Start();
            }
        }

        private void RunManualUpdateCheck()
        {
            if (_manualUpdateChecking || _isPreviewMode) return;
            UnlockAchievementAndNotify(WispAchievements.OpenSource);
            _manualUpdateChecking = true;
            _checkUpdatesBtn.IsChecking = true;

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                MultiUpdateReport report = WispUpdater.CheckAllUpdates(_engine, _settings, 4500);
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _manualUpdateChecking = false;
                        _checkUpdatesBtn.IsChecking = false;
                        _startupUpdateResult = report;
                        if (report != null)
                        {
                            _checkUpdatesBtn.HasUpdateBadge = report.HasAnyUpdate;
                            ShowUpdatePromptDialog(report);
                        }
                    });
                }
            });
        }

        private static bool IsSafeHttpsUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            return string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);
        }

        private void OnZapretUpdatedInPlace()
        {
            try
            {
                _cachedZapretVersion = _engine.GetLocalZapretVersion();
            }
            catch
            {
            }
            _settingsVersionLabel.Text = WispStrings.SettingsVersionText(WispUpdater.AppVersion, _cachedZapretVersion);
            SyncInitialProfile();
            RebuildTrayProfileSubmenu();
            LoadListsCatalog();
        }

        private void RequestAppRestartExit()
        {
            _allowExit = true;
            StopVsyncLoop(true);
            if (_healthTimer != null) _healthTimer.Stop();
            FlushSelectedProfileToSettings();
            try { _tgProxy.Stop(); } catch { }
            try { _engine.Stop(true); } catch { }
            CleanupTray();
            Application.Exit();
        }

        private DialogResult ShowUpdatePromptDialog(MultiUpdateReport report)
        {
            using (UpdatePromptDialog dlg = new UpdatePromptDialog(
                report,
                _engine,
                _tgProxy,
                OnZapretUpdatedInPlace,
                RequestAppRestartExit))
            {
                return dlg.ShowDialog(this);
            }
        }

        private void LaunchProfileProcess()
        {
            ZapretProfile prof = GetSelectedProfile();
            if (prof == null) return;

            _settings.SelectedProfile = prof.Index;
            ZapretEngine.SaveSettings(_settings);

            if (_engine.IsZapretServiceRunning())
            {
                _isTransitioning = false;
                ApplyVisualState(PillVisualState.Offline, null);
                MessageBox.Show(
                    this,
                    WispStrings.ServiceAlreadyRunning,
                    "WISP",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            _errorCaption = null;
            _isTransitioning = true;
            ApplyVisualState(PillVisualState.Connecting, null);

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                string errorMsg = null;
                bool startedOk = false;

                try
                {
                    _engine.StartProfile(prof);
                    Thread.Sleep(420);
                    if (_engine.IsRunning)
                    {
                        startedOk = true;
                    }
                    else
                    {
                        int? code = _engine.ExitCode;
                        string outText = _engine.GetLastOutput();
                        errorMsg = BuildStartupErrorMessage(code, outText);
                        _engine.Stop(true);
                    }
                }
                catch (Exception ex)
                {
                    errorMsg = ex.Message;
                    try { _engine.Stop(true); } catch { }
                }

                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _isTransitioning = false;
                        if (startedOk)
                        {
                            ApplyVisualState(PillVisualState.Online, null);
                            RunConnectivityProbes(true);
                            UnlockAchievementAndNotify(WispAchievements.FirstBypass);
                        }
                        else
                        {
                            ResetConnectivityLamps();
                            _errorCaption = WispStrings.StartFailedCaption;
                            ApplyVisualState(PillVisualState.Offline, _errorCaption);
                            if (!string.IsNullOrEmpty(errorMsg))
                            {
                                MessageBox.Show(
                                    this,
                                    WispStrings.StartFailedDialog + errorMsg,
                                    "WISP",
                                    MessageBoxButtons.OK,
                                    MessageBoxIcon.Error);
                            }
                        }
                    });
                }
            });
        }

        private static string BuildStartupErrorMessage(int? exitCode, string output)
        {
            string header = WispStrings.StartupErrorHeader(exitCode);

            if (string.IsNullOrEmpty(output))
            {
                return header + WispStrings.StartupErrorAdminHint;
            }

            string trimmed = output.Trim();
            if (trimmed.Length > 350)
            {
                trimmed = trimmed.Substring(trimmed.Length - 350);
            }
            return header + "\r\n\r\n" + trimmed;
        }

        private void StopBypass(string customCaption)
        {
            _isTransitioning = true;
            _errorCaption = customCaption;
            ResetConnectivityLamps();
            ApplyVisualState(PillVisualState.Connecting, customCaption);

            ThreadPool.QueueUserWorkItem(delegate(object state)
            {
                try
                {
                    _engine.Stop(true);
                    Thread.Sleep(240);
                }
                catch
                {
                }

                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _isTransitioning = false;
                        ApplyVisualState(PillVisualState.Offline, customCaption);
                    });
                }
            });
        }

        private void OnEngineProcessExitedUnexpectedly(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;

            try
            {
                BeginInvoke((MethodInvoker)delegate
                {
                    if (_isBypassActive && !_isTransitioning)
                    {
                        ResetConnectivityLamps();
                        _errorCaption = WispStrings.ProcessStopped;
                        ApplyVisualState(PillVisualState.Offline, WispStrings.ProcessStopped);
                    }
                });
            }
            catch
            {
            }
        }

        private void UnlockAchievementAndNotify(string achievementId)
        {
            if (_progress.TryUnlockAchievement(achievementId))
            {
                _settings.Achievements = _progress.SerializeAchievements();
                _settings.TotalUsageSec = _progress.TotalUsageSeconds;
                ZapretEngine.SaveSettings(_settings);
                if (_wardrobeHeaderBar != null) _wardrobeHeaderBar.Invalidate();
                if (_wardrobeStrip != null) _wardrobeStrip.Invalidate();

                if (_trayIcon != null && !_isPreviewMode)
                {
                    GhostCosmeticId reward = WispAchievements.GetRewardForAchievement(achievementId);
                    if (reward != GhostCosmeticId.None)
                    {
                        try
                        {
                            _trayIcon.ShowBalloonTip(2600, WispStrings.AchievementUnlockedTitle, WispStrings.AchievementUnlockedBody(reward), ToolTipIcon.Info);
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        private void OnHealthTimerTick(object sender, EventArgs e)
        {
            if (_isBypassActive && !_isTransitioning && !_engine.IsRunning)
            {
                ResetConnectivityLamps();
                _errorCaption = WispStrings.ProcessStopped;
                ApplyVisualState(PillVisualState.Offline, WispStrings.ProcessStopped);
            }

            if (!_isPreviewMode && (_isBypassActive || _tgProxy.IsRunning))
            {
                bool unlockedNow = _progress.AddActiveSeconds(2);
                _usageSaveAccumSec += 2;
                if (unlockedNow)
                {
                    _settings.Achievements = _progress.SerializeAchievements();
                    _settings.TotalUsageSec = _progress.TotalUsageSeconds;
                    ZapretEngine.SaveSettings(_settings);
                    _usageSaveAccumSec = 0;
                    if (_wardrobeHeaderBar != null) _wardrobeHeaderBar.Invalidate();
                    if (_wardrobeStrip != null) _wardrobeStrip.Invalidate();
                }
                else if (_usageSaveAccumSec >= 30)
                {
                    _usageSaveAccumSec = 0;
                    _settings.TotalUsageSec = _progress.TotalUsageSeconds;
                    ZapretEngine.SaveSettings(_settings);
                }
            }
        }

        public void SetPreviewLanguage(bool isEnglish)
        {
            if (WispStrings.IsEnglish != isEnglish)
            {
                _langSwitch.SetInitialState(isEnglish);
                ApplyAppLanguage(isEnglish);
            }
        }

        public void SetPreviewTheme(WispThemeId theme)
        {
            _themeModeSwitch.SetInitialState(theme == WispThemeId.Custom);
            ApplyAppTheme(theme, false);
        }

        public void SetPreviewCustomPalette(WispCustomPalette palette)
        {
            _customPalette = palette;
            _themeModeSwitch.SetInitialState(true);
            CommitCustomTheme();
        }

        public void SetPreviewCosmetic(GhostCosmeticId cosmetic)
        {
            UnlockAllPreviewAchievements();
            _progress.Equip(cosmetic);
            _toggleButton.EquippedCosmetic = cosmetic;
            _wardrobeHeaderBar.Invalidate();
            _wardrobeStrip.Invalidate();
        }

        public void SetPreviewStarterLocked(GhostCosmeticId cosmetic)
        {
            _progress.Load(WispProgressState.ToKey(cosmetic), 0, string.Empty);
            _toggleButton.EquippedCosmetic = _progress.EquippedCosmetic;
            _wardrobeHeaderBar.Invalidate();
            _wardrobeStrip.Invalidate();
        }

        private void UnlockAllPreviewAchievements()
        {
            _progress.TryUnlockAchievement(WispAchievements.FirstBypass);
            _progress.TryUnlockAchievement(WispAchievements.CustomTheme);
            _progress.TryUnlockAchievement(WispAchievements.FirstTelegram);
            _progress.TryUnlockAchievement(WispAchievements.DialExplorer);
            _progress.TryUnlockAchievement(WispAchievements.ListsInspector);
            _progress.TryUnlockAchievement(WispAchievements.GrandLine);
            _progress.TryUnlockAchievement(WispAchievements.OpenSource);
            _progress.TryUnlockAchievement(WispAchievements.OneHourUsage);
        }

        public void SetPreviewWardrobeExpanded(bool expanded)
        {
            SetSettingsSubView(SettingsSubView.Main);
        }

        public void SetPreviewListsView(bool showLists)
        {
            SetSettingsSubView(showLists ? SettingsSubView.Lists : SettingsSubView.Main);
        }

        public void SetPreviewThemeStudio(bool showStudio)
        {
            if (showStudio) SyncThemeStudioControls();
            SetSettingsSubView(showStudio ? SettingsSubView.ThemeStudio : SettingsSubView.Main);
        }

        public void SetPreviewUpdateBadge(bool hasUpdate)
        {
            if (_checkUpdatesBtn != null)
            {
                _checkUpdatesBtn.HasUpdateBadge = hasUpdate;
            }
        }

        public void SetPreviewSavedPresets(WispNamedPreset[] presets)
        {
            if (_settings.SavedPresets == null) _settings.SavedPresets = new WispNamedPreset[4];
            for (int i = 0; i < 4; i++)
            {
                _settings.SavedPresets[i] = (presets != null && i < presets.Length) ? presets[i] : null;
            }
            if (_savedPresetsStrip != null)
            {
                _savedPresetsStrip.BindSlots(_settings.SavedPresets, _customPalette);
            }
        }

        public void SetPreviewWardrobeScroll(float scrollY, float holoPhase)
        {
            if (_wardrobeStrip != null)
            {
                _wardrobeStrip.SetScrollForPreview(scrollY, holoPhase);
                _wardrobeHeaderBar.Invalidate();
            }
        }

        public void SetPreviewListsExpanded(bool expanded)
        {
            SetSettingsSubView(expanded ? SettingsSubView.Lists : SettingsSubView.Main);
        }

        public void SetPreviewProfileIndex(int profileNumber)
        {
            List<ZapretProfile> profiles = _engine.Profiles;
            for (int i = 0; i < profiles.Count; i++)
            {
                if (profiles[i].Index == profileNumber)
                {
                    _profileDial.SetPreviewPos(i);
                    UpdateProfileLabels();
                    UpdateStatusCaptionColors();
                    return;
                }
            }
        }

        public void SetPreviewLamps(ServiceLampState discord, int discordMs, ServiceLampState youtube, int youtubeMs)
        {
            _discordLamp.State = discord;
            _discordLamp.LatencyMs = discordMs;
            _youtubeLamp.State = youtube;
            _youtubeLamp.LatencyMs = youtubeMs;
        }

        public void SetPreviewState(
            PillVisualState state,
            float orbitAngleDeg,
            bool lightTheme,
            bool showSettings,
            float flipProgress,
            float splashProgress)
        {
            _isPreviewMode = true;
            WispThemeId targetTheme = lightTheme ? WispThemeId.Custom : WispThemeId.Classic;
            if (UiTheme.CurrentTheme != targetTheme)
            {
                _themeModeSwitch.SetInitialState(targetTheme == WispThemeId.Custom);
                ApplyAppTheme(targetTheme, false);
            }

            ApplyVisualState(state, null);
            _toggleButton.SetPreviewState(state, orbitAngleDeg);
            _borderAngleDeg = orbitAngleDeg;
            _borderOnlineBlend = (state == PillVisualState.Online) ? 1f : 0f;
            _borderConnBlend = (state == PillVisualState.Connecting) ? 1f : 0f;

            if (splashProgress >= 0f)
            {
                _isFlipping = false;
                _isInSettings = false;
                if (_splashOverlay == null)
                {
                    _splashOverlay = new WispSplashOverlay();
                    int hostPadPrev = Math.Max(2, UiScale.Px(2));
                    _splashOverlay.SetBounds(hostPadPrev, hostPadPrev, ClientSize.Width - hostPadPrev * 2, ClientSize.Height - hostPadPrev * 2);
                    Controls.Add(_splashOverlay);
                    _splashOverlay.BringToFront();
                }
                _splashOverlay.SetProgressForPreview(splashProgress);
                _frontHost.Visible = false;
                _settingsHost.Visible = false;
            }
            else
            {
                if (_splashOverlay != null)
                {
                    Controls.Remove(_splashOverlay);
                    _splashOverlay.Dispose();
                    _splashOverlay = null;
                }

                if (flipProgress > 0f && flipProgress < 1f)
                {
                    StartCardFlip(showSettings);
                    _flipProgress = flipProgress;
                }
                else
                {
                    _isFlipping = false;
                    _isInSettings = showSettings;
                    _frontHost.Visible = !showSettings;
                    _settingsHost.Visible = showSettings;
                }
            }

            Invalidate(true);
        }

        private void UpdateStatusCaptionColors()
        {
            ZapretProfile prof = GetSelectedProfile();
            string profName = prof != null ? prof.DisplayName : "ALT";

            if (_visualState == PillVisualState.Connecting)
            {
                _statusCaptionLabel.Text = WispStrings.StatusConnecting(profName);
                _statusCaptionLabel.ForeColor = UiTheme.StatusConnectingText;
            }
            else if (_visualState == PillVisualState.Online)
            {
                _statusCaptionLabel.Text = WispStrings.StatusBypassActive(profName);
                _statusCaptionLabel.ForeColor = UiTheme.StatusOnlineText;
            }
            else
            {
                if (!string.IsNullOrEmpty(_errorCaption))
                {
                    _statusCaptionLabel.Text = _errorCaption;
                    _statusCaptionLabel.ForeColor = UiTheme.OfflineCoral;
                }
                else
                {
                    _statusCaptionLabel.Text = WispStrings.ClickToEnable;
                    _statusCaptionLabel.ForeColor = UiTheme.StatusOfflineText;
                }
            }
        }

        private void ApplyVisualState(PillVisualState state, string errorText)
        {
            _visualState = state;
            _errorCaption = errorText;
            _isBypassActive = (state == PillVisualState.Online);

            UiTheme.SetBypassOnline(_isBypassActive);
            _toggleButton.State = state;
            _profileDial.IsOnline = _isBypassActive;
            _footerCreditsLabel.ActiveLinkColor = UiTheme.StateAccent;
            _openListsFolderLink.ActiveLinkColor = UiTheme.StateAccent;
            _frontHost.Invalidate();
            _settingsHost.Invalidate(true);

            ZapretProfile prof = GetSelectedProfile();
            string profName = prof != null ? prof.DisplayName : "ALT";
            UpdateStatusCaptionColors();

            if (_trayToggleItem != null)
            {
                _trayToggleItem.Text = _isBypassActive ? WispStrings.TrayDisable : WispStrings.TrayEnable;
                _trayToggleItem.Enabled = (state != PillVisualState.Connecting) && prof != null;
            }

            int trayMode = (state == PillVisualState.Online) ? 2 : (state == PillVisualState.Connecting ? 1 : 0);
            UpdateTrayStatusIcon(trayMode, profName);
        }

        private void UpdateTrayStatusIcon(int mode, string profName)
        {
            if (_trayIcon == null) return;

            string tip = WispStrings.TrayTooltip(mode, profName);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _trayIcon.Text = tip;

            IntPtr oldHandle = _currentTrayIconHandle;
            Icon oldIcon = _currentTrayIcon;

            Icon nextIcon = WispGhostVector.DrawTrayGhostIcon(mode, out _currentTrayIconHandle);
            _currentTrayIcon = nextIcon;
            _trayIcon.Icon = nextIcon;

            if (oldIcon != null) oldIcon.Dispose();
            if (oldHandle != IntPtr.Zero) DestroyIcon(oldHandle);
        }

        private void EnsureWindowOnScreen()
        {
            if (IsDisposed || WindowState == FormWindowState.Minimized) return;
            try
            {
                Screen scr = Screen.FromControl(this);
                Rectangle wa = scr.WorkingArea;
                int nx = Left;
                int ny = Top;
                if (nx + Width > wa.Right) nx = wa.Right - Width;
                if (ny + Height > wa.Bottom) ny = wa.Bottom - Height;
                if (nx < wa.Left) nx = wa.Left;
                if (ny < wa.Top) ny = wa.Top;
                if (nx != Left || ny != Top) Location = new Point(nx, ny);
            }
            catch
            {
            }
        }

        public void RestoreFromTray()
        {
            if (IsDisposed) return;

            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            EnsureWindowOnScreen();
            Activate();
            UpdateAnimationTimerState();
        }

        private void MinimizeToTray()
        {
            if (_wispTooltips != null) _wispTooltips.HideNow();
            Hide();
            UpdateAnimationTimerState();

            if (!_shownTrayBalloon && _trayIcon != null)
            {
                _shownTrayBalloon = true;
                _trayIcon.ShowBalloonTip(
                    2000,
                    WispStrings.TrayBalloonTitle,
                    (_isBypassActive || _tgProxy.IsRunning)
                        ? WispStrings.TrayBalloonActive
                        : WispStrings.TrayBalloonIdle,
                    ToolTipIcon.Info);
            }
        }

        private void FlushSelectedProfileToSettings()
        {
            ZapretProfile prof = GetSelectedProfile();
            if (prof != null)
            {
                _settings.SelectedProfile = prof.Index;
            }
            _settings.TotalUsageSec = _progress.TotalUsageSeconds;
            _settings.Achievements = _progress.SerializeAchievements();
            _settings.EquippedCosmetic = WispProgressState.ToKey(_progress.EquippedCosmetic);
            ZapretEngine.SaveSettings(_settings);
        }

        private void ExitCompletely()
        {
            _allowExit = true;
            if (_wispTooltips != null) _wispTooltips.HideNow();
            StopVsyncLoop(true);
            if (_healthTimer != null) _healthTimer.Stop();
            FlushSelectedProfileToSettings();
            try { _tgProxy.Stop(); } catch { }
            try { _engine.Stop(true); } catch { }
            CleanupTray();
            Close();
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            _allowExit = true;
            StopVsyncLoop(false);
            FlushSelectedProfileToSettings();
            try { _tgProxy.Stop(); } catch { }
            try { _engine.Stop(true); } catch { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_wispTooltips != null) _wispTooltips.HideNow();
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                ZapretProfile prof = GetSelectedProfile();
                string label = prof != null ? prof.DisplayName : "ALT";
                bool anyActive = _isBypassActive || _tgProxy.IsRunning;
                string activeLabel = (_isBypassActive && _tgProxy.IsRunning)
                    ? (label + " + TG")
                    : (_isBypassActive ? label : "Telegram Proxy");
                using (CloseChoiceDialog dlg = new CloseChoiceDialog(anyActive, activeLabel))
                {
                    dlg.ShowDialog(this);
                    if (dlg.SelectedAction == CloseAction.MinimizeToTray)
                    {
                        e.Cancel = true;
                        MinimizeToTray();
                        return;
                    }
                    else if (dlg.SelectedAction == CloseAction.ExitAndKill)
                    {
                        _allowExit = true;
                        StopVsyncLoop(true);
                        if (_healthTimer != null) _healthTimer.Stop();
                        FlushSelectedProfileToSettings();
                        try { _tgProxy.Stop(); } catch { }
                        try { _engine.Stop(true); } catch { }
                        CleanupTray();
                    }
                    else
                    {
                        e.Cancel = true;
                        return;
                    }
                }
            }
            else
            {
                StopVsyncLoop(true);
                if (_healthTimer != null) _healthTimer.Stop();
                FlushSelectedProfileToSettings();
                try { _engine.Stop(true); } catch { }
                CleanupTray();
            }

            base.OnFormClosing(e);
        }

        private void CleanupTray()
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_currentTrayIcon != null)
            {
                _currentTrayIcon.Dispose();
                _currentTrayIcon = null;
            }
            if (_currentTrayIconHandle != IntPtr.Zero)
            {
                DestroyIcon(_currentTrayIconHandle);
                _currentTrayIconHandle = IntPtr.Zero;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                StopVsyncLoop(true);
                if (_wheelFilter != null)
                {
                    try { Application.RemoveMessageFilter(_wheelFilter); } catch { }
                    _wheelFilter = null;
                }
                SystemEvents.SessionEnding -= OnSessionEnding;
                if (_engine != null) _engine.ProcessExitedUnexpectedly -= OnEngineProcessExitedUnexpectedly;
                if (_healthTimer != null) { _healthTimer.Dispose(); _healthTimer = null; }
                if (_shortcutResetTimer != null) { _shortcutResetTimer.Dispose(); _shortcutResetTimer = null; }
                if (_tgHintDelayTimer != null) { _tgHintDelayTimer.Dispose(); _tgHintDelayTimer = null; }
                if (_wispTooltips != null) { _wispTooltips.Dispose(); _wispTooltips = null; }
                if (_flipFrontBmp != null) { _flipFrontBmp.Dispose(); _flipFrontBmp = null; }
                if (_flipBackBmp != null) { _flipBackBmp.Dispose(); _flipBackBmp = null; }
                if (_windowBorderPath != null) { _windowBorderPath.Dispose(); _windowBorderPath = null; }
                if (_borderRegion != null) { _borderRegion.Dispose(); _borderRegion = null; }
                if (_borderIa != null) { _borderIa.Dispose(); _borderIa = null; }
                if (_listsHeaderTitleFont != null) { _listsHeaderTitleFont.Dispose(); _listsHeaderTitleFont = null; }
                if (_listsHeaderSubFont != null) { _listsHeaderSubFont.Dispose(); _listsHeaderSubFont = null; }
                if (_listsHeaderSf != null) { _listsHeaderSf.Dispose(); _listsHeaderSf = null; }
                DisposeWindowBorderTextures();
                CleanupTray();
                _tgProxy.Dispose();
                WispSounds.Shutdown();
            }
            base.Dispose(disposing);
        }
    }
}
