using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ZapretGUI
{
    public static class UiScale
    {
        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        private static float _factor = 1.0f;
        private static bool _initialized;

        public static float Factor
        {
            get
            {
                if (!_initialized) Initialize();
                return _factor;
            }
        }

        public static void Initialize()
        {
            float dpi = 96f;
            try
            {
                uint sysDpi = GetDpiForSystem();
                if (sysDpi >= 72 && sysDpi <= 480)
                {
                    dpi = (float)sysDpi;
                }
            }
            catch
            {
                try
                {
                    using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                    {
                        if (g.DpiX >= 72f && g.DpiX <= 480f) dpi = g.DpiX;
                    }
                }
                catch
                {
                }
            }

            Rectangle bounds = new Rectangle(0, 0, 1920, 1080);
            Rectangle work = new Rectangle(0, 0, 1920, 1040);
            try
            {
                Screen scr = Screen.PrimaryScreen;
                if (scr != null)
                {
                    bounds = scr.Bounds;
                    work = scr.WorkingArea;
                }
            }
            catch
            {
            }

            _factor = ComputeAdaptiveFactor(dpi, bounds, work);
            _initialized = true;
        }

        public static float ComputeAdaptiveFactor(float dpi, Rectangle screenBounds, Rectangle workingArea)
        {
            float safeDpi = (dpi >= 72f && dpi <= 480f) ? dpi : 96f;
            float desired = safeDpi / 96f;

            // Gentle resolution adaptation for high-res monitors running at 100% Windows scaling
            if (screenBounds.Height >= 2000 && desired < 1.50f)
            {
                desired = 1.50f;
            }
            else if (screenBounds.Height >= 1400 && desired < 1.15f)
            {
                desired = 1.15f;
            }

            // Guarantee the window always fits comfortably inside the working area (e.g. 1366x768 / 1280x720)
            float maxH = (workingArea.Height * 0.88f) / 496f;
            float maxW = (workingArea.Width * 0.90f) / 360f;
            float s = Math.Min(desired, Math.Min(maxH, maxW));

            if (s < 0.85f) s = 0.85f;
            if (s > 2.50f) s = 2.50f;
            return s;
        }

        public static void SetFactorForTesting(float factor)
        {
            if (factor < 0.75f) factor = 0.75f;
            if (factor > 2.50f) factor = 2.50f;
            _factor = factor;
            _initialized = true;
        }

        public static int Px(int designPx)
        {
            return (int)Math.Round(designPx * Factor);
        }

        public static float F(float designVal)
        {
            return designVal * Factor;
        }

        public static Size Sz(int w, int h)
        {
            return new Size(Px(w), Px(h));
        }

        public static Point Pt(int x, int y)
        {
            return new Point(Px(x), Px(y));
        }

        public static Rectangle Rect(int x, int y, int w, int h)
        {
            return new Rectangle(Px(x), Px(y), Px(w), Px(h));
        }

        public static RectangleF RectF(float x, float y, float w, float h)
        {
            float s = Factor;
            return new RectangleF(x * s, y * s, w * s, h * s);
        }

        public static Padding Pad(int l, int t, int r, int b)
        {
            return new Padding(Px(l), Px(t), Px(r), Px(b));
        }
    }

    public static class UiFonts
    {
        private static readonly HashSet<string> InstalledFamilies = LoadFamilies();

        private static HashSet<string> LoadFamilies()
        {
            HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (InstalledFontCollection ifc = new InstalledFontCollection())
                {
                    FontFamily[] fams = ifc.Families;
                    for (int i = 0; i < fams.Length; i++)
                    {
                        set.Add(fams[i].Name);
                    }
                }
            }
            catch
            {
            }
            return set;
        }

        private static string PickFamily(params string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (InstalledFamilies.Contains(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return "Segoe UI";
        }

        private static float PtToPx(float ptSize)
        {
            return ptSize * (96f / 72f) * UiScale.Factor;
        }

        public static Font CreateDisplay(float size, bool semibold)
        {
            float px = PtToPx(size);
            if (semibold)
            {
                string fam = PickFamily("Segoe UI Variable Display Semib", "Segoe UI Semibold", "Segoe UI");
                FontStyle st = (fam == "Segoe UI") ? FontStyle.Bold : FontStyle.Regular;
                return new Font(fam, px, st, GraphicsUnit.Pixel);
            }
            return new Font(PickFamily("Segoe UI Variable Display", "Segoe UI"), px, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Font CreateText(float size, bool semibold)
        {
            float px = PtToPx(size);
            if (semibold)
            {
                string fam = PickFamily("Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI");
                FontStyle st = (fam == "Segoe UI") ? FontStyle.Bold : FontStyle.Regular;
                return new Font(fam, px, st, GraphicsUnit.Pixel);
            }
            return new Font(PickFamily("Segoe UI Variable Text", "Segoe UI"), px, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Font CreateSmall(float size, bool semibold)
        {
            float px = PtToPx(size);
            if (semibold)
            {
                string fam = PickFamily("Segoe UI Variable Small Semibol", "Segoe UI Semibold", "Segoe UI");
                FontStyle st = (fam == "Segoe UI") ? FontStyle.Bold : FontStyle.Regular;
                return new Font(fam, px, st, GraphicsUnit.Pixel);
            }
            return new Font(PickFamily("Segoe UI Variable Small", "Segoe UI"), px, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        public static Font CreateMono(float size)
        {
            return new Font(PickFamily("Cascadia Mono", "Consolas", "Courier New"), PtToPx(size), FontStyle.Regular, GraphicsUnit.Pixel);
        }
    }

    public enum WispThemeId
    {
        Classic = 0,
        Custom = 1
    }

    public struct WispCustomPalette
    {
        public Color Background;
        public Color Surface;
        public Color OfflineNeon;
        public Color OnlineNeon;

        public static WispCustomPalette CreateDefault()
        {
            return PresetCyber();
        }

        public static WispCustomPalette PresetAbyss()
        {
            WispCustomPalette p;
            p.Background = Color.FromArgb(8, 15, 25);
            p.Surface = Color.FromArgb(13, 24, 38);
            p.OfflineNeon = Color.FromArgb(66, 135, 245);
            p.OnlineNeon = Color.FromArgb(6, 232, 216);
            return p;
        }

        public static WispCustomPalette PresetEmber()
        {
            WispCustomPalette p;
            p.Background = Color.FromArgb(18, 14, 12);
            p.Surface = Color.FromArgb(28, 22, 19);
            p.OfflineNeon = Color.FromArgb(228, 92, 58);
            p.OnlineNeon = Color.FromArgb(245, 166, 35);
            return p;
        }

        public static WispCustomPalette PresetQuartz()
        {
            WispCustomPalette p;
            p.Background = Color.FromArgb(242, 237, 231);
            p.Surface = Color.FromArgb(252, 249, 245);
            p.OfflineNeon = Color.FromArgb(217, 70, 107);
            p.OnlineNeon = Color.FromArgb(13, 148, 136);
            return p;
        }

        public static WispCustomPalette PresetCyber()
        {
            WispCustomPalette p;
            p.Background = Color.FromArgb(13, 11, 22);
            p.Surface = Color.FromArgb(23, 19, 36);
            p.OfflineNeon = Color.FromArgb(255, 56, 144);
            p.OnlineNeon = Color.FromArgb(56, 235, 255);
            return p;
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static Color ParseHex(string text, Color fallback)
        {
            if (string.IsNullOrEmpty(text)) return fallback;
            string s = text.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return fallback;
            try
            {
                int r = Convert.ToInt32(s.Substring(0, 2), 16);
                int g = Convert.ToInt32(s.Substring(2, 2), 16);
                int b = Convert.ToInt32(s.Substring(4, 2), 16);
                return Color.FromArgb(r, g, b);
            }
            catch
            {
                return fallback;
            }
        }

        public static bool AreEqual(WispCustomPalette a, WispCustomPalette b)
        {
            return a.Background.ToArgb() == b.Background.ToArgb() &&
                   a.Surface.ToArgb() == b.Surface.ToArgb() &&
                   a.OfflineNeon.ToArgb() == b.OfflineNeon.ToArgb() &&
                   a.OnlineNeon.ToArgb() == b.OnlineNeon.ToArgb();
        }
    }

    public class WispNamedPreset
    {
        public string Name;
        public WispCustomPalette Palette;

        public static string SanitizeName(string raw, string fallback)
        {
            string s = (raw ?? string.Empty).Replace("|", " ").Replace("\r", " ").Replace("\n", " ").Replace("=", " ").Trim();
            if (s.Length == 0) s = fallback ?? "Custom";
            if (s.Length > 14) s = s.Substring(0, 14).Trim();
            if (s.Length == 0) s = "Custom";
            return s;
        }

        public string Serialize()
        {
            return string.Format("{0}|{1}|{2}|{3}|{4}",
                SanitizeName(Name, "Custom"),
                WispCustomPalette.ToHex(Palette.Background),
                WispCustomPalette.ToHex(Palette.Surface),
                WispCustomPalette.ToHex(Palette.OfflineNeon),
                WispCustomPalette.ToHex(Palette.OnlineNeon));
        }

        public static WispNamedPreset Deserialize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string[] parts = raw.Split('|');
            if (parts.Length < 5) return null;
            WispCustomPalette def = WispCustomPalette.CreateDefault();
            WispCustomPalette pal;
            pal.Background = WispCustomPalette.ParseHex(parts[1], def.Background);
            pal.Surface = WispCustomPalette.ParseHex(parts[2], def.Surface);
            pal.OfflineNeon = WispCustomPalette.ParseHex(parts[3], def.OfflineNeon);
            pal.OnlineNeon = WispCustomPalette.ParseHex(parts[4], def.OnlineNeon);
            WispNamedPreset preset = new WispNamedPreset();
            preset.Name = SanitizeName(parts[0], "Custom");
            preset.Palette = pal;
            return preset;
        }
    }

    public static class UiTheme
    {
        public static bool IsLight { get; private set; }
        public static WispThemeId CurrentTheme { get; private set; }
        public static int ThemeRevision { get; private set; }
        public static WispCustomPalette CustomPalette { get; private set; }

        public static Color Background = Color.FromArgb(11, 11, 13);
        public static Color Surface = Color.FromArgb(20, 20, 25);
        public static Color SurfaceElevated = Color.FromArgb(28, 28, 36);
        public static Color SurfaceBorder = Color.FromArgb(34, 34, 44);
        public static Color SurfaceBorderStrong = Color.FromArgb(52, 52, 66);
        public static Color WindowBorder = Color.FromArgb(29, 29, 38);
        public static Color InputBg = Color.FromArgb(14, 14, 19);
        public static Color InputBorder = Color.FromArgb(40, 40, 52);
        public static Color TrackBg = Color.FromArgb(14, 14, 18);
        public static Color ThumbBg = Color.FromArgb(36, 36, 46);
        public static Color TooltipBgTop = Color.FromArgb(32, 33, 44);
        public static Color TooltipBgBot = Color.FromArgb(22, 23, 32);

        public static Color TextPrimary = Color.FromArgb(245, 245, 247);
        public static Color TextSecondary = Color.FromArgb(172, 174, 190);
        public static Color TextMuted = Color.FromArgb(132, 132, 148);
        public static Color TextWhisper = Color.FromArgb(84, 84, 100);
        public static Color LinkIdle = Color.FromArgb(132, 132, 152);

        public static Color OrbCenter = Color.FromArgb(23, 23, 30);
        public static Color OrbEdge = Color.FromArgb(14, 14, 18);
        public static Color OrbHoverCenter = Color.FromArgb(29, 29, 38);
        public static Color OrbBaseTrack = Color.FromArgb(30, 30, 40);

        public static Color SliderTrackBg = Color.FromArgb(31, 31, 40);
        public static Color SliderTickDim = Color.FromArgb(54, 54, 68);
        public static Color BadgeBgIdle = Color.FromArgb(27, 27, 36);
        public static Color BadgeBorderIdle = Color.FromArgb(46, 46, 59);
        public static Color BadgeBgOnline = Color.FromArgb(20, 43, 36);
        public static Color BadgeBorderOnline = Color.FromArgb(46, 242, 201);
        public static Color BadgeTextOnline = Color.FromArgb(232, 255, 248);

        public static Color StatusOnlineText = Color.FromArgb(109, 232, 184);
        public static Color StatusConnectingText = Color.FromArgb(169, 107, 250);
        public static Color StatusOfflineText = Color.FromArgb(122, 122, 139);

        public static Color Amber = Color.FromArgb(229, 181, 82);
        public static Color Danger = Color.FromArgb(201, 56, 66);
        public static Color DangerHover = Color.FromArgb(222, 72, 82);

        public static Color OfflineRose = Color.FromArgb(255, 42, 109);
        public static Color OfflineCoral = Color.FromArgb(224, 48, 74);
        public static Color OfflineHead = Color.FromArgb(255, 214, 224);

        public static Color OnlineMint = Color.FromArgb(46, 242, 201);
        public static Color OnlineLime = Color.FromArgb(136, 255, 120);
        public static Color OnlineHead = Color.FromArgb(234, 255, 249);
        public static Color ConnectingMid = Color.FromArgb(255, 124, 146);

        public static readonly Color IrisBlue = Color.FromArgb(127, 153, 246);
        public static readonly Color IrisLavender = Color.FromArgb(169, 107, 250);
        public static readonly Color IrisViolet = Color.FromArgb(182, 101, 255);
        public static readonly Color IrisGreen = Color.FromArgb(165, 255, 108);

        public static bool IsBypassOnline { get; private set; }
        public static Color StateAccent { get; private set; }

        static UiTheme()
        {
            ApplyTheme(false);
        }

        public static void SetBypassOnline(bool isOnline)
        {
            IsBypassOnline = isOnline;
            StateAccent = isOnline ? OnlineMint : OfflineRose;
        }

        public static WispThemeId ParseThemeName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return WispThemeId.Classic;
            string n = name.Trim().ToLowerInvariant();
            if (n == "custom") return WispThemeId.Custom;
            return WispThemeId.Classic;
        }

        public static string ToThemeName(WispThemeId id)
        {
            return (id == WispThemeId.Custom) ? "custom" : "classic";
        }

        public static void ApplyTheme(bool isLight)
        {
            ApplyTheme(WispThemeId.Classic);
        }

        public static void ApplyCustomPalette(WispCustomPalette palette, bool activateCustom)
        {
            CustomPalette = palette;
            if (activateCustom || CurrentTheme == WispThemeId.Custom)
            {
                ApplyTheme(WispThemeId.Custom);
            }
        }

        private static Color ShiftLum(Color c, float delta)
        {
            int r = (int)Math.Round(c.R + delta * 255f);
            int g = (int)Math.Round(c.G + delta * 255f);
            int b = (int)Math.Round(c.B + delta * 255f);
            if (r < 0) r = 0; else if (r > 255) r = 255;
            if (g < 0) g = 0; else if (g > 255) g = 255;
            if (b < 0) b = 0; else if (b > 255) b = 255;
            return Color.FromArgb(r, g, b);
        }

        public static void ApplyTheme(WispThemeId theme)
        {
            if (CustomPalette.Background.A == 0 && CustomPalette.Surface.A == 0)
            {
                CustomPalette = WispCustomPalette.CreateDefault();
            }

            CurrentTheme = theme;
            ThemeRevision++;

            if (theme == WispThemeId.Classic)
            {
                IsLight = false;
                Background = Color.FromArgb(11, 11, 13);
                Surface = Color.FromArgb(20, 20, 25);
                SurfaceElevated = Color.FromArgb(28, 28, 36);
                SurfaceBorder = Color.FromArgb(34, 34, 44);
                SurfaceBorderStrong = Color.FromArgb(52, 52, 66);
                WindowBorder = Color.FromArgb(29, 29, 38);
                InputBg = Color.FromArgb(14, 14, 19);
                InputBorder = Color.FromArgb(40, 40, 52);
                TrackBg = Color.FromArgb(14, 14, 18);
                ThumbBg = Color.FromArgb(36, 36, 46);
                TooltipBgTop = Color.FromArgb(32, 33, 44);
                TooltipBgBot = Color.FromArgb(22, 23, 32);

                TextPrimary = Color.FromArgb(245, 245, 247);
                TextSecondary = Color.FromArgb(172, 174, 190);
                TextMuted = Color.FromArgb(132, 132, 148);
                TextWhisper = Color.FromArgb(84, 84, 100);
                LinkIdle = Color.FromArgb(132, 132, 152);

                OrbCenter = Color.FromArgb(23, 23, 30);
                OrbEdge = Color.FromArgb(14, 14, 18);
                OrbHoverCenter = Color.FromArgb(30, 30, 40);
                OrbBaseTrack = Color.FromArgb(30, 30, 40);

                SliderTrackBg = Color.FromArgb(31, 31, 40);
                SliderTickDim = Color.FromArgb(54, 54, 68);
                BadgeBgIdle = Color.FromArgb(27, 27, 36);
                BadgeBorderIdle = Color.FromArgb(46, 46, 59);
                BadgeBgOnline = Color.FromArgb(20, 43, 36);
                BadgeBorderOnline = Color.FromArgb(46, 242, 201);
                BadgeTextOnline = Color.FromArgb(232, 255, 248);

                StatusOnlineText = Color.FromArgb(109, 232, 184);
                StatusConnectingText = Color.FromArgb(196, 200, 214);
                StatusOfflineText = Color.FromArgb(142, 145, 162);
                Amber = Color.FromArgb(229, 181, 82);

                OfflineRose = Color.FromArgb(255, 42, 109);
                OfflineCoral = Color.FromArgb(224, 48, 74);
                OfflineHead = Color.FromArgb(255, 214, 224);
                OnlineMint = Color.FromArgb(46, 242, 201);
                OnlineLime = Color.FromArgb(136, 255, 120);
                OnlineHead = Color.FromArgb(234, 255, 249);
                ConnectingMid = Color.FromArgb(255, 124, 146);
            }
            else
            {
                Color bg = CustomPalette.Background;
                Color surf = CustomPalette.Surface;
                Color offN = CustomPalette.OfflineNeon;
                Color onN = CustomPalette.OnlineNeon;

                float bgLum = 0.299f * bg.R + 0.587f * bg.G + 0.114f * bg.B;
                IsLight = (bgLum > 148f);

                Background = bg;
                Surface = surf;

                if (IsLight)
                {
                    SurfaceElevated = GraphicsHelper.LerpColor(surf, bg, 0.72f);
                    SurfaceBorder = ShiftLum(surf, -0.11f);
                    SurfaceBorderStrong = ShiftLum(surf, -0.20f);
                    WindowBorder = ShiftLum(bg, -0.12f);
                    InputBg = GraphicsHelper.LerpColor(surf, bg, 0.45f);
                    InputBorder = ShiftLum(surf, -0.14f);
                    TrackBg = ShiftLum(bg, -0.05f);
                    ThumbBg = ShiftLum(surf, 0.02f);
                    TooltipBgTop = ShiftLum(surf, 0.02f);
                    TooltipBgBot = GraphicsHelper.LerpColor(surf, bg, 0.55f);

                    TextPrimary = Color.FromArgb(28, 26, 30);
                    TextSecondary = Color.FromArgb(74, 70, 78);
                    TextMuted = Color.FromArgb(110, 106, 115);
                    TextWhisper = Color.FromArgb(148, 144, 154);
                    LinkIdle = Color.FromArgb(98, 94, 104);

                    OrbCenter = Color.FromArgb(34, 32, 38);
                    OrbEdge = Color.FromArgb(20, 19, 24);
                    OrbHoverCenter = Color.FromArgb(44, 41, 48);
                    OrbBaseTrack = Color.FromArgb(50, 46, 54);

                    SliderTrackBg = ShiftLum(bg, -0.06f);
                    SliderTickDim = ShiftLum(bg, -0.18f);
                    BadgeBgIdle = ShiftLum(surf, -0.06f);
                    BadgeBorderIdle = ShiftLum(surf, -0.15f);
                    BadgeBgOnline = GraphicsHelper.LerpColor(surf, onN, 0.14f);
                    BadgeBorderOnline = onN;
                    BadgeTextOnline = GraphicsHelper.LerpColor(onN, Color.Black, 0.35f);

                    StatusOnlineText = GraphicsHelper.LerpColor(onN, Color.Black, 0.22f);
                    StatusConnectingText = Color.FromArgb(76, 74, 86);
                    StatusOfflineText = Color.FromArgb(108, 105, 116);
                    Amber = Color.FromArgb(192, 122, 24);
                }
                else
                {
                    SurfaceElevated = ShiftLum(surf, 0.055f);
                    SurfaceBorder = ShiftLum(surf, 0.085f);
                    SurfaceBorderStrong = ShiftLum(surf, 0.155f);
                    WindowBorder = ShiftLum(bg, 0.09f);
                    InputBg = GraphicsHelper.LerpColor(bg, surf, 0.38f);
                    InputBorder = ShiftLum(surf, 0.11f);
                    TrackBg = ShiftLum(bg, 0.02f);
                    ThumbBg = ShiftLum(surf, 0.09f);
                    TooltipBgTop = ShiftLum(surf, 0.06f);
                    TooltipBgBot = GraphicsHelper.LerpColor(bg, surf, 0.65f);

                    TextPrimary = Color.FromArgb(244, 245, 248);
                    TextSecondary = Color.FromArgb(182, 188, 204);
                    TextMuted = Color.FromArgb(136, 142, 160);
                    TextWhisper = Color.FromArgb(88, 94, 112);
                    LinkIdle = Color.FromArgb(142, 148, 166);

                    OrbCenter = ShiftLum(surf, 0.03f);
                    OrbEdge = bg;
                    OrbHoverCenter = ShiftLum(surf, 0.07f);
                    OrbBaseTrack = ShiftLum(surf, 0.08f);

                    SliderTrackBg = ShiftLum(surf, 0.045f);
                    SliderTickDim = ShiftLum(surf, 0.135f);
                    BadgeBgIdle = ShiftLum(surf, 0.04f);
                    BadgeBorderIdle = ShiftLum(surf, 0.12f);
                    BadgeBgOnline = GraphicsHelper.LerpColor(surf, onN, 0.16f);
                    BadgeBorderOnline = onN;
                    BadgeTextOnline = GraphicsHelper.LerpColor(onN, Color.White, 0.72f);

                    StatusOnlineText = GraphicsHelper.LerpColor(onN, Color.White, 0.34f);
                    StatusConnectingText = Color.FromArgb(194, 200, 214);
                    StatusOfflineText = Color.FromArgb(142, 148, 164);
                    Amber = Color.FromArgb(232, 184, 82);
                }

                OfflineRose = offN;
                OfflineCoral = GraphicsHelper.LerpColor(offN, Color.Black, 0.22f);
                OfflineHead = GraphicsHelper.LerpColor(offN, Color.White, 0.78f);
                OnlineMint = onN;
                OnlineLime = GraphicsHelper.LerpColor(onN, Color.White, 0.36f);
                OnlineHead = GraphicsHelper.LerpColor(onN, Color.White, 0.80f);
                ConnectingMid = GraphicsHelper.LerpColor(offN, onN, 0.50f);
            }
            SetBypassOnline(IsBypassOnline);
        }
    }

    public static class GraphicsHelper
    {
        public static GraphicsPath CreateRoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;

            if (d <= 0f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Color LerpColor(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            int al = (int)Math.Round(a.A + (b.A - a.A) * t);
            int r = (int)Math.Round(a.R + (b.R - a.R) * t);
            int g = (int)Math.Round(a.G + (b.G - a.G) * t);
            int bl = (int)Math.Round(a.B + (b.B - a.B) * t);
            return Color.FromArgb(al, r, g, bl);
        }

        public static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }

    public static class ConicCometBuilder
    {
        private static void EvaluateCometAtFraction(int paletteKind, float d, out float r, out float g, out float b, out float alpha)
        {
            if (d < 0.04f)
            {
                alpha = GraphicsHelper.SmoothStep(0.0f, 0.04f, d);
            }
            else if (d < 0.44f)
            {
                alpha = 1.0f - 0.16f * ((d - 0.04f) / 0.40f);
            }
            else if (d < 0.86f)
            {
                float t = (d - 0.44f) / 0.42f;
                float s = t * t * (3f - 2f * t);
                alpha = 0.84f * (1f - s);
            }
            else
            {
                alpha = 0f;
            }

            if (paletteKind == 1)
            {
                Color c0 = UiTheme.OfflineHead;
                Color c1 = UiTheme.OfflineRose;
                Color c2 = UiTheme.ConnectingMid;
                Color c3 = UiTheme.OnlineMint;
                Color c4 = UiTheme.OnlineLime;

                Color col;
                if (d < 0.07f) col = GraphicsHelper.LerpColor(c0, c1, d / 0.07f);
                else if (d < 0.32f) col = GraphicsHelper.LerpColor(c1, c2, (d - 0.07f) / 0.25f);
                else if (d < 0.58f) col = GraphicsHelper.LerpColor(c2, c3, (d - 0.32f) / 0.26f);
                else col = GraphicsHelper.LerpColor(c3, c4, GraphicsHelper.Clamp01((d - 0.58f) / 0.28f));

                r = col.R; g = col.G; b = col.B;
                return;
            }

            Color head = (paletteKind == 2) ? UiTheme.OnlineHead : UiTheme.OfflineHead;
            Color mid = (paletteKind == 2) ? UiTheme.OnlineMint : UiTheme.OfflineRose;
            Color tail = (paletteKind == 2) ? UiTheme.OnlineLime : UiTheme.OfflineCoral;

            Color res;
            if (d < 0.07f) res = GraphicsHelper.LerpColor(head, mid, d / 0.07f);
            else if (d < 0.48f) res = GraphicsHelper.LerpColor(mid, tail, (d - 0.07f) / 0.41f);
            else res = tail;

            r = res.R; g = res.G; b = res.B;
        }

        private static void BuildCometLut(int paletteKind, out float[] lutR, out float[] lutG, out float[] lutB, out float[] lutA)
        {
            const int N = 256;
            lutR = new float[N];
            lutG = new float[N];
            lutB = new float[N];
            lutA = new float[N];
            for (int i = 0; i < N; i++)
            {
                float d = (float)i / N;
                EvaluateCometAtFraction(paletteKind, d, out lutR[i], out lutG[i], out lutB[i], out lutA[i]);
            }
        }

        public static Bitmap CreateRingBitmap(
            int pixelSize,
            float ringRadiusPx,
            float coreHalfWidthPx,
            float glowSigmaPx,
            float glowIntensity,
            int paletteKind)
        {
            Bitmap bmp = new Bitmap(pixelSize, pixelSize, PixelFormat.Format32bppPArgb);
            byte[] buf = new byte[pixelSize * pixelSize * 4];

            float[] lutR, lutG, lutB, lutA;
            BuildCometLut(paletteKind, out lutR, out lutG, out lutB, out lutA);

            float cx = (pixelSize - 1) * 0.5f;
            float cy = (pixelSize - 1) * 0.5f;
            float invTwoSigmaSq = 1.0f / (2.0f * glowSigmaPx * glowSigmaPx);
            float twoPi = (float)(Math.PI * 2.0);
            float maxBandDist = glowSigmaPx * 3.6f;

            for (int y = 0; y < pixelSize; y++)
            {
                float dy = y - cy;
                int rowOff = y * pixelSize * 4;
                for (int x = 0; x < pixelSize; x++)
                {
                    float dx = x - cx;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    float dr = Math.Abs(dist - ringRadiusPx);
                    if (dr > maxBandDist) continue;

                    float core = 1.0f - GraphicsHelper.SmoothStep(coreHalfWidthPx - 1.1f, coreHalfWidthPx + 1.1f, dr);
                    float glow = (float)Math.Exp(-(dr * dr) * invTwoSigmaSq) * glowIntensity;
                    float radial = core > glow ? core : glow;
                    if (radial <= 0.002f) continue;

                    double ang = Math.Atan2(dy, dx);
                    float u = (float)(ang / twoPi);
                    if (u < 0f) u += 1.0f;
                    float d = 1.0f - u;
                    if (d >= 1.0f) d -= 1.0f;

                    int li = (int)(d * 255.0f) & 255;
                    float angAlpha = lutA[li];
                    float finalAlpha = radial * angAlpha;
                    if (finalAlpha <= 0.002f) continue;
                    if (finalAlpha > 1.0f) finalAlpha = 1.0f;

                    int idx = rowOff + x * 4;
                    buf[idx + 0] = (byte)Math.Round(lutB[li] * finalAlpha);
                    buf[idx + 1] = (byte)Math.Round(lutG[li] * finalAlpha);
                    buf[idx + 2] = (byte)Math.Round(lutR[li] * finalAlpha);
                    buf[idx + 3] = (byte)Math.Round(finalAlpha * 255.0f);
                }
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, pixelSize, pixelSize), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(buf, 0, bd.Scan0, buf.Length); }
            finally { bmp.UnlockBits(bd); }

            return bmp;
        }

        public static Bitmap CreateWindowConicTexture(int size, int paletteKind, float maxAlpha, bool saturatedForLight)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            byte[] buf = new byte[size * size * 4];

            float[] lutR, lutG, lutB, lutA;
            BuildCometLut(paletteKind, out lutR, out lutG, out lutB, out lutA);

            float cx = (size - 1) * 0.5f;
            float cy = (size - 1) * 0.5f;
            float twoPi = (float)(Math.PI * 2.0);

            for (int y = 0; y < size; y++)
            {
                float dy = y - cy;
                int rowOff = y * size * 4;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float d;
                    if (Math.Abs(dx) < 0.01f && Math.Abs(dy) < 0.01f)
                    {
                        d = 0f;
                    }
                    else
                    {
                        double ang = Math.Atan2(dy, dx);
                        float u = (float)(ang / twoPi);
                        if (u < 0f) u += 1.0f;
                        d = 1.0f - u;
                        if (d >= 1.0f) d -= 1.0f;
                    }

                    int li = (int)(d * 255.0f) & 255;
                    float cr = lutR[li];
                    float cg = lutG[li];
                    float cb = lutB[li];
                    float angAlpha = lutA[li];

                    if (saturatedForLight)
                    {
                        cr *= 0.85f;
                        cg *= 0.85f;
                        cb *= 0.90f;
                    }

                    float a = GraphicsHelper.Clamp01(angAlpha * maxAlpha);
                    if (a <= 0.002f) continue;

                    int idx = rowOff + x * 4;
                    buf[idx + 0] = (byte)Math.Round(cb * a);
                    buf[idx + 1] = (byte)Math.Round(cg * a);
                    buf[idx + 2] = (byte)Math.Round(cr * a);
                    buf[idx + 3] = (byte)Math.Round(a * 255.0f);
                }
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(buf, 0, bd.Scan0, buf.Length); }
            finally { bmp.UnlockBits(bd); }

            return bmp;
        }
    }

    public class RoundedPanel : Panel
    {
        private int _cornerRadius;
        private bool _useThemeColors;
        private Color _customFillColor;
        private Color _customBorderColor;

        public RoundedPanel()
        {
            _cornerRadius = 14;
            _useThemeColors = true;
            _customFillColor = UiTheme.Surface;
            _customBorderColor = UiTheme.SurfaceBorder;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public bool UseThemeColors
        {
            get { return _useThemeColors; }
            set { _useThemeColors = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return _useThemeColors ? UiTheme.Surface : _customFillColor; }
            set { _useThemeColors = false; _customFillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _useThemeColors ? UiTheme.SurfaceBorder : _customBorderColor; }
            set { _useThemeColors = false; _customBorderColor = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = FillColor;
            Color border = BorderColor;

            float s = UiScale.Factor;
            float cr = _cornerRadius * s;
            if (UiTheme.IsLight && _useThemeColors)
            {
                // Soft subtle ambient elevation shadow on Porcelain canvas
                RectangleF shRect = new RectangleF(1.5f * s, 2.5f * s, Width - 3.0f * s, Height - 3.0f * s);
                using (GraphicsPath shPath = GraphicsHelper.CreateRoundedRect(shRect, cr))
                using (Pen shPen = new Pen(Color.FromArgb(16, 20, 28, 45), 2.5f * s))
                {
                    g.DrawPath(shPen, shPath);
                }
            }

            float penW = Math.Max(1f, s);
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 2.0f * penW);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, cr))
            {
                using (SolidBrush fillBrush = new SolidBrush(fill))
                {
                    g.FillPath(fillBrush, path);
                }
                using (Pen borderPen = new Pen(border, penW))
                {
                    g.DrawPath(borderPen, path);
                }
            }
            base.OnPaint(e);
        }
    }

    public enum PillVisualState
    {
        Offline,
        Connecting,
        Online
    }

    public class WispToggleButton : Control
    {
        private readonly float _scale;
        private readonly int _ctrlPx;
        private readonly float _circleDiam;

        private sealed class ToggleThemePack : IDisposable
        {
            public int Revision;
            public Bitmap RingOffline;
            public Bitmap RingConnecting;
            public Bitmap RingOnline;
            public TextureBrush RingBrushOffline;
            public TextureBrush RingBrushConnecting;
            public TextureBrush RingBrushOnline;
            public Bitmap OrbIdleBmp;
            public Bitmap OrbHoverBmp;
            public Bitmap HaloOfflineBmp;
            public Bitmap HaloOnlineBmp;
            public Bitmap HaloConnBmp;
            public Bitmap BakedBgOrbOffline;
            public Bitmap BakedBgOrbOnline;
            public Bitmap BakedBgOrbConn;

            public void Dispose()
            {
                if (RingBrushOffline != null) { RingBrushOffline.Dispose(); RingBrushOffline = null; }
                if (RingBrushConnecting != null) { RingBrushConnecting.Dispose(); RingBrushConnecting = null; }
                if (RingBrushOnline != null) { RingBrushOnline.Dispose(); RingBrushOnline = null; }
                if (RingOffline != null) { RingOffline.Dispose(); RingOffline = null; }
                if (RingConnecting != null) { RingConnecting.Dispose(); RingConnecting = null; }
                if (RingOnline != null) { RingOnline.Dispose(); RingOnline = null; }
                if (BakedBgOrbOffline != null) { BakedBgOrbOffline.Dispose(); BakedBgOrbOffline = null; }
                if (BakedBgOrbOnline != null && !object.ReferenceEquals(BakedBgOrbOnline, BakedBgOrbOffline)) BakedBgOrbOnline.Dispose();
                BakedBgOrbOnline = null;
                if (BakedBgOrbConn != null && !object.ReferenceEquals(BakedBgOrbConn, BakedBgOrbOffline)) BakedBgOrbConn.Dispose();
                BakedBgOrbConn = null;
                if (OrbIdleBmp != null) { OrbIdleBmp.Dispose(); OrbIdleBmp = null; }
                if (OrbHoverBmp != null) { OrbHoverBmp.Dispose(); OrbHoverBmp = null; }
                if (HaloOfflineBmp != null) { HaloOfflineBmp.Dispose(); HaloOfflineBmp = null; }
                if (HaloOnlineBmp != null) { HaloOnlineBmp.Dispose(); HaloOnlineBmp = null; }
                if (HaloConnBmp != null) { HaloConnBmp.Dispose(); HaloConnBmp = null; }
            }
        }

        private readonly Dictionary<WispThemeId, ToggleThemePack> _themePacks = new Dictionary<WispThemeId, ToggleThemePack>();
        private Bitmap _ringOffline;
        private Bitmap _ringConnecting;
        private Bitmap _ringOnline;
        private TextureBrush _ringBrushOffline;
        private TextureBrush _ringBrushConnecting;
        private TextureBrush _ringBrushOnline;
        private readonly Matrix _ringMatrix = new Matrix();
        private GraphicsPath _ringAnnulusPath;

        private Bitmap _orbIdleBmp;
        private Bitmap _orbHoverBmp;
        private Bitmap _haloOfflineBmp;
        private Bitmap _haloOnlineBmp;
        private Bitmap _haloConnBmp;
        private Bitmap _bakedBgOrbOffline;
        private Bitmap _bakedBgOrbOnline;
        private Bitmap _bakedBgOrbConn;
        private WispThemeId _cachedThemeId;
        private int _cachedThemeRevision = -1;
        private bool _themeCacheBuilt;
        private GhostCosmeticId _equippedCosmetic = GhostCosmeticId.None;

        public GhostCosmeticId EquippedCosmetic
        {
            get { return _equippedCosmetic; }
            set
            {
                if (_equippedCosmetic != value)
                {
                    _equippedCosmetic = value;
                    Invalidate();
                }
            }
        }

        private readonly ImageAttributes _fadeIa = new ImageAttributes();
        private readonly ColorMatrix _fadeCm = new ColorMatrix();

        private PillVisualState _state;
        private float _orbitAngleDeg;
        private float _angularSpeedDeg;
        private float _onlineBlend;
        private float _connectingBlend;
        private float _hoverScale;
        private float _bounceScale;
        private float _bounceVel;

        private float _ghostTime;
        private float _blinkCountdown;
        private float _blinkProgress;
        private float _gazeTargetX;
        private float _gazeTargetY;
        private float _eyeOffsetX;
        private float _eyeOffsetY;
        private float _headLeanX;
        private float _headLeanY;
        private float _headLeanTilt;

        private bool _isHovered;
        private bool _isPressed;

        public WispToggleButton()
        {
            _scale = UiScale.Factor;
            _ctrlPx = UiScale.Px(168);
            _circleDiam = 116f * _scale;
            _state = PillVisualState.Offline;
            _orbitAngleDeg = 235f;
            _angularSpeedDeg = 88f;
            _onlineBlend = 0f;
            _connectingBlend = 0f;
            _hoverScale = 1f;
            _bounceScale = 0f;
            _bounceVel = 0f;
            _ghostTime = 0f;
            _blinkCountdown = 3.2f;
            _blinkProgress = 0f;

            float halfCtrl = _ctrlPx * 0.5f;
            float outerR = 76f * _scale;
            float innerR = 44f * _scale;
            _ringAnnulusPath = new GraphicsPath();
            _ringAnnulusPath.AddEllipse(halfCtrl - outerR, halfCtrl - outerR, outerR * 2f, outerR * 2f);
            _ringAnnulusPath.AddEllipse(halfCtrl - innerR, halfCtrl - innerR, innerR * 2f, innerR * 2f);

            EnsureOrbThemeCaches();

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Opaque |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            Size = new Size(_ctrlPx, _ctrlPx);
            using (GraphicsPath regionPath = new GraphicsPath())
            {
                regionPath.AddEllipse(0, 0, _ctrlPx, _ctrlPx);
                Region = new Region(regionPath);
            }
            Cursor = Cursors.Hand;
        }

        private static Bitmap DownsampleRing(Bitmap hiRes, int targetSize)
        {
            if (hiRes == null) return null;
            Bitmap dst = new Bitmap(targetSize, targetSize, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                g.SmoothingMode = SmoothingMode.HighQuality;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);
                g.DrawImage(hiRes, new Rectangle(0, 0, targetSize, targetSize), 0, 0, hiRes.Width, hiRes.Height, GraphicsUnit.Pixel);
            }
            hiRes.Dispose();
            return dst;
        }

        public PillVisualState State
        {
            get { return _state; }
            set
            {
                if (_state != value)
                {
                    _state = value;
                    Cursor = (_state == PillVisualState.Connecting) ? Cursors.WaitCursor : Cursors.Hand;
                    _bounceVel = (_state == PillVisualState.Online) ? 0.55f : -0.35f;
                    Invalidate();
                }
            }
        }

        public void SetGazeTarget(float normX, float normY)
        {
            if (normX < -1f) normX = -1f;
            if (normX > 1f) normX = 1f;
            if (normY < -1f) normY = -1f;
            if (normY > 1f) normY = 1f;
            _gazeTargetX = normX * 0.056f;
            _gazeTargetY = normY * 0.044f;
        }

        public void SetPreviewState(PillVisualState state, float orbitAngleDeg)
        {
            _state = state;
            _orbitAngleDeg = orbitAngleDeg;
            _onlineBlend = (state == PillVisualState.Online) ? 1f : 0f;
            _connectingBlend = (state == PillVisualState.Connecting) ? 1f : 0f;
            _hoverScale = 1f;
            _bounceScale = 0f;
            _blinkProgress = 0f;
            _ghostTime = (state == PillVisualState.Online) ? 1.1f : 0.4f;
            _eyeOffsetX = 0.030f;
            _eyeOffsetY = 0.014f;
            _headLeanX = 1.4f;
            _headLeanY = 0.7f;
            _headLeanTilt = 1.6f;
            Invalidate();
        }

        public void StepAnimation(float dt)
        {
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            float targetSpeed = (_state == PillVisualState.Connecting) ? 265f : (_state == PillVisualState.Online ? 106f : 88f);
            float kSpeed = 1f - (float)Math.Exp(-dt * 6.0);
            _angularSpeedDeg += (targetSpeed - _angularSpeedDeg) * kSpeed;
            _orbitAngleDeg = (_orbitAngleDeg + _angularSpeedDeg * dt) % 360f;

            float targetOnline = (_state == PillVisualState.Online) ? 1f : (_state == PillVisualState.Offline ? 0f : _onlineBlend);
            float targetConn = (_state == PillVisualState.Connecting) ? 1f : 0f;
            float kBlend = 1f - (float)Math.Exp(-dt * 8.5);
            _onlineBlend += (targetOnline - _onlineBlend) * kBlend;
            _connectingBlend += (targetConn - _connectingBlend) * kBlend;

            float targetScale = _isPressed ? 0.955f : (_isHovered && _state != PillVisualState.Connecting ? 1.032f : 1.0f);
            _hoverScale += (targetScale - _hoverScale) * (1f - (float)Math.Exp(-dt * 14.0));

            float springForce = -110f * _bounceScale - 13f * _bounceVel;
            _bounceVel += springForce * dt;
            _bounceScale += _bounceVel * dt;

            float ghostSpeed = (_state == PillVisualState.Connecting) ? 1.55f : (_state == PillVisualState.Online ? 1.08f : 0.72f);
            _ghostTime += dt * ghostSpeed;

            if (_blinkProgress > 0f)
            {
                _blinkProgress += dt / 0.16f;
                if (_blinkProgress >= 1f)
                {
                    _blinkProgress = 0f;
                    _blinkCountdown = (_state == PillVisualState.Online) ? 3.2f : 4.5f;
                }
            }
            else
            {
                _blinkCountdown -= dt;
                if (_blinkCountdown <= 0f)
                {
                    _blinkProgress = 0.001f;
                }
            }

            float kGaze = 1f - (float)Math.Exp(-dt * 12.0);
            _eyeOffsetX += (_gazeTargetX - _eyeOffsetX) * kGaze;
            _eyeOffsetY += (_gazeTargetY - _eyeOffsetY) * kGaze;

            float normGx = _gazeTargetX / 0.056f;
            float normGy = _gazeTargetY / 0.044f;
            float kHead = 1f - (float)Math.Exp(-dt * 7.5);
            _headLeanX += (normGx * 2.2f - _headLeanX) * kHead;
            _headLeanY += (normGy * 1.6f - _headLeanY) * kHead;
            _headLeanTilt += (normGx * 2.8f - _headLeanTilt) * kHead;

            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; _isPressed = false; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _state != PillVisualState.Connecting)
            {
                Focus();
                _isPressed = true;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isPressed = false;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_state != PillVisualState.Connecting && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        private void EnsureOrbThemeCaches()
        {
            if (_themeCacheBuilt && _cachedThemeId == UiTheme.CurrentTheme && _cachedThemeRevision == UiTheme.ThemeRevision) return;

            _cachedThemeId = UiTheme.CurrentTheme;
            _cachedThemeRevision = UiTheme.ThemeRevision;
            _themeCacheBuilt = true;

            ToggleThemePack pack;
            if (_themePacks.TryGetValue(_cachedThemeId, out pack) && pack.Revision != _cachedThemeRevision)
            {
                pack.Dispose();
                _themePacks.Remove(_cachedThemeId);
                pack = null;
            }

            if (pack == null)
            {
                pack = new ToggleThemePack();
                pack.Revision = _cachedThemeRevision;
                int hi = _ctrlPx * 2;
                float ringR = _circleDiam;
                pack.RingOffline = DownsampleRing(ConicCometBuilder.CreateRingBitmap(hi, ringR, 2.7f * _scale, 11.5f * _scale, 0.28f, 0), _ctrlPx);
                pack.RingConnecting = DownsampleRing(ConicCometBuilder.CreateRingBitmap(hi, ringR, 2.9f * _scale, 12.0f * _scale, 0.30f, 1), _ctrlPx);
                pack.RingOnline = DownsampleRing(ConicCometBuilder.CreateRingBitmap(hi, ringR, 2.8f * _scale, 12.0f * _scale, 0.30f, 2), _ctrlPx);
                pack.RingBrushOffline = new TextureBrush(pack.RingOffline, WrapMode.Clamp);
                pack.RingBrushConnecting = new TextureBrush(pack.RingConnecting, WrapMode.Clamp);
                pack.RingBrushOnline = new TextureBrush(pack.RingOnline, WrapMode.Clamp);

                pack.OrbIdleBmp = RenderOrbBitmap(_ctrlPx, _circleDiam, _scale, false);
                pack.OrbHoverBmp = RenderOrbBitmap(_ctrlPx, _circleDiam, _scale, true);

                if (!UiTheme.IsLight)
                {
                    pack.HaloOfflineBmp = RenderHaloBitmap(_ctrlPx, _circleDiam, _scale, UiTheme.OfflineRose, 16);
                    pack.HaloOnlineBmp = RenderHaloBitmap(_ctrlPx, _circleDiam, _scale, UiTheme.OnlineMint, 32);
                    pack.HaloConnBmp = RenderHaloBitmap(_ctrlPx, _circleDiam, _scale, UiTheme.OnlineMint, 24);

                    pack.BakedBgOrbOffline = BakeSteadyBgOrb(_ctrlPx, pack.HaloOfflineBmp, pack.OrbIdleBmp);
                    pack.BakedBgOrbOnline = BakeSteadyBgOrb(_ctrlPx, pack.HaloOnlineBmp, pack.OrbIdleBmp);
                    pack.BakedBgOrbConn = BakeSteadyBgOrb(_ctrlPx, pack.HaloConnBmp, pack.OrbIdleBmp);
                }
                else
                {
                    pack.BakedBgOrbOffline = BakeSteadyBgOrb(_ctrlPx, null, pack.OrbIdleBmp);
                    pack.BakedBgOrbOnline = pack.BakedBgOrbOffline;
                    pack.BakedBgOrbConn = pack.BakedBgOrbOffline;
                }
                _themePacks[_cachedThemeId] = pack;
            }

            _ringOffline = pack.RingOffline;
            _ringConnecting = pack.RingConnecting;
            _ringOnline = pack.RingOnline;
            _ringBrushOffline = pack.RingBrushOffline;
            _ringBrushConnecting = pack.RingBrushConnecting;
            _ringBrushOnline = pack.RingBrushOnline;
            _orbIdleBmp = pack.OrbIdleBmp;
            _orbHoverBmp = pack.OrbHoverBmp;
            _haloOfflineBmp = pack.HaloOfflineBmp;
            _haloOnlineBmp = pack.HaloOnlineBmp;
            _haloConnBmp = pack.HaloConnBmp;
            _bakedBgOrbOffline = pack.BakedBgOrbOffline;
            _bakedBgOrbOnline = pack.BakedBgOrbOnline;
            _bakedBgOrbConn = pack.BakedBgOrbConn;
        }

        private void DisposeOrbThemeCaches()
        {
            foreach (KeyValuePair<WispThemeId, ToggleThemePack> kv in _themePacks)
            {
                if (kv.Value != null) kv.Value.Dispose();
            }
            _themePacks.Clear();
            _ringOffline = null;
            _ringConnecting = null;
            _ringOnline = null;
            _ringBrushOffline = null;
            _ringBrushConnecting = null;
            _ringBrushOnline = null;
            _orbIdleBmp = null;
            _orbHoverBmp = null;
            _haloOfflineBmp = null;
            _haloOnlineBmp = null;
            _haloConnBmp = null;
            _bakedBgOrbOffline = null;
            _bakedBgOrbOnline = null;
            _bakedBgOrbConn = null;
            _themeCacheBuilt = false;
        }

        private static Bitmap BakeSteadyBgOrb(int ctrlPx, Bitmap haloBmp, Bitmap orbBmp)
        {
            Bitmap bmp = new Bitmap(ctrlPx, ctrlPx, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(UiTheme.Background);
                if (haloBmp != null) g.DrawImageUnscaled(haloBmp, 0, 0);
                if (orbBmp != null) g.DrawImageUnscaled(orbBmp, 0, 0);
            }
            return bmp;
        }

        private static Bitmap RenderOrbBitmap(int ctrlPx, float circleDiam, float s, bool hovered)
        {
            Bitmap bmp = new Bitmap(ctrlPx, ctrlPx, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float cx = ctrlPx * 0.5f;
                float cy = ctrlPx * 0.5f;
                RectangleF circleRect = new RectangleF(cx - circleDiam * 0.5f, cy - circleDiam * 0.5f, circleDiam, circleDiam);

                if (UiTheme.IsLight)
                {
                    RectangleF shRect = new RectangleF(circleRect.X - 10f * s, circleRect.Y - 4f * s, circleRect.Width + 20f * s, circleRect.Height + 22f * s);
                    using (GraphicsPath shPath = new GraphicsPath())
                    {
                        shPath.AddEllipse(shRect);
                        using (PathGradientBrush shBrush = new PathGradientBrush(shPath))
                        {
                            shBrush.CenterColor = Color.FromArgb(46, 18, 22, 36);
                            shBrush.SurroundColors = new Color[] { Color.FromArgb(0, 18, 22, 36) };
                            g.FillPath(shBrush, shPath);
                        }
                    }
                }

                Color orbCenter = hovered ? UiTheme.OrbHoverCenter : UiTheme.OrbCenter;
                Color orbEdge = UiTheme.OrbEdge;
                using (GraphicsPath orbPath = new GraphicsPath())
                {
                    orbPath.AddEllipse(circleRect);
                    using (PathGradientBrush orbBrush = new PathGradientBrush(orbPath))
                    {
                        orbBrush.CenterColor = orbCenter;
                        orbBrush.SurroundColors = new Color[] { orbEdge };
                        g.FillPath(orbBrush, orbPath);
                    }
                    using (Pen baseTrack = new Pen(UiTheme.OrbBaseTrack, 1.2f * s))
                    {
                        g.DrawEllipse(baseTrack, circleRect);
                    }
                }
            }
            return bmp;
        }

        private static Bitmap RenderHaloBitmap(int ctrlPx, float circleDiam, float s, Color accent, int centerAlpha)
        {
            Bitmap bmp = new Bitmap(ctrlPx, ctrlPx, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float cx = ctrlPx * 0.5f;
                float cy = ctrlPx * 0.5f;
                float haloExpand = 22f * s;
                float d = circleDiam + haloExpand * 2f;
                RectangleF haloRect = new RectangleF(cx - d * 0.5f, cy - d * 0.5f, d, d);
                using (GraphicsPath haloPath = new GraphicsPath())
                {
                    haloPath.AddEllipse(haloRect);
                    using (PathGradientBrush pgb = new PathGradientBrush(haloPath))
                    {
                        pgb.CenterColor = Color.FromArgb(centerAlpha, accent);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, accent) };
                        g.FillPath(pgb, haloPath);
                    }
                }
            }
            return bmp;
        }

        private void DrawScaledLayer(Graphics g, Bitmap bmp, float scale, float alpha)
        {
            if (bmp == null || alpha <= 0.01f) return;

            if (Math.Abs(scale - 1.0f) < 0.002f && alpha >= 0.99f)
            {
                g.DrawImageUnscaled(bmp, 0, 0);
                return;
            }

            float drawSize = _ctrlPx * scale;
            float offset = (Width - drawSize) * 0.5f;
            Rectangle dest = new Rectangle(
                (int)Math.Round(offset),
                (int)Math.Round(offset),
                (int)Math.Round(drawSize),
                (int)Math.Round(drawSize));

            g.InterpolationMode = (Math.Abs(scale - 1.0f) < 0.002f) ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            if (alpha >= 0.99f)
            {
                g.DrawImage(bmp, dest);
            }
            else
            {
                _fadeCm.Matrix33 = alpha;
                _fadeIa.SetColorMatrix(_fadeCm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                g.DrawImage(bmp, dest, 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, _fadeIa);
            }
        }

        private void DrawRingWithAlpha(Graphics g, Bitmap ringBmp, TextureBrush ringBrush, float scale, float alpha)
        {
            if (ringBmp == null || alpha <= 0.01f) return;

            float cx = Width * 0.5f;
            float cy = Height * 0.5f;

            if (alpha >= 0.99f && ringBrush != null && _ringAnnulusPath != null)
            {
                _ringMatrix.Reset();
                _ringMatrix.Translate(cx, cy);
                _ringMatrix.Rotate(_orbitAngleDeg);
                if (Math.Abs(scale - 1.0f) >= 0.002f) _ringMatrix.Scale(scale, scale);
                _ringMatrix.Translate(-cx, -cy);
                ringBrush.Transform = _ringMatrix;
                g.FillPath(ringBrush, _ringAnnulusPath);
                return;
            }

            float drawSize = Width * scale;
            float half = drawSize * 0.5f;

            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(_orbitAngleDeg);
            g.InterpolationMode = InterpolationMode.Bilinear;

            _fadeCm.Matrix33 = alpha;
            _fadeIa.SetColorMatrix(_fadeCm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            Rectangle dest = new Rectangle(
                (int)Math.Round(-half),
                (int)Math.Round(-half),
                (int)Math.Round(drawSize),
                (int)Math.Round(drawSize));
            g.DrawImage(ringBmp, dest, 0, 0, ringBmp.Width, ringBmp.Height, GraphicsUnit.Pixel, _fadeIa);

            g.Restore(st);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(UiTheme.Background);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            EnsureOrbThemeCaches();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float cx = Width * 0.5f;
            float cy = Height * 0.5f;
            float scale = _hoverScale + _bounceScale * 0.05f;
            float baseWeight = 1.0f - _connectingBlend;

            bool steadyUnscaled = !_isHovered && Math.Abs(scale - 1.0f) < 0.002f;
            Bitmap steadyBg = null;
            if (steadyUnscaled)
            {
                if (_connectingBlend <= 0.01f && _onlineBlend <= 0.01f)
                {
                    steadyBg = _bakedBgOrbOffline;
                }
                else if (_connectingBlend <= 0.01f && _onlineBlend >= 0.99f)
                {
                    steadyBg = _bakedBgOrbOnline;
                }
                else if (_connectingBlend >= 0.99f)
                {
                    steadyBg = _bakedBgOrbConn;
                }
            }

            if (steadyBg != null)
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(steadyBg, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
            }
            else
            {
                g.Clear(UiTheme.Background);
                if (!UiTheme.IsLight)
                {
                    if (baseWeight > 0.01f)
                    {
                        DrawScaledLayer(g, _haloOfflineBmp, scale, baseWeight * (1.0f - _onlineBlend));
                        DrawScaledLayer(g, _haloOnlineBmp, scale, baseWeight * _onlineBlend);
                    }
                    if (_connectingBlend > 0.01f)
                    {
                        DrawScaledLayer(g, _haloConnBmp, scale, _connectingBlend);
                    }
                }
                DrawScaledLayer(g, _isHovered ? _orbHoverBmp : _orbIdleBmp, scale, 1.0f);
            }

            // Cached conic comet rings via annular TextureBrush FillPath
            if (baseWeight > 0.01f)
            {
                DrawRingWithAlpha(g, _ringOffline, _ringBrushOffline, scale, baseWeight * (1.0f - _onlineBlend));
                DrawRingWithAlpha(g, _ringOnline, _ringBrushOnline, scale, baseWeight * _onlineBlend);
            }
            if (_connectingBlend > 0.01f)
            {
                DrawRingWithAlpha(g, _ringConnecting, _ringBrushConnecting, scale, _connectingBlend);
            }

            // Richly animated WISP ghost
            float floatAmp = 1.6f + 1.8f * _onlineBlend + 1.1f * _connectingBlend;
            float floatY = (float)Math.Sin(_ghostTime * 2.15f) * floatAmp;
            float driftX = (float)Math.Sin(_ghostTime * 1.05f) * 1.2f;
            float tiltDeg = (float)Math.Sin(_ghostTime * 1.5f) * (2.6f + 1.4f * _onlineBlend);
            float breathAmp = 0.018f + 0.012f * _onlineBlend;
            float scaleY = 1.0f + (float)Math.Sin(_ghostTime * 2.15f + 0.7f) * breathAmp;
            float scaleX = 1.0f / scaleY;
            float waveAmp = 0.012f + 0.013f * _onlineBlend + 0.016f * _connectingBlend;

            float eyeOpen = 1.0f;
            if (_blinkProgress > 0f)
            {
                eyeOpen = 1.0f - 0.90f * (float)Math.Sin(_blinkProgress * Math.PI);
            }

            Color ghostBody = GraphicsHelper.LerpColor(
                Color.FromArgb(245, 245, 247),
                Color.FromArgb(240, 255, 250),
                _onlineBlend * (1f - _connectingBlend));
            Color eyeCol = Color.FromArgb(18, 18, 22);

            float ghostSize = 52f * _scale * scale;
            WispGhostVector.DrawAnimatedGhost(
                g,
                cx + (driftX + _headLeanX) * _scale,
                cy + (floatY + _headLeanY) * _scale,
                ghostSize,
                ghostBody,
                eyeCol,
                false,
                0f,
                _ghostTime * 3.8f,
                waveAmp,
                tiltDeg + _headLeanTilt,
                scaleX,
                scaleY,
                eyeOpen,
                _eyeOffsetX,
                _eyeOffsetY,
                _equippedCosmetic,
                UiTheme.StateAccent);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeOrbThemeCaches();
                _fadeIa.Dispose();
                _ringMatrix.Dispose();
                if (_ringAnnulusPath != null) { _ringAnnulusPath.Dispose(); _ringAnnulusPath = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class WispProfileSlider : Control
    {
        private int _minimum;
        private int _maximum;
        private int _value;
        private float _displayValue;
        private bool _isOnline;
        private bool _isDragging;
        private bool _isHovered;

        private Font _tickFont;
        private Font _activeTickFont;

        public event EventHandler ValueChanged;
        public event EventHandler ValueCommitted;

        public WispProfileSlider()
        {
            _minimum = 1;
            _maximum = 14;
            _value = 1;
            _displayValue = 1f;

            _tickFont = UiFonts.CreateSmall(8.2f, false);
            _activeTickFont = UiFonts.CreateSmall(8.4f, true);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(284, 54);
            Cursor = Cursors.Hand;
        }

        public int Minimum
        {
            get { return _minimum; }
            set { _minimum = value; if (_maximum < _minimum) _maximum = _minimum; Value = _value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _maximum; }
            set { _maximum = Math.Max(_minimum, value); Value = _value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
                if (_value != clamped)
                {
                    _value = clamped;
                    if (_isDragging) _displayValue = clamped;
                    Invalidate();
                    OnValueChanged(EventArgs.Empty);
                }
            }
        }

        public void SetInitialValue(int value)
        {
            int clamped = Math.Max(_minimum, Math.Min(_maximum, value));
            _value = clamped;
            _displayValue = clamped;
            Invalidate();
        }

        public bool IsOnline
        {
            get { return _isOnline; }
            set { if (_isOnline != value) { _isOnline = value; Invalidate(); } }
        }

        public bool StepAnimation(float dt)
        {
            float diff = _value - _displayValue;
            if (Math.Abs(diff) < 0.005f)
            {
                if (_displayValue != _value) { _displayValue = _value; Invalidate(); return true; }
                return false;
            }
            float k = 1f - (float)Math.Exp(-dt * 18.0);
            _displayValue += diff * k;
            Invalidate();
            return true;
        }

        protected virtual void OnValueChanged(EventArgs e)
        {
            EventHandler handler = ValueChanged;
            if (handler != null) handler(this, e);
        }

        protected virtual void OnValueCommitted(EventArgs e)
        {
            EventHandler handler = ValueCommitted;
            if (handler != null) handler(this, e);
        }

        private float TrackLeft { get { return 12f; } }
        private float TrackRight { get { return Math.Max(TrackLeft + 10f, Width - 12f); } }
        private float TrackY { get { return 16f; } }

        private int ValueFromX(int x)
        {
            if (_maximum <= _minimum) return _minimum;
            float ratio = GraphicsHelper.Clamp01((x - TrackLeft) / (TrackRight - TrackLeft));
            return _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
        }

        private float XFromFloatValue(float val)
        {
            if (_maximum <= _minimum) return TrackLeft;
            float ratio = (val - _minimum) / (_maximum - _minimum);
            return TrackLeft + GraphicsHelper.Clamp01(ratio) * (TrackRight - TrackLeft);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right ||
                keyData == Keys.Home || keyData == Keys.End)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Focus();
                _isDragging = true;
                Value = ValueFromX(e.X);
                _displayValue = Value;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging) Value = ValueFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                Value = ValueFromX(e.X);
                _displayValue = Value;
                Invalidate();
                OnValueCommitted(EventArgs.Empty);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int delta = e.Delta > 0 ? 1 : -1;
            int next = Math.Max(_minimum, Math.Min(_maximum, _value + delta));
            if (next != _value)
            {
                Value = next;
                OnValueCommitted(EventArgs.Empty);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int next = _value;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) next = Math.Max(_minimum, _value - 1);
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) next = Math.Min(_maximum, _value + 1);
            else if (e.KeyCode == Keys.Home) next = _minimum;
            else if (e.KeyCode == Keys.End) next = _maximum;
            else return;

            e.Handled = true;
            if (next != _value)
            {
                Value = next;
                OnValueCommitted(EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float left = TrackLeft;
            float right = TrackRight;
            float trackH = 4f;
            float trackTop = TrackY - trackH * 0.5f;
            float thumbX = XFromFloatValue(_displayValue);

            Color gradStart = _isOnline
                ? (UiTheme.IsLight ? Color.FromArgb(14, 168, 122) : UiTheme.OnlineMint)
                : (UiTheme.IsLight ? Color.FromArgb(90, 109, 240) : UiTheme.IrisBlue);
            Color gradEnd = _isOnline
                ? (UiTheme.IsLight ? Color.FromArgb(42, 212, 143) : UiTheme.IrisGreen)
                : (UiTheme.IsLight ? Color.FromArgb(143, 82, 255) : UiTheme.IrisViolet);

            RectangleF bgRect = new RectangleF(left, trackTop, right - left, trackH);
            using (GraphicsPath bgPath = GraphicsHelper.CreateRoundedRect(bgRect, trackH * 0.5f))
            using (SolidBrush bgBrush = new SolidBrush(UiTheme.SliderTrackBg))
            {
                g.FillPath(bgBrush, bgPath);
            }

            float actW = thumbX - left;
            if (actW > 2f && _maximum > _minimum)
            {
                RectangleF actRect = new RectangleF(left, trackTop, Math.Min(right - left, actW), trackH);
                using (GraphicsPath actPath = GraphicsHelper.CreateRoundedRect(actRect, trackH * 0.5f))
                using (LinearGradientBrush actBrush = new LinearGradientBrush(
                    new PointF(left - 1f, TrackY),
                    new PointF(right + 1f, TrackY),
                    gradStart,
                    gradEnd))
                {
                    g.FillPath(actBrush, actPath);
                }
            }

            using (SolidBrush mutedBrush = new SolidBrush(UiTheme.TextWhisper))
            using (SolidBrush activeTextBrush = new SolidBrush(UiTheme.TextPrimary))
            using (SolidBrush tickDim = new SolidBrush(UiTheme.SliderTickDim))
            using (SolidBrush tickLit = new SolidBrush(gradEnd))
            {
                for (int v = _minimum; v <= _maximum; v++)
                {
                    float tx = XFromFloatValue(v);
                    bool passed = v <= _value;
                    float tickTop = TrackY + 11f;
                    bool showLabel = ShouldShowLabel(v);

                    if (showLabel)
                    {
                        g.FillRectangle(passed ? tickLit : tickDim, tx - 0.75f, tickTop, 1.5f, 5f);
                        string label = v.ToString();
                        bool isCurrent = (v == _value);
                        Font f = isCurrent ? _activeTickFont : _tickFont;
                        SizeF sz = g.MeasureString(label, f);
                        g.DrawString(label, f, isCurrent ? activeTextBrush : mutedBrush, tx - sz.Width * 0.5f, tickTop + 7f);
                    }
                    else
                    {
                        g.FillEllipse(passed ? tickLit : tickDim, tx - 1.2f, tickTop + 1.5f, 2.4f, 2.4f);
                    }
                }
            }

            if (_isHovered || _isDragging)
            {
                float haloR = 13f;
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(44, gradEnd)))
                {
                    g.FillEllipse(halo, thumbX - haloR, TrackY - haloR, haloR * 2f, haloR * 2f);
                }
            }

            float thumbR = 8f;
            RectangleF thumbRect = new RectangleF(thumbX - thumbR, TrackY - thumbR, thumbR * 2f, thumbR * 2f);
            using (SolidBrush fill = new SolidBrush(Color.White))
            using (Pen border = new Pen(gradEnd, 2.4f))
            {
                g.FillEllipse(fill, thumbRect);
                g.DrawEllipse(border, thumbRect);
            }
        }

        private bool ShouldShowLabel(int v)
        {
            if (v == _minimum || v == _maximum) return true;
            if (_minimum == 1 && _maximum == 14) return v == 4 || v == 7 || v == 10;
            int span = _maximum - _minimum;
            if (span <= 6) return true;
            int step = Math.Max(2, (int)Math.Ceiling(span / 4.0));
            return ((v - _minimum) % step == 0) && (_maximum - v >= 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_tickFont != null) { _tickFont.Dispose(); _tickFont = null; }
                if (_activeTickFont != null) { _activeTickFont.Dispose(); _activeTickFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public enum WindowGlyphKind
    {
        Minimize,
        Close,
        Settings,
        Back
    }

    public class DarkWindowButton : Control
    {
        private WindowGlyphKind _glyph;
        private bool _isHovered;
        private bool _isPressed;
        private float _gearAngle;
        private float _hoverAlpha;

        public DarkWindowButton(WindowGlyphKind glyph)
        {
            _glyph = glyph;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = UiScale.Sz(30, 30);
            Cursor = Cursors.Hand;
        }

        public bool StepAnimation(float dt)
        {
            bool changed = false;
            float targetHover = _isHovered ? 1f : 0f;
            float diffH = targetHover - _hoverAlpha;
            if (Math.Abs(diffH) > 0.005f)
            {
                _hoverAlpha += diffH * (1f - (float)Math.Exp(-dt * 15.0));
                changed = true;
            }
            else if (_hoverAlpha != targetHover)
            {
                _hoverAlpha = targetHover;
                changed = true;
            }

            if (_glyph == WindowGlyphKind.Settings)
            {
                float target = _isHovered ? 45f : 0f;
                float diff = target - _gearAngle;
                if (Math.Abs(diff) > 0.2f)
                {
                    _gearAngle += diff * (1f - (float)Math.Exp(-dt * 12.0));
                    changed = true;
                }
                else if (_gearAngle != target)
                {
                    _gearAngle = target;
                    changed = true;
                }
            }

            if (changed) Invalidate();
            return changed;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; _isPressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { _isPressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _isPressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float blend = _isPressed ? 1.0f : _hoverAlpha;
            float s = UiScale.Factor;
            if (blend > 0.02f)
            {
                Color bgBase;
                if (_glyph == WindowGlyphKind.Close)
                {
                    bgBase = UiTheme.IsLight
                        ? (_isPressed ? Color.FromArgb(245, 200, 206) : Color.FromArgb(250, 222, 226))
                        : (_isPressed ? Color.FromArgb(84, 28, 36) : Color.FromArgb(62, 24, 30));
                }
                else
                {
                    bgBase = _isPressed ? UiTheme.ThumbBg : UiTheme.SurfaceElevated;
                }
                int a = (int)Math.Round(blend * 255f);
                float p = 2f * s;
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(a, bgBase)))
                {
                    g.FillEllipse(brush, p, p, Width - p * 2f - 1f, Height - p * 2f - 1f);
                }
            }

            Color fgTarget = (_glyph == WindowGlyphKind.Close)
                ? (UiTheme.IsLight ? Color.FromArgb(201, 42, 56) : Color.FromArgb(255, 130, 145))
                : UiTheme.TextPrimary;
            Color fg = GraphicsHelper.LerpColor(UiTheme.TextMuted, fgTarget, _hoverAlpha);

            float cx = Width * 0.5f;
            float cy = Height * 0.5f;
            using (Pen pen = new Pen(fg, 1.5f * s))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (_glyph == WindowGlyphKind.Minimize)
                {
                    g.DrawLine(pen, cx - 5f * s, cy, cx + 5f * s, cy);
                }
                else if (_glyph == WindowGlyphKind.Close)
                {
                    float d = 4.2f * s;
                    g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d);
                    g.DrawLine(pen, cx + d, cy - d, cx - d, cy + d);
                }
                else if (_glyph == WindowGlyphKind.Back)
                {
                    g.DrawLine(pen, cx - 4.5f * s, cy, cx + 4.5f * s, cy);
                    g.DrawLine(pen, cx - 4.5f * s, cy, cx - 0.5f * s, cy - 4.0f * s);
                    g.DrawLine(pen, cx - 4.5f * s, cy, cx - 0.5f * s, cy + 4.0f * s);
                }
                else
                {
                    // Precision 8-tooth gear icon
                    GraphicsState st = g.Save();
                    g.TranslateTransform(cx, cy);
                    g.RotateTransform(_gearAngle);
                    float rIn = 4.5f * s;
                    float rOut = 6.7f * s;
                    for (int i = 0; i < 8; i++)
                    {
                        double rad = i * Math.PI / 4.0;
                        float x1 = (float)Math.Cos(rad) * rIn;
                        float y1 = (float)Math.Sin(rad) * rIn;
                        float x2 = (float)Math.Cos(rad) * rOut;
                        float y2 = (float)Math.Sin(rad) * rOut;
                        g.DrawLine(pen, x1, y1, x2, y2);
                    }
                    float rBody = 4.4f * s;
                    float rHub = 1.7f * s;
                    g.DrawEllipse(pen, -rBody, -rBody, rBody * 2f, rBody * 2f);
                    g.DrawEllipse(pen, -rHub, -rHub, rHub * 2f, rHub * 2f);
                    g.Restore(st);
                }
            }
        }
    }

    public class ThemeSegmentedSwitch : Control
    {
        private bool _isLightSelected;
        private float _thumbPos;
        private Font _font;
        private string _leftLabel = "Тёмная";
        private string _rightLabel = "Светлая";

        public event EventHandler ThemeChanged;

        public ThemeSegmentedSwitch()
        {
            _font = UiFonts.CreateText(8.6f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = UiScale.Sz(166, 30);
            Cursor = Cursors.Hand;
        }

        public void SetLabels(string leftLabel, string rightLabel)
        {
            _leftLabel = leftLabel ?? string.Empty;
            _rightLabel = rightLabel ?? string.Empty;
            Invalidate();
        }

        public bool IsLightSelected
        {
            get { return _isLightSelected; }
            set
            {
                if (_isLightSelected != value)
                {
                    _isLightSelected = value;
                    Invalidate();
                }
            }
        }

        public void SetInitialState(bool isLight)
        {
            _isLightSelected = isLight;
            _thumbPos = isLight ? 1f : 0f;
            Invalidate();
        }

        public bool StepAnimation(float dt)
        {
            float target = _isLightSelected ? 1f : 0f;
            float diff = target - _thumbPos;
            if (Math.Abs(diff) < 0.004f)
            {
                if (_thumbPos != target) { _thumbPos = target; Invalidate(); return true; }
                return false;
            }
            _thumbPos += diff * (1f - (float)Math.Exp(-dt * 16.0));
            Invalidate();
            return true;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                bool nextLight = e.X >= Width * 0.5f;
                if (nextLight != _isLightSelected)
                {
                    _isLightSelected = nextLight;
                    Invalidate();
                    EventHandler handler = ThemeChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color trackBg = UiTheme.TrackBg;
            Color trackBorder = UiTheme.SurfaceBorder;
            Color thumbBg = UiTheme.ThumbBg;
            Color baseThumbBorder = UiTheme.SurfaceBorderStrong;
            Color accent = UiTheme.StateAccent;
            Color thumbBorder = GraphicsHelper.LerpColor(baseThumbBorder, accent, UiTheme.IsLight ? 0.38f : 0.44f);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            RectangleF trackRect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath trackPath = GraphicsHelper.CreateRoundedRect(trackRect, 9f * s))
            using (SolidBrush tb = new SolidBrush(trackBg))
            using (Pen tp = new Pen(trackBorder, penW))
            {
                g.FillPath(tb, trackPath);
                g.DrawPath(tp, trackPath);
            }

            float pad = 3f * s;
            float segW = (Width - pad * 2f) * 0.5f;
            float thumbX = pad + _thumbPos * segW;
            RectangleF thumbRect = new RectangleF(thumbX, pad, segW - 1f, Height - pad * 2f - 1f);
            using (GraphicsPath thumbPath = GraphicsHelper.CreateRoundedRect(thumbRect, 7f * s))
            using (SolidBrush thBrush = new SolidBrush(thumbBg))
            using (Pen thPen = new Pen(thumbBorder, penW))
            {
                g.FillPath(thBrush, thumbPath);
                g.DrawPath(thPen, thumbPath);
            }

            RectangleF leftRect = new RectangleF(pad, 0f, segW, Height);
            RectangleF rightRect = new RectangleF(pad + segW, 0f, segW, Height);
            Color darkTxtCol = !_isLightSelected ? UiTheme.TextPrimary : UiTheme.TextMuted;
            Color lightTxtCol = _isLightSelected ? UiTheme.TextPrimary : UiTheme.TextMuted;

            using (StringFormat sf = new StringFormat())
            using (SolidBrush b1 = new SolidBrush(darkTxtCol))
            using (SolidBrush b2 = new SolidBrush(lightTxtCol))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(_leftLabel, _font, b1, leftRect, sf);
                g.DrawString(_rightLabel, _font, b2, rightRect, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public class WispThemePicker : Control
    {
        private readonly string[] _labels = new string[] { "Dark", "Light", "Abyss", "Ember" };
        private int _selectedIndex;
        private float _thumbPos;
        private int _hoverIndex = -1;
        private Font _font;

        public event EventHandler SelectedThemeChanged;

        public WispThemeId SelectedTheme
        {
            get { return (WispThemeId)_selectedIndex; }
        }

        public WispThemePicker()
        {
            _font = UiFonts.CreateText(8.0f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = UiScale.Sz(284, 32);
        }

        public void SetLabels(string dark, string light, string abyss, string ember)
        {
            _labels[0] = dark;
            _labels[1] = light;
            _labels[2] = abyss;
            _labels[3] = ember;
            Invalidate();
        }

        public void SetInitialTheme(WispThemeId theme)
        {
            _selectedIndex = (int)theme;
            if (_selectedIndex < 0 || _selectedIndex > 3) _selectedIndex = 0;
            _thumbPos = _selectedIndex;
            Invalidate();
        }

        public void AnimateFrame(float dt)
        {
            float target = _selectedIndex;
            if (Math.Abs(target - _thumbPos) > 0.002f)
            {
                float k = 1f - (float)Math.Exp(-dt * 18.0);
                _thumbPos += (target - _thumbPos) * k;
                if (Math.Abs(target - _thumbPos) <= 0.002f) _thumbPos = target;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitSegment(e.X);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitSegment(e.X);
            if (idx >= 0 && idx <= 3 && idx != _selectedIndex)
            {
                _selectedIndex = idx;
                Invalidate();
                EventHandler h = SelectedThemeChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private int HitSegment(int x)
        {
            float pad = 3f * UiScale.Factor;
            float segW = (Width - pad * 2f) / 4f;
            if (segW <= 1f) return 0;
            int idx = (int)Math.Floor((x - pad) / segW);
            if (idx < 0) idx = 0;
            if (idx > 3) idx = 3;
            return idx;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            Color trackBg = UiTheme.TrackBg;
            Color trackBorder = UiTheme.SurfaceBorder;
            Color thumbBg = UiTheme.ThumbBg;
            Color accent = UiTheme.StateAccent;
            Color thumbBorder = GraphicsHelper.LerpColor(UiTheme.SurfaceBorderStrong, accent, UiTheme.IsLight ? 0.35f : 0.42f);

            RectangleF trackRect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath trackPath = GraphicsHelper.CreateRoundedRect(trackRect, 9f * s))
            using (SolidBrush tb = new SolidBrush(trackBg))
            using (Pen tp = new Pen(trackBorder, penW))
            {
                g.FillPath(tb, trackPath);
                g.DrawPath(tp, trackPath);
            }

            float pad = 3f * s;
            float segW = (Width - pad * 2f) / 4f;
            float thumbX = pad + _thumbPos * segW;
            RectangleF thumbRect = new RectangleF(thumbX, pad, segW - 1f, Height - pad * 2f - 1f);
            using (GraphicsPath thumbPath = GraphicsHelper.CreateRoundedRect(thumbRect, 6.5f * s))
            using (SolidBrush thb = new SolidBrush(thumbBg))
            using (Pen thp = new Pen(thumbBorder, penW))
            {
                g.FillPath(thb, thumbPath);
                g.DrawPath(thp, thumbPath);
            }

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;

                for (int i = 0; i < 4; i++)
                {
                    RectangleF r = new RectangleF(pad + i * segW, 0f, segW, Height);
                    Color tc = (i == _selectedIndex)
                        ? UiTheme.TextPrimary
                        : (i == _hoverIndex ? UiTheme.TextSecondary : UiTheme.TextMuted);
                    using (SolidBrush b = new SolidBrush(tc))
                    {
                        g.DrawString(_labels[i], _font, b, r, sf);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public class WispWardrobeStrip : Control
    {
        private static readonly GhostCosmeticId[] Slots = new[]
        {
            GhostCosmeticId.None,
            GhostCosmeticId.Horns,
            GhostCosmeticId.Halo,
            GhostCosmeticId.Bucket,
            GhostCosmeticId.Banana,
            GhostCosmeticId.Cone,
            GhostCosmeticId.StrawHat,
            GhostCosmeticId.Duck,
            GhostCosmeticId.GitHub
        };

        private const int MysteryCount = 7;
        private const int TotalTileCount = 9 + MysteryCount;
        private const int Cols = 4;
        private float GapX { get { return 6f * _scale; } }
        private float GapY { get { return 6f * _scale; } }
        private float TileHeight { get { return (float)UiScale.Px(60); } }
        private float TopPad { get { return 2f * _scale; } }
        private float BottomPad { get { return 2f * _scale; } }
        private float ScrollbarReserve { get { return 7f * _scale; } }
        private readonly float _scale;

        private WispProgressState _progress;
        private int _hoverIndex = -1;
        private float _scrollY;
        private float _targetScrollY;
        private float _holoPhase;
        private float _holoInvalidateAccum;
        private Font _labelFont;
        private Font _lockFont;
        private Font _mysteryQFont;
        private StringFormat _centerSf;

        private Bitmap[] _tileNormalCache = new Bitmap[TotalTileCount];
        private Bitmap _tileHoverCache;
        private int _tileHoverCacheIndex = -1;
        private Bitmap _holoIconCache;
        private int _cacheTileW = -1;
        private int _cacheTileH = -1;
        private int _cacheThemeSig;
        private bool _cacheLang;
        private GhostCosmeticId _cacheEquipped = (GhostCosmeticId)(-1);
        private int _cacheUnlockedMask = -1;
        private bool _cacheHoloUnlocked;

        public int HoveredIndex { get { return _hoverIndex; } }
        public bool IsHoveredMystery { get { return _hoverIndex >= Slots.Length && _hoverIndex < TotalTileCount; } }

        public bool IsScrolling { get { return Math.Abs(_targetScrollY - _scrollY) > 0.20f; } }
        public bool CanScrollUp { get { return _targetScrollY > 0.5f; } }
        public bool CanScrollDown { get { return _targetScrollY < MaxScrollY - 0.5f; } }

        private float MaxScrollY
        {
            get
            {
                int rows = (TotalTileCount + Cols - 1) / Cols;
                float contentH = TopPad + rows * TileHeight + Math.Max(0, rows - 1) * GapY + BottomPad;
                return Math.Max(0f, contentH - Height);
            }
        }

        public GhostCosmeticId HoveredCosmetic
        {
            get
            {
                if (_hoverIndex >= 0 && _hoverIndex < Slots.Length)
                    return Slots[_hoverIndex];
                return GhostCosmeticId.None;
            }
        }

        public event EventHandler CosmeticSelected;
        public event EventHandler HoveredSlotChanged;
        public event EventHandler ScrollStateChanged;
        public event EventHandler ScrollStarted;

        public WispWardrobeStrip()
        {
            _scale = UiScale.Factor;
            _labelFont = UiFonts.CreateSmall(6.8f, true);
            _lockFont = UiFonts.CreateSmall(6.4f, true);
            _mysteryQFont = UiFonts.CreateDisplay(12.5f, true);
            _centerSf = new StringFormat();
            _centerSf.Alignment = StringAlignment.Center;
            _centerSf.LineAlignment = StringAlignment.Center;
            _centerSf.Trimming = StringTrimming.EllipsisCharacter;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Size = UiScale.Sz(284, 130);
        }

        public void BindProgress(WispProgressState progress)
        {
            _progress = progress;
            Invalidate();
        }

        public void ApplyExternalWheelDelta(int delta)
        {
            if (delta == 0 || MaxScrollY <= 0.5f) return;
            float step = -(delta / 120f) * (TileHeight + GapY);
            SetTargetScroll(_targetScrollY + step);
        }

        public void ScrollByRows(int rowDelta)
        {
            if (rowDelta == 0 || MaxScrollY <= 0.5f) return;
            SetTargetScroll(_targetScrollY + rowDelta * (TileHeight + GapY));
        }

        private void SetTargetScroll(float next)
        {
            float clamped = Math.Max(0f, Math.Min(MaxScrollY, next));
            if (Math.Abs(clamped - _targetScrollY) > 0.1f)
            {
                bool wasCanUp = CanScrollUp;
                bool wasCanDown = CanScrollDown;
                bool wasScrolling = IsScrolling;

                _targetScrollY = clamped;

                bool isScrollingNow = IsScrolling;
                if (!wasScrolling && isScrollingNow)
                {
                    EventHandler ss = ScrollStarted;
                    if (ss != null) ss(this, EventArgs.Empty);
                }
                if (CanScrollUp != wasCanUp || CanScrollDown != wasCanDown || isScrollingNow != wasScrolling)
                {
                    EventHandler sh = ScrollStateChanged;
                    if (sh != null) sh(this, EventArgs.Empty);
                }
                if (!wasScrolling)
                {
                    Invalidate();
                }
            }
        }

        public void SetScrollForPreview(float scrollY, float holoPhase)
        {
            float clamped = Math.Max(0f, Math.Min(MaxScrollY, scrollY));
            _scrollY = clamped;
            _targetScrollY = clamped;
            _holoPhase = holoPhase;
            Invalidate();
        }

        public void StepAnimation(float dt)
        {
            _holoPhase = (_holoPhase + dt * 1.35f) % 6.2831853f;
            bool needRepaint = false;

            if (IsScrolling)
            {
                float alpha = 1f - (float)Math.Exp(-18.0 * dt);
                _scrollY += (_targetScrollY - _scrollY) * alpha;
                if (Math.Abs(_targetScrollY - _scrollY) <= 0.20f)
                {
                    _scrollY = _targetScrollY;
                    try
                    {
                        if (IsHandleCreated)
                        {
                            Point pt = PointToClient(Cursor.Position);
                            if (ClientRectangle.Contains(pt))
                            {
                                int nextHover = HitTile(pt.X, pt.Y);
                                if (nextHover != _hoverIndex)
                                {
                                    _hoverIndex = nextHover;
                                    EventHandler hh = HoveredSlotChanged;
                                    if (hh != null) hh(this, EventArgs.Empty);
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                    EventHandler sh = ScrollStateChanged;
                    if (sh != null) sh(this, EventArgs.Empty);
                }
                needRepaint = true;
            }
            else if (IsAnimatedTileVisible())
            {
                _holoInvalidateAccum += dt;
                if (_holoInvalidateAccum >= 0.033f)
                {
                    _holoInvalidateAccum = 0f;
                    needRepaint = true;
                }
            }

            if (needRepaint)
            {
                Invalidate();
            }
        }

        private bool IsAnimatedTileVisible()
        {
            for (int i = 0; i < TotalTileCount; i++)
            {
                bool isAnimated = (i < Slots.Length)
                    ? WispCosmeticsRenderer.IsExclusive(Slots[i])
                    : (i - Slots.Length >= 4);
                if (!isAnimated) continue;
                int r = i / Cols;
                float ty = TopPad + r * (TileHeight + GapY) - _scrollY;
                if (ty + TileHeight >= 0f && ty <= Height) return true;
            }
            return false;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            ApplyExternalWheelDelta(e.Delta);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTile(e.X, e.Y);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
                EventHandler h = HoveredSlotChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
                EventHandler h = HoveredSlotChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _progress == null) return;
            int idx = HitTile(e.X, e.Y);
            if (idx < 0 || idx >= Slots.Length) return;
            GhostCosmeticId id = Slots[idx];
            if (_progress.Equip(id))
            {
                Invalidate();
                EventHandler h = CosmeticSelected;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private int HitTile(int x, int y)
        {
            float gridW = Width - ScrollbarReserve;
            if (x < 0 || x >= gridW || y < 0 || y >= Height) return -1;
            float tileW = (gridW - GapX * (Cols - 1)) / Cols;
            float contentY = y + _scrollY;
            for (int i = 0; i < TotalTileCount; i++)
            {
                int r = i / Cols;
                int c = i % Cols;
                float tx = c * (tileW + GapX);
                float ty = TopPad + r * (TileHeight + GapY);
                if (x >= tx && x <= tx + tileW && contentY >= ty && contentY <= ty + TileHeight)
                    return i;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float gridW = Width - ScrollbarReserve;
            float tileW = (gridW - GapX * (Cols - 1)) / Cols;
            int tileWInt = Math.Max(1, (int)Math.Round(tileW));
            int tileHInt = (int)TileHeight;
            Color accent = UiTheme.StateAccent;
            GhostCosmeticId equipped = _progress != null ? _progress.EquippedCosmetic : GhostCosmeticId.None;

            int unlockedMask = 0;
            for (int si = 0; si < Slots.Length; si++)
            {
                if (_progress == null || _progress.IsUnlocked(Slots[si]))
                {
                    unlockedMask |= (1 << si);
                }
            }
            bool holoUnlocked = (unlockedMask & (1 << 8)) != 0;

            EnsureTileCaches(tileWInt, tileHInt, accent, equipped, unlockedMask, holoUnlocked);

            for (int i = 0; i < TotalTileCount; i++)
            {
                int r = i / Cols;
                int c = i % Cols;
                float tx = c * (tileW + GapX);
                float ty = TopPad + r * (TileHeight + GapY) - _scrollY;
                if (ty + TileHeight < -2f || ty > Height + 2f) continue;

                int drawX = (int)Math.Round(tx);
                int drawY = (int)Math.Round(ty);
                bool hovered = (i == _hoverIndex);

                if (i >= Slots.Length)
                {
                    int mysteryIdx = i - Slots.Length;
                    if (mysteryIdx >= 4)
                    {
                        float s = _scale;
                        RectangleF tileRect = new RectangleF(drawX + 0.5f, drawY + 0.5f, tileWInt - 1f, tileHInt - 1f);
                        RectangleF iconRect = new RectangleF(drawX + 6f * s, drawY + 5f * s, tileWInt - 12f * s, 34f * s);
                        RectangleF nameRect = new RectangleF(drawX + 2f * s, drawY + TileHeight - 18f * s, tileWInt - 4f * s, 14f * s);
                        DrawMysteryTile(g, mysteryIdx, tileRect, iconRect, nameRect, hovered, _holoPhase, _mysteryQFont, _labelFont, _centerSf, s);
                        continue;
                    }

                    Bitmap cachedMystery = GetStaticTileBitmap(i, hovered, tileWInt, tileHInt, accent, equipped, unlockedMask);
                    if (cachedMystery != null)
                    {
                        BlitCachedTile(g, cachedMystery, drawX, drawY);
                    }
                    continue;
                }

                GhostCosmeticId id = Slots[i];
                if (WispCosmeticsRenderer.IsExclusive(id))
                {
                    float s = _scale;
                    bool selected = holoUnlocked && (id == equipped);
                    RectangleF tileRect = new RectangleF(drawX + 0.5f, drawY + 0.5f, tileWInt - 1f, tileHInt - 1f);
                    DrawHoloTileFrame(g, tileRect, selected, hovered, holoUnlocked, _holoPhase, s);

                    if (_holoIconCache != null)
                    {
                        BlitCachedTile(g, _holoIconCache, drawX + UiScale.Px(6), drawY + UiScale.Px(5));
                    }

                    if (!holoUnlocked)
                    {
                        DrawTinyPadlock(g, drawX + tileWInt - 13f * s, drawY + 4.5f * s, s);
                    }

                    Color txtCol = selected
                        ? UiTheme.TextPrimary
                        : (holoUnlocked ? UiTheme.TextSecondary : UiTheme.TextMuted);
                    RectangleF nameRect = new RectangleF(drawX + 2f * s, drawY + TileHeight - 18f * s, tileWInt - 4f * s, 14f * s);
                    using (SolidBrush tb = new SolidBrush(txtCol))
                    {
                        g.DrawString(WispStrings.CosmeticName(id), _labelFont, tb, nameRect, _centerSf);
                    }
                    continue;
                }

                Bitmap cachedTile = GetStaticTileBitmap(i, hovered, tileWInt, tileHInt, accent, equipped, unlockedMask);
                if (cachedTile != null)
                {
                    BlitCachedTile(g, cachedTile, drawX, drawY);
                }
            }

            if (MaxScrollY > 0.5f)
            {
                float s = _scale;
                int rows = (TotalTileCount + Cols - 1) / Cols;
                float totalContentH = TopPad + rows * TileHeight + Math.Max(0, rows - 1) * GapY + BottomPad;
                float trackW = Math.Max(2f, 3f * s);
                float trackX = Width - trackW - 0.5f;
                float trackY = 4f * s;
                float trackH = Height - 8f * s;
                using (GraphicsPath trPath = GraphicsHelper.CreateRoundedRect(new RectangleF(trackX, trackY, trackW, trackH), trackW * 0.5f))
                using (SolidBrush trBrush = new SolidBrush(Color.FromArgb(65, UiTheme.SurfaceBorderStrong)))
                {
                    g.FillPath(trBrush, trPath);
                }

                float thumbH = Math.Max(22f * s, trackH * (Height / totalContentH));
                float thumbY = trackY + (_scrollY / MaxScrollY) * (trackH - thumbH);
                using (GraphicsPath thPath = GraphicsHelper.CreateRoundedRect(new RectangleF(trackX, thumbY, trackW, thumbH), trackW * 0.5f))
                using (SolidBrush thBrush = new SolidBrush(Color.FromArgb(185, accent)))
                {
                    g.FillPath(thBrush, thPath);
                }
            }
        }

        private static void BlitCachedTile(Graphics g, Bitmap bmp, int x, int y)
        {
            InterpolationMode oldInterp = g.InterpolationMode;
            CompositingQuality oldComp = g.CompositingQuality;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.DrawImageUnscaled(bmp, x, y);
            g.InterpolationMode = oldInterp;
            g.CompositingQuality = oldComp;
        }

        private static int ComputeThemeSignature()
        {
            unchecked
            {
                int h = UiTheme.IsLight ? 17 : 31;
                h = h * 31 + UiTheme.Surface.ToArgb();
                h = h * 31 + UiTheme.TrackBg.ToArgb();
                h = h * 31 + UiTheme.SurfaceElevated.ToArgb();
                h = h * 31 + UiTheme.SurfaceBorder.ToArgb();
                h = h * 31 + UiTheme.SurfaceBorderStrong.ToArgb();
                h = h * 31 + UiTheme.ThumbBg.ToArgb();
                h = h * 31 + UiTheme.StateAccent.ToArgb();
                h = h * 31 + UiTheme.TextPrimary.ToArgb();
                h = h * 31 + UiTheme.TextSecondary.ToArgb();
                h = h * 31 + UiTheme.TextMuted.ToArgb();
                return h;
            }
        }

        private static bool IsStaticTile(int index)
        {
            if (index >= 0 && index < Slots.Length)
                return !WispCosmeticsRenderer.IsExclusive(Slots[index]);
            int mysteryIdx = index - Slots.Length;
            return mysteryIdx >= 0 && mysteryIdx < 4;
        }

        private void EnsureTileCaches(
            int tileWInt,
            int tileHInt,
            Color accent,
            GhostCosmeticId equipped,
            int unlockedMask,
            bool holoUnlocked)
        {
            int themeSig = ComputeThemeSignature();
            bool lang = WispStrings.IsEnglish;

            if (_cacheTileW == tileWInt &&
                _cacheTileH == tileHInt &&
                _cacheThemeSig == themeSig &&
                _cacheLang == lang &&
                _cacheEquipped == equipped &&
                _cacheUnlockedMask == unlockedMask &&
                _cacheHoloUnlocked == holoUnlocked)
            {
                return;
            }

            DisposeTileCaches();

            _cacheTileW = tileWInt;
            _cacheTileH = tileHInt;
            _cacheThemeSig = themeSig;
            _cacheLang = lang;
            _cacheEquipped = equipped;
            _cacheUnlockedMask = unlockedMask;
            _cacheHoloUnlocked = holoUnlocked;

            for (int i = 0; i < TotalTileCount; i++)
            {
                if (!IsStaticTile(i)) continue;
                _tileNormalCache[i] = BuildStaticTileBitmap(i, false, tileWInt, tileHInt, accent, equipped, unlockedMask);
            }

            int iconW = Math.Max(1, tileWInt - UiScale.Px(12));
            int iconH = Math.Max(1, UiScale.Px(34));
            _holoIconCache = new Bitmap(iconW, iconH, PixelFormat.Format32bppPArgb);
            using (Graphics ig = Graphics.FromImage(_holoIconCache))
            {
                ig.Clear(Color.Transparent);
                ig.SmoothingMode = SmoothingMode.AntiAlias;
                WispCosmeticsRenderer.DrawPreviewIcon(ig, GhostCosmeticId.GitHub, new RectangleF(0f, 0f, iconW, iconH), accent, holoUnlocked);
            }
        }

        private Bitmap GetStaticTileBitmap(
            int index,
            bool hovered,
            int tileWInt,
            int tileHInt,
            Color accent,
            GhostCosmeticId equipped,
            int unlockedMask)
        {
            if (!hovered)
            {
                return _tileNormalCache[index];
            }

            if (_tileHoverCache == null || _tileHoverCacheIndex != index)
            {
                if (_tileHoverCache != null)
                {
                    _tileHoverCache.Dispose();
                    _tileHoverCache = null;
                }
                _tileHoverCacheIndex = index;
                _tileHoverCache = BuildStaticTileBitmap(index, true, tileWInt, tileHInt, accent, equipped, unlockedMask);
            }
            return _tileHoverCache;
        }

        private Bitmap BuildStaticTileBitmap(
            int index,
            bool hovered,
            int tileWInt,
            int tileHInt,
            Color accent,
            GhostCosmeticId equipped,
            int unlockedMask)
        {
            Bitmap bmp = new Bitmap(tileWInt, tileHInt, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

                float s = _scale;
                RectangleF tileRect = new RectangleF(0.5f, 0.5f, tileWInt - 1f, tileHInt - 1f);
                RectangleF iconRect = new RectangleF(6f * s, 5f * s, tileWInt - 12f * s, 34f * s);
                RectangleF nameRect = new RectangleF(2f * s, tileHInt - 18f * s, tileWInt - 4f * s, 14f * s);

                if (index >= Slots.Length)
                {
                    int mysteryIdx = index - Slots.Length;
                    DrawMysteryTile(g, mysteryIdx, tileRect, iconRect, nameRect, hovered, 0f, _mysteryQFont, _labelFont, _centerSf, s);
                    return bmp;
                }

                GhostCosmeticId id = Slots[index];
                bool unlocked = (unlockedMask & (1 << index)) != 0;
                bool selected = unlocked && (id == equipped);

                Color bg = selected
                    ? GraphicsHelper.LerpColor(UiTheme.ThumbBg, accent, UiTheme.IsLight ? 0.14f : 0.18f)
                    : (hovered && unlocked ? UiTheme.SurfaceElevated : UiTheme.TrackBg);
                Color border = selected
                    ? accent
                    : (hovered ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder);

                using (GraphicsPath tp = GraphicsHelper.CreateRoundedRect(tileRect, 8.5f * s))
                using (SolidBrush bgb = new SolidBrush(bg))
                using (Pen bp = new Pen(border, (selected ? 1.4f : 1.0f) * s))
                {
                    g.FillPath(bgb, tp);
                    g.DrawPath(bp, tp);
                }

                WispCosmeticsRenderer.DrawPreviewIcon(g, id, iconRect, accent, unlocked);

                if (!unlocked)
                {
                    DrawTinyPadlock(g, tileWInt - 13f * s, 4.5f * s, s);
                }

                Color txtCol = selected
                    ? UiTheme.TextPrimary
                    : (unlocked ? UiTheme.TextSecondary : UiTheme.TextMuted);
                using (SolidBrush tb = new SolidBrush(txtCol))
                {
                    g.DrawString(WispStrings.CosmeticName(id), _labelFont, tb, nameRect, _centerSf);
                }
            }
            return bmp;
        }

        private void DisposeTileCaches()
        {
            for (int i = 0; i < _tileNormalCache.Length; i++)
            {
                if (_tileNormalCache[i] != null)
                {
                    _tileNormalCache[i].Dispose();
                    _tileNormalCache[i] = null;
                }
            }
            if (_tileHoverCache != null)
            {
                _tileHoverCache.Dispose();
                _tileHoverCache = null;
            }
            _tileHoverCacheIndex = -1;
            if (_holoIconCache != null)
            {
                _holoIconCache.Dispose();
                _holoIconCache = null;
            }
        }

        private static void DrawMysteryTile(
            Graphics g,
            int mysteryIdx,
            RectangleF tileRect,
            RectangleF iconRect,
            RectangleF nameRect,
            bool hovered,
            float phase,
            Font qFont,
            Font labelFont,
            StringFormat sf,
            float s)
        {
            Color topBg = hovered ? Color.FromArgb(18, 19, 28) : Color.FromArgb(10, 10, 16);
            Color botBg = hovered ? Color.FromArgb(24, 26, 38) : Color.FromArgb(15, 16, 24);
            Color border = hovered ? Color.FromArgb(68, 72, 102) : Color.FromArgb(34, 36, 52);

            using (GraphicsPath tp = GraphicsHelper.CreateRoundedRect(tileRect, 8.5f * s))
            using (LinearGradientBrush bg = new LinearGradientBrush(tileRect, topBg, botBg, LinearGradientMode.Vertical))
            using (Pen bp = new Pen(border, Math.Max(1f, s)))
            {
                g.FillPath(bg, tp);
                g.DrawPath(bp, tp);
            }

            WispCosmeticsRenderer.DrawMysterySilhouette(g, mysteryIdx, iconRect, hovered, phase);

            if (mysteryIdx >= 4 && Math.Sin(phase * 9.5f + mysteryIdx * 2.3f) > 0.72f)
            {
                using (SolidBrush qc = new SolidBrush(Color.FromArgb(95, 56, 189, 248)))
                using (SolidBrush qm = new SolidBrush(Color.FromArgb(95, 244, 63, 94)))
                {
                    float j = 1.3f * s;
                    RectangleF leftR = new RectangleF(iconRect.X - j, iconRect.Y, iconRect.Width, iconRect.Height);
                    RectangleF rightR = new RectangleF(iconRect.X + j, iconRect.Y, iconRect.Width, iconRect.Height);
                    g.DrawString("?", qFont, qc, leftR, sf);
                    g.DrawString("?", qFont, qm, rightR, sf);
                }
            }

            using (SolidBrush qb = new SolidBrush(Color.FromArgb(hovered ? 230 : 165, 212, 218, 240)))
            {
                g.DrawString("?", qFont, qb, iconRect, sf);
            }
            using (SolidBrush nb = new SolidBrush(Color.FromArgb(hovered ? 160 : 112, 118, 138)))
            {
                g.DrawString("???", labelFont, nb, nameRect, sf);
            }
        }

        private static void DrawTinyPadlock(Graphics g, float x, float y, float s)
        {
            using (Pen shackle = new Pen(UiTheme.TextMuted, 1.1f * s))
            using (SolidBrush body = new SolidBrush(UiTheme.TextMuted))
            {
                shackle.StartCap = LineCap.Round;
                shackle.EndCap = LineCap.Round;
                g.DrawArc(shackle, x + 1.6f * s, y, 4.8f * s, 4.6f * s, 180f, 180f);
                g.FillRectangle(body, x + 0.6f * s, y + 3.6f * s, 6.8f * s, 5.2f * s);
            }
        }

        private static void DrawHoloTileFrame(Graphics g, RectangleF rect, bool selected, bool hovered, bool unlocked, float phase, float s)
        {
            float s1 = 0.5f + 0.5f * (float)Math.Sin(phase);
            float s2 = 0.5f + 0.5f * (float)Math.Cos(phase * 0.85f);

            Color cA = UiTheme.IsLight
                ? GraphicsHelper.LerpColor(Color.FromArgb(234, 232, 252), Color.FromArgb(218, 242, 252), s1)
                : GraphicsHelper.LerpColor(Color.FromArgb(24, 20, 44), Color.FromArgb(18, 32, 48), s1);
            Color cB = UiTheme.IsLight
                ? GraphicsHelper.LerpColor(Color.FromArgb(248, 228, 246), Color.FromArgb(224, 248, 240), s2)
                : GraphicsHelper.LerpColor(Color.FromArgb(34, 21, 46), Color.FromArgb(20, 38, 42), s2);
            Color cC = UiTheme.IsLight
                ? GraphicsHelper.LerpColor(Color.FromArgb(222, 236, 254), Color.FromArgb(242, 232, 254), s1)
                : GraphicsHelper.LerpColor(Color.FromArgb(19, 26, 46), Color.FromArgb(30, 22, 48), s1);

            using (GraphicsPath tp = GraphicsHelper.CreateRoundedRect(rect, 8.5f * s))
            {
                using (LinearGradientBrush baseGrad = new LinearGradientBrush(rect, cA, cC, 35f + s1 * 25f))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Positions = new float[] { 0.0f, 0.52f, 1.0f };
                    cb.Colors = new Color[] { cA, cB, cC };
                    baseGrad.InterpolationColors = cb;
                    g.FillPath(baseGrad, tp);
                }

                // Moving diagonal prismatic HOLO foil sweep clipped inside tile
                GraphicsState clip = g.Save();
                g.SetClip(tp);
                float sweepShift = (float)Math.Sin(phase) * (rect.Width * 0.55f);
                RectangleF sweepRect = new RectangleF(rect.X + sweepShift - 18f * s, rect.Y - 12f * s, rect.Width + 36f * s, rect.Height + 24f * s);
                int foilAlpha = unlocked ? (hovered || selected ? 58 : 40) : 22;
                using (LinearGradientBrush foil = new LinearGradientBrush(
                    sweepRect,
                    Color.Transparent,
                    Color.Transparent,
                    38f))
                {
                    ColorBlend fb = new ColorBlend(5);
                    fb.Positions = new float[] { 0.0f, 0.30f, 0.50f, 0.70f, 1.0f };
                    fb.Colors = new Color[]
                    {
                        Color.FromArgb(0, 88, 166, 255),
                        Color.FromArgb(foilAlpha, 88, 166, 255),
                        Color.FromArgb(foilAlpha + 16, 192, 132, 252),
                        Color.FromArgb(foilAlpha, 56, 235, 200),
                        Color.FromArgb(0, 56, 235, 200)
                    };
                    foil.InterpolationColors = fb;
                    g.FillRectangle(foil, rect);
                }

                // Two tiny corner HOLO glints removed per design
                g.Restore(clip);

                // Animated prismatic HOLO border
                Color b0 = GraphicsHelper.LerpColor(Color.FromArgb(163, 113, 247), Color.FromArgb(56, 235, 255), s1);
                Color b1 = GraphicsHelper.LerpColor(Color.FromArgb(88, 166, 255), Color.FromArgb(244, 114, 182), s2);
                int borderAlpha = unlocked ? (selected ? 245 : (hovered ? 215 : 155)) : 95;
                using (LinearGradientBrush bGrad = new LinearGradientBrush(
                    rect,
                    Color.FromArgb(borderAlpha, b0),
                    Color.FromArgb(borderAlpha, b1),
                    25f + s2 * 40f))
                using (Pen bp = new Pen(bGrad, (selected ? 1.55f : 1.15f) * s))
                {
                    g.DrawPath(bp, tp);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeTileCaches();
                if (_centerSf != null) { _centerSf.Dispose(); _centerSf = null; }
                if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
                if (_lockFont != null) { _lockFont.Dispose(); _lockFont = null; }
                if (_mysteryQFont != null) { _mysteryQFont.Dispose(); _mysteryQFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public static class WispColorMath
    {
        public static void RgbToHsv(Color c, out float h, out float s, out float v)
        {
            float r = c.R / 255f;
            float g = c.G / 255f;
            float b = c.B / 255f;
            float max = Math.Max(r, Math.Max(g, b));
            float min = Math.Min(r, Math.Min(g, b));
            float d = max - min;

            v = max;
            s = (max <= 0.0001f) ? 0f : (d / max);
            if (d <= 0.0001f)
            {
                h = 0f;
                return;
            }
            if (max == r) h = ((g - b) / d + (g < b ? 6f : 0f)) * 60f;
            else if (max == g) h = ((b - r) / d + 2f) * 60f;
            else h = ((r - g) / d + 4f) * 60f;
        }

        public static Color HsvToRgb(float h, float s, float v)
        {
            h = h % 360f;
            if (h < 0f) h += 360f;
            s = GraphicsHelper.Clamp01(s);
            v = GraphicsHelper.Clamp01(v);

            float c = v * s;
            float x = c * (1f - Math.Abs((h / 60f) % 2f - 1f));
            float m = v - c;
            float r = 0f, g = 0f, b = 0f;

            if (h < 60f) { r = c; g = x; }
            else if (h < 120f) { r = x; g = c; }
            else if (h < 180f) { g = c; b = x; }
            else if (h < 240f) { g = x; b = c; }
            else if (h < 300f) { r = x; b = c; }
            else { r = c; b = x; }

            return Color.FromArgb(
                (int)Math.Round((r + m) * 255f),
                (int)Math.Round((g + m) * 255f),
                (int)Math.Round((b + m) * 255f));
        }
    }

    public class WispColorWheel : Control
    {
        private Bitmap _wheelBmp;
        private float _hue;
        private float _sat;
        private float _val = 1f;
        private bool _dragging;

        public event EventHandler ColorChanging;
        public event EventHandler ColorCommitted;

        public float Hue { get { return _hue; } }
        public float Saturation { get { return _sat; } }
        public Color SelectedColor { get { return WispColorMath.HsvToRgb(_hue, _sat, _val); } }

        public WispColorWheel()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(156, 156);
            Cursor = Cursors.Cross;
            BuildWheelBitmap();
        }

        public void SetHsv(float hue, float sat, float val)
        {
            _hue = hue;
            _sat = GraphicsHelper.Clamp01(sat);
            _val = GraphicsHelper.Clamp01(val);
            Invalidate();
        }

        private void BuildWheelBitmap()
        {
            int sz = Math.Max(32, Width);
            Bitmap bmp = new Bitmap(sz, sz, PixelFormat.Format32bppPArgb);
            byte[] buf = new byte[sz * sz * 4];
            float cx = (sz - 1) * 0.5f;
            float cy = (sz - 1) * 0.5f;
            float rMax = cx - 4f * UiScale.Factor;

            for (int y = 0; y < sz; y++)
            {
                float dy = y - cy;
                int rowOff = y * sz * 4;
                for (int x = 0; x < sz; x++)
                {
                    float dx = x - cx;
                    float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (dist > rMax + 1.2f) continue;

                    float alpha = 1.0f;
                    if (dist > rMax - 0.8f)
                    {
                        alpha = 1.0f - GraphicsHelper.Clamp01((dist - (rMax - 0.8f)) / 1.8f);
                    }
                    if (alpha <= 0.005f) continue;

                    float sat = GraphicsHelper.Clamp01(dist / rMax);
                    float hue = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                    if (hue < 0f) hue += 360f;
                    Color c = WispColorMath.HsvToRgb(hue, sat, 1f);

                    int idx = rowOff + x * 4;
                    buf[idx + 0] = (byte)Math.Round(c.B * alpha);
                    buf[idx + 1] = (byte)Math.Round(c.G * alpha);
                    buf[idx + 2] = (byte)Math.Round(c.R * alpha);
                    buf[idx + 3] = (byte)Math.Round(alpha * 255f);
                }
            }

            BitmapData bd = bmp.LockBits(new Rectangle(0, 0, sz, sz), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(buf, 0, bd.Scan0, buf.Length); }
            finally { bmp.UnlockBits(bd); }
            _wheelBmp = bmp;
        }

        private void UpdateFromPoint(int x, int y, bool fireChanging)
        {
            float cx = (Width - 1) * 0.5f;
            float cy = (Height - 1) * 0.5f;
            float rMax = Math.Min(cx, cy) - 4f * UiScale.Factor;
            float dx = x - cx;
            float dy = y - cy;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float sat = GraphicsHelper.Clamp01(dist / Math.Max(1f, rMax));
            float hue = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
            if (hue < 0f) hue += 360f;

            _hue = hue;
            _sat = sat;
            Invalidate();
            if (fireChanging)
            {
                EventHandler h = ColorChanging;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _dragging = true;
            Capture = true;
            UpdateFromPoint(e.X, e.Y, true);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) UpdateFromPoint(e.X, e.Y, true);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                EventHandler h = ColorCommitted;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.Surface);

            if (_wheelBmp != null)
            {
                g.DrawImage(_wheelBmp, 0, 0, Width, Height);
            }

            float s = UiScale.Factor;
            float cx = (Width - 1) * 0.5f;
            float cy = (Height - 1) * 0.5f;
            float rMax = Math.Min(cx, cy) - 4f * s;

            using (Pen ring = new Pen(UiTheme.SurfaceBorderStrong, 1.1f * s))
            {
                g.DrawEllipse(ring, cx - rMax, cy - rMax, rMax * 2f, rMax * 2f);
            }

            double rad = _hue * Math.PI / 180.0;
            float px = cx + (float)Math.Cos(rad) * (_sat * rMax);
            float py = cy + (float)Math.Sin(rad) * (_sat * rMax);

            float kr = 6f * s;
            using (SolidBrush selFill = new SolidBrush(SelectedColor))
            using (Pen outerDark = new Pen(Color.FromArgb(180, 0, 0, 0), 3.0f * s))
            using (Pen innerWhite = new Pen(Color.White, 1.8f * s))
            {
                g.FillEllipse(selFill, px - kr, py - kr, kr * 2f, kr * 2f);
                g.DrawEllipse(outerDark, px - kr, py - kr, kr * 2f, kr * 2f);
                g.DrawEllipse(innerWhite, px - kr, py - kr, kr * 2f, kr * 2f);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _wheelBmp != null) { _wheelBmp.Dispose(); _wheelBmp = null; }
            base.Dispose(disposing);
        }
    }

    public class WispBrightnessBar : Control
    {
        private float _hue;
        private float _sat = 1f;
        private float _val = 1f;
        private bool _dragging;

        public event EventHandler ValueChanging;
        public event EventHandler ValueCommitted;

        public float Value { get { return _val; } }

        public WispBrightnessBar()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(22, 156);
            Cursor = Cursors.Hand;
        }

        public void SetHsv(float hue, float sat, float val)
        {
            _hue = hue;
            _sat = GraphicsHelper.Clamp01(sat);
            _val = GraphicsHelper.Clamp01(val);
            Invalidate();
        }

        private void UpdateFromY(int y)
        {
            float pad = 7f * UiScale.Factor;
            float usable = Math.Max(1f, Height - pad * 2f);
            _val = 1f - GraphicsHelper.Clamp01((y - pad) / usable);
            Invalidate();
            EventHandler h = ValueChanging;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _dragging = true;
            Capture = true;
            UpdateFromY(e.Y);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) UpdateFromY(e.Y);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                EventHandler h = ValueCommitted;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            float pad = 7f * s;
            float marginX = 4f * s;
            RectangleF barRect = new RectangleF(marginX, pad, Width - marginX * 2f, Height - pad * 2f);
            Color topCol = WispColorMath.HsvToRgb(_hue, _sat, 1f);
            using (GraphicsPath bp = GraphicsHelper.CreateRoundedRect(barRect, barRect.Width * 0.5f))
            using (LinearGradientBrush grad = new LinearGradientBrush(
                new PointF(0f, barRect.Top),
                new PointF(0f, barRect.Bottom),
                topCol,
                Color.Black))
            using (Pen border = new Pen(UiTheme.SurfaceBorderStrong, Math.Max(1f, s)))
            {
                g.FillPath(grad, bp);
                g.DrawPath(border, bp);
            }

            float thumbY = barRect.Top + (1f - _val) * barRect.Height;
            float cx = Width * 0.5f;
            float tr = 6.5f * s;
            Color cur = WispColorMath.HsvToRgb(_hue, _sat, _val);
            using (SolidBrush tb = new SolidBrush(cur))
            using (Pen dark = new Pen(Color.FromArgb(180, 0, 0, 0), 2.8f * s))
            using (Pen light = new Pen(Color.White, 1.6f * s))
            {
                g.FillEllipse(tb, cx - tr, thumbY - tr, tr * 2f, tr * 2f);
                g.DrawEllipse(dark, cx - tr, thumbY - tr, tr * 2f, tr * 2f);
                g.DrawEllipse(light, cx - tr, thumbY - tr, tr * 2f, tr * 2f);
            }
        }
    }

    public class WispPaletteButton : Control
    {
        private bool _hovered;

        public WispPaletteButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(34, 30);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            Color bg = _hovered ? UiTheme.SurfaceElevated : UiTheme.TrackBg;
            Color border = _hovered ? UiTheme.StateAccent : UiTheme.SurfaceBorder;
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath p = GraphicsHelper.CreateRoundedRect(rect, 8.5f * s))
            using (SolidBrush b = new SolidBrush(bg))
            using (Pen pen = new Pen(border, penW))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }

            float cx = Width * 0.5f;
            float cy = Height * 0.5f;
            float d = 5.2f * s;
            using (SolidBrush r1 = new SolidBrush(UiTheme.OfflineRose))
            using (SolidBrush r2 = new SolidBrush(UiTheme.OnlineMint))
            using (SolidBrush r3 = new SolidBrush(UiTheme.Amber))
            {
                g.FillEllipse(r1, cx - 6.5f * s, cy - 5.0f * s, d, d);
                g.FillEllipse(r2, cx + 1.3f * s, cy - 5.0f * s, d, d);
                g.FillEllipse(r3, cx - 2.6f * s, cy + 1.2f * s, d, d);
            }
        }
    }

    public class WispThemeSlotStrip : Control
    {
        private int _selectedSlot;
        private int _hoverSlot = -1;
        private WispCustomPalette _palette;
        private Font _font;

        public event EventHandler SelectedSlotChanged;

        public int SelectedSlot
        {
            get { return _selectedSlot; }
            set
            {
                if (value >= 0 && value <= 3 && _selectedSlot != value)
                {
                    _selectedSlot = value;
                    Invalidate();
                    EventHandler h = SelectedSlotChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public WispThemeSlotStrip()
        {
            _font = UiFonts.CreateSmall(7.0f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(284, 50);
            Cursor = Cursors.Hand;
        }

        public void SetPalette(WispCustomPalette p)
        {
            _palette = p;
            Invalidate();
        }

        private Color GetSlotColor(int i)
        {
            switch (i)
            {
                case 0: return _palette.Background;
                case 1: return _palette.Surface;
                case 2: return _palette.OfflineNeon;
                default: return _palette.OnlineNeon;
            }
        }

        private string GetSlotName(int i)
        {
            switch (i)
            {
                case 0: return WispStrings.ThemeSlotBg;
                case 1: return WispStrings.ThemeSlotCards;
                case 2: return WispStrings.ThemeSlotOffNeon;
                default: return WispStrings.ThemeSlotOnNeon;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitSlot(e.X);
            if (idx != _hoverSlot) { _hoverSlot = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverSlot != -1) { _hoverSlot = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitSlot(e.X);
            if (idx >= 0 && idx <= 3) SelectedSlot = idx;
        }

        private int HitSlot(int x)
        {
            float gap = 5f * UiScale.Factor;
            float w = (Width - gap * 3f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                float sx = i * (w + gap);
                if (x >= sx && x <= sx + w) return i;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            float gap = 5f * s;
            float w = (Width - gap * 3f) / 4f;
            Color accent = UiTheme.StateAccent;

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;

                for (int i = 0; i < 4; i++)
                {
                    float sx = i * (w + gap);
                    RectangleF r = new RectangleF(sx + 0.5f, 0.5f, w - 1f, Height - 1.5f);
                    bool sel = (i == _selectedSlot);
                    bool hov = (i == _hoverSlot);

                    Color bg = sel
                        ? GraphicsHelper.LerpColor(UiTheme.ThumbBg, accent, 0.14f)
                        : (hov ? UiTheme.SurfaceElevated : UiTheme.TrackBg);
                    Color br = sel ? accent : (hov ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder);

                    using (GraphicsPath p = GraphicsHelper.CreateRoundedRect(r, 8f * s))
                    using (SolidBrush b = new SolidBrush(bg))
                    using (Pen pen = new Pen(br, (sel ? 1.35f : 1f) * s))
                    {
                        g.FillPath(b, p);
                        g.DrawPath(pen, p);
                    }

                    float cx = sx + w * 0.5f;
                    float cy = 17f * s;
                    float swR = 8f * s;
                    using (SolidBrush sw = new SolidBrush(GetSlotColor(i)))
                    using (Pen swPen = new Pen(UiTheme.SurfaceBorderStrong, Math.Max(1f, s)))
                    {
                        g.FillEllipse(sw, cx - swR, cy - swR, swR * 2f, swR * 2f);
                        g.DrawEllipse(swPen, cx - swR, cy - swR, swR * 2f, swR * 2f);
                    }

                    using (SolidBrush tb = new SolidBrush(sel ? UiTheme.TextPrimary : UiTheme.TextSecondary))
                    {
                        g.DrawString(GetSlotName(i), _font, tb, new RectangleF(sx + 2f * s, Height - 19f * s, w - 4f * s, 15f * s), sf);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public class WispThemePreviewStrip : Control
    {
        private Font _titleFont;
        private Font _subFont;

        public WispThemePreviewStrip()
        {
            _titleFont = UiFonts.CreateText(8.2f, true);
            _subFont = UiFonts.CreateSmall(7.2f, false);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(284, 46);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath op = GraphicsHelper.CreateRoundedRect(outer, 9f * s))
            using (SolidBrush bg = new SolidBrush(UiTheme.Background))
            using (Pen bp = new Pen(UiTheme.WindowBorder, 1.1f * s))
            {
                g.FillPath(bg, op);
                g.DrawPath(bp, op);
            }

            RectangleF card = new RectangleF(7f * s, 6f * s, Width - 14f * s, Height - 12f * s);
            using (GraphicsPath cp = GraphicsHelper.CreateRoundedRect(card, 7.0f * s))
            using (SolidBrush cb = new SolidBrush(UiTheme.Surface))
            using (Pen cpen = new Pen(UiTheme.SurfaceBorder, Math.Max(1f, s)))
            {
                g.FillPath(cb, cp);
                g.DrawPath(cpen, cp);
            }

            using (SolidBrush t1 = new SolidBrush(UiTheme.TextPrimary))
            using (SolidBrush t2 = new SolidBrush(UiTheme.TextMuted))
            {
                g.DrawString(WispStrings.ThemeStudioPreviewLabel, _titleFont, t1, new PointF(16f * s, 9f * s));
                g.DrawString("WISP \u00B7 Custom Studio", _subFont, t2, new PointF(16f * s, 24f * s));
            }

            // Neon preview rings (Off-Neon & On-Neon)
            using (Pen offPen = new Pen(UiTheme.OfflineRose, 2.0f * s))
            using (Pen onPen = new Pen(UiTheme.OnlineMint, 2.0f * s))
            using (SolidBrush offDot = new SolidBrush(UiTheme.OfflineRose))
            using (SolidBrush onDot = new SolidBrush(UiTheme.OnlineMint))
            {
                g.DrawEllipse(offPen, Width - 58f * s, 14f * s, 18f * s, 18f * s);
                g.FillEllipse(offDot, Width - 52f * s, 20f * s, 6f * s, 6f * s);
                g.DrawEllipse(onPen, Width - 34f * s, 14f * s, 18f * s, 18f * s);
                g.FillEllipse(onDot, Width - 28f * s, 20f * s, 6f * s, 6f * s);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_titleFont != null) { _titleFont.Dispose(); _titleFont = null; }
                if (_subFont != null) { _subFont.Dispose(); _subFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class WispSplashOverlay : Control
    {
        public const float TotalDuration = 2.10f;

        private float _elapsed;
        private bool _finished;
        private Bitmap _revealBitmap;
        private Bitmap _outerCometBmp;
        private Bitmap _innerCometBmp;
        private Font _subFont;

        public event EventHandler SplashFinished;

        public WispSplashOverlay()
        {
            _subFont = UiFonts.CreateSmall(8.8f, false);
            _outerCometBmp = ConicCometBuilder.CreateRingBitmap(320, 124f, 3.0f, 13.5f, 0.34f, 2);
            _innerCometBmp = ConicCometBuilder.CreateRingBitmap(240, 84f, 2.2f, 9.5f, 0.22f, 0);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Dock = DockStyle.Fill;
        }

        public bool IsFinished { get { return _finished; } }

        public void SetRevealBitmap(Bitmap bmp)
        {
            if (_revealBitmap != null) _revealBitmap.Dispose();
            _revealBitmap = bmp;
        }

        public void SetProgressForPreview(float t01)
        {
            _elapsed = GraphicsHelper.Clamp01(t01) * TotalDuration;
            _finished = false;
            Invalidate();
        }

        public void Step(float dt)
        {
            if (_finished) return;
            _elapsed += dt;
            if (_elapsed >= TotalDuration)
            {
                _elapsed = TotalDuration;
                _finished = true;
                Invalidate();
                EventHandler handler = SplashFinished;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }
            Invalidate();
        }

        private static void DrawRotatedRingBitmap(
            Graphics g,
            Bitmap bmp,
            float cx,
            float cy,
            float drawDiameter,
            float angleDeg,
            float alpha)
        {
            if (bmp == null || alpha <= 0.01f || drawDiameter <= 2f) return;

            float half = drawDiameter * 0.5f;
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angleDeg);
            g.InterpolationMode = InterpolationMode.Bilinear;

            if (alpha >= 0.99f)
            {
                g.DrawImage(bmp, -half, -half, drawDiameter, drawDiameter);
            }
            else
            {
                using (ImageAttributes ia = new ImageAttributes())
                {
                    ColorMatrix cm = new ColorMatrix();
                    cm.Matrix33 = alpha;
                    ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                    Rectangle dest = new Rectangle(
                        (int)Math.Round(-half),
                        (int)Math.Round(-half),
                        (int)Math.Round(drawDiameter),
                        (int)Math.Round(drawDiameter));
                    g.DrawImage(bmp, dest, 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
                }
            }

            g.Restore(st);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float t = GraphicsHelper.Clamp01(_elapsed / TotalDuration);
            float cx = Width * 0.5f;
            float cy = Height * 0.40f;

            using (SolidBrush bg = new SolidBrush(UiTheme.Background))
            {
                g.FillRectangle(bg, 0, 0, Width, Height);
            }

            // Smooth cross-dissolve reveal at end (0.85 .. 1.00)
            float fadeOutAlpha = 1.0f;
            if (t > 0.85f)
            {
                float ft = (t - 0.85f) / 0.15f;
                fadeOutAlpha = 1.0f - ft * ft * (3f - 2f * ft);
                if (_revealBitmap != null)
                {
                    float revA = 1.0f - fadeOutAlpha;
                    float revScale = 0.985f + 0.015f * (1f - fadeOutAlpha);
                    float rw = Width * revScale;
                    float rh = Height * revScale;
                    float rx = (Width - rw) * 0.5f;
                    float ry = (Height - rh) * 0.5f;
                    using (ImageAttributes ia = new ImageAttributes())
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix33 = revA;
                        ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                        g.InterpolationMode = InterpolationMode.Bilinear;
                        g.DrawImage(
                            _revealBitmap,
                            new Rectangle((int)Math.Round(rx), (int)Math.Round(ry), (int)Math.Round(rw), (int)Math.Round(rh)),
                            0, 0, _revealBitmap.Width, _revealBitmap.Height,
                            GraphicsUnit.Pixel,
                            ia);
                    }
                }
            }

            if (fadeOutAlpha <= 0.02f) return;

            float s = UiScale.Factor;
            // Ambient brand aura behind center
            float auraAlpha = (14f + 16f * GraphicsHelper.SmoothStep(0.10f, 0.62f, t)) * fadeOutAlpha;
            float auraR = 108f * s;
            RectangleF auraRect = new RectangleF(cx - auraR, cy - auraR, auraR * 2f, auraR * 2f);
            using (GraphicsPath auraPath = new GraphicsPath())
            {
                auraPath.AddEllipse(auraRect);
                using (PathGradientBrush pgb = new PathGradientBrush(auraPath))
                {
                    Color auraCol = GraphicsHelper.LerpColor(UiTheme.OfflineRose, UiTheme.OnlineMint, GraphicsHelper.SmoothStep(0.32f, 0.62f, t));
                    pgb.CenterColor = Color.FromArgb((int)Math.Round(auraAlpha), auraCol);
                    pgb.SurroundColors = new Color[] { Color.FromArgb(0, auraCol) };
                    g.FillPath(pgb, auraPath);
                }
            }

            // Dual counter-rotating 2x supersampled Red/Green comet rings (C2-continuous ease-out)
            float flightU = GraphicsHelper.Clamp01(t / 0.58f);
            float inv = 1f - flightU;
            float flightEase = 1f - inv * inv * inv;
            float speedFactor = inv * inv;

            float settleIn = GraphicsHelper.SmoothStep(0.46f, 0.72f, t);
            float settleOut = 1f - GraphicsHelper.SmoothStep(0.84f, 0.98f, t);

            float outerPulse = (float)Math.Sin(GraphicsHelper.Clamp01((t - 0.46f) / 0.30f) * Math.PI) * GraphicsHelper.SmoothStep(0.46f, 0.56f, t);
            float outerScale = 1.32f - 0.32f * flightEase + 0.024f * outerPulse;
            float outerAngle = -130f + t * 540f;
            float outerAlpha = GraphicsHelper.SmoothStep(0.0f, 0.12f, t) * fadeOutAlpha;
            DrawRotatedRingBitmap(g, _outerCometBmp, cx, cy, 168f * s * outerScale, outerAngle, outerAlpha);

            if (t < 0.78f)
            {
                float innerFade = 1f - GraphicsHelper.SmoothStep(0.50f, 0.76f, t);
                float innerScale = (t < 0.52f)
                    ? (1.16f - 0.24f * flightEase)
                    : (0.92f + 0.30f * GraphicsHelper.Clamp01((t - 0.52f) / 0.26f));
                float innerAngle = 210f - t * 470f;
                float innerAlpha = 0.58f * GraphicsHelper.SmoothStep(0.04f, 0.18f, t) * innerFade * fadeOutAlpha;
                DrawRotatedRingBitmap(g, _innerCometBmp, cx, cy, 152f * s * innerScale, innerAngle, innerAlpha);
            }

            // Subtle expanding shockwave ring on ghost arrival
            if (t >= 0.50f && t <= 0.86f)
            {
                float pu = (t - 0.50f) / 0.36f;
                float pe = 1f - (1f - pu) * (1f - pu);
                float ringR = (54f + pe * 56f) * s;
                int pAlpha = (int)Math.Round((1f - pe) * 105f * fadeOutAlpha);
                if (pAlpha > 3)
                {
                    using (Pen rp = new Pen(Color.FromArgb(pAlpha, UiTheme.OnlineMint), 1.6f * s))
                    {
                        g.DrawEllipse(rp, cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
                    }
                }
            }

            // C2-continuous ghost orbital swoop -> smooth organic settle + blink (zero straightening snap)
            float swoopR = 74f * s * (1f - flightEase);
            double swoopTheta = -Math.PI * 0.92 + flightEase * (Math.PI * 2.40);
            float vx = -(float)Math.Sin(swoopTheta);
            float vy = (float)Math.Cos(swoopTheta);

            float ghostX = cx + (float)Math.Cos(swoopTheta) * swoopR;
            float ghostY = cy + (float)Math.Sin(swoopTheta) * swoopR;
            float ghostSize = 58f * s * (0.62f + 0.38f * flightEase);

            float tilt = vx * 14f * speedFactor;
            float gazeX = vx * 0.048f * speedFactor;
            float gazeY = vy * 0.036f * speedFactor;

            float breatheWave = (float)Math.Sin((t - 0.46f) * 5.2f);
            float breatheAmp = 0.028f * settleIn * settleOut;
            float scaleY = 1.0f + breatheWave * breatheAmp;
            float scaleX = 1.0f - breatheWave * breatheAmp * 0.65f;
            ghostY += breatheWave * 1.8f * s * settleIn;

            float eyeOpen = 1.0f;
            if (t >= 0.62f && t <= 0.72f)
            {
                float blk = (t - 0.62f) / 0.10f;
                eyeOpen = 1.0f - 0.90f * (float)Math.Sin(blk * Math.PI);
            }

            int ghostAlpha = (int)Math.Round(255f * fadeOutAlpha);
            Color body = Color.FromArgb(ghostAlpha, UiTheme.IsLight ? Color.FromArgb(26, 27, 34) : UiTheme.TextPrimary);
            Color eye = Color.FromArgb(ghostAlpha, UiTheme.IsLight ? Color.White : Color.FromArgb(16, 16, 20));
            WispGhostVector.DrawAnimatedGhost(
                g,
                ghostX,
                ghostY,
                ghostSize,
                body,
                eye,
                true,
                2.0f * s * fadeOutAlpha,
                t * 16f,
                0.028f,
                tilt,
                scaleX,
                scaleY,
                eyeOpen,
                gazeX,
                gazeY);

            // Brand wordmark + update check caption
            if (t >= 0.38f)
            {
                float wu = GraphicsHelper.Clamp01((t - 0.38f) / 0.22f);
                float we = 1f - (1f - wu) * (1f - wu);
                int wAlpha = (int)Math.Round(255f * we * fadeOutAlpha);
                float slideY = (1f - we) * 11f * s;

                float logoH = 14.5f * s;
                float logoW = WispBrandMark.MeasureWordmarkWidth(logoH);
                Color logoCol = Color.FromArgb(wAlpha, UiTheme.TextPrimary);
                Color accBase = GraphicsHelper.LerpColor(UiTheme.OfflineRose, UiTheme.OnlineMint, GraphicsHelper.SmoothStep(0.42f, 0.66f, t));
                Color accCol = Color.FromArgb(wAlpha, accBase);
                WispBrandMark.DrawWordmark(g, (Width - logoW) * 0.5f, cy + 78f * s + slideY, logoH, logoCol, accCol);

                using (StringFormat sf = new StringFormat())
                using (SolidBrush sb = new SolidBrush(Color.FromArgb((int)(wAlpha * 0.68f), UiTheme.TextMuted)))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(WispStrings.SplashCheckingUpdates, _subFont, sb, new RectangleF(0f, cy + 104f * s + slideY, Width, 20f * s), sf);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_revealBitmap != null) { _revealBitmap.Dispose(); _revealBitmap = null; }
                if (_outerCometBmp != null) { _outerCometBmp.Dispose(); _outerCometBmp = null; }
                if (_innerCometBmp != null) { _innerCometBmp.Dispose(); _innerCometBmp = null; }
                if (_subFont != null) { _subFont.Dispose(); _subFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public enum ServiceLampState
    {
        Idle,
        Checking,
        Online,
        Failed
    }

    public class ServiceLampPill : Control
    {
        private string _serviceName;
        private ServiceLampState _state;
        private int _latencyMs;
        private float _pulsePhase;
        private float _invitePhase;
        private float _gleamAngleDeg;
        private float _onlineBreathPhase;
        private float _inviteRepaintAccum;
        private bool _isStandaloneToggle;
        private float _hoverAlpha;
        private bool _isHovered;

        private Font _nameFont;

        public ServiceLampPill(string serviceName)
        {
            _serviceName = serviceName;
            _state = ServiceLampState.Idle;
            _nameFont = UiFonts.CreateText(8.2f, false);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = UiScale.Sz(100, 28);
            Cursor = Cursors.Hand;
        }

        public string ServiceName
        {
            get { return _serviceName; }
            set { _serviceName = value; Invalidate(); }
        }

        public bool IsStandaloneToggle
        {
            get { return _isStandaloneToggle; }
            set { _isStandaloneToggle = value; Invalidate(); }
        }

        public void SetPreviewInvitePhase(float phaseRad)
        {
            _invitePhase = phaseRad;
            _gleamAngleDeg = 35f;
            Invalidate();
        }

        public ServiceLampState State
        {
            get { return _state; }
            set
            {
                if (_state != value)
                {
                    _state = value;
                    Invalidate();
                }
            }
        }

        public int LatencyMs
        {
            get { return _latencyMs; }
            set
            {
                if (_latencyMs != value)
                {
                    _latencyMs = value;
                    Invalidate();
                }
            }
        }

        public bool StepAnimation(float dt)
        {
            bool changed = false;
            float targetH = _isHovered ? 1f : 0f;
            float diffH = targetH - _hoverAlpha;
            if (Math.Abs(diffH) > 0.005f)
            {
                _hoverAlpha += diffH * (1f - (float)Math.Exp(-dt * 14.0));
                changed = true;
            }
            else if (_hoverAlpha != targetH)
            {
                _hoverAlpha = targetH;
                changed = true;
            }

            if (_state == ServiceLampState.Checking)
            {
                _pulsePhase = (_pulsePhase + dt * 5.0f) % ((float)(Math.PI * 2.0));
                changed = true;
            }
            else if (_state == ServiceLampState.Online)
            {
                _onlineBreathPhase = (_onlineBreathPhase + dt * 2.4f) % ((float)(Math.PI * 2.0));
                _inviteRepaintAccum += dt;
                if (_inviteRepaintAccum >= 0.040f)
                {
                    _inviteRepaintAccum = 0f;
                    changed = true;
                }
            }
            else if (_isStandaloneToggle && _state == ServiceLampState.Idle)
            {
                _invitePhase = (_invitePhase + dt * 3.1f) % ((float)(Math.PI * 2.0));
                _gleamAngleDeg = (_gleamAngleDeg + dt * 110f) % 360f;
                _inviteRepaintAccum += dt;
                if (_inviteRepaintAccum >= 0.032f)
                {
                    _inviteRepaintAccum = 0f;
                    changed = true;
                }
            }

            if (changed) Invalidate();
            return changed;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; Invalidate(); }

        private static void DrawNeonIndicator(Graphics g, float cx, float cy, Color coreCol, float intensity, bool activeNeon, float s)
        {
            if (!activeNeon)
            {
                float idleR = 3.0f * s;
                using (SolidBrush idleBrush = new SolidBrush(coreCol))
                {
                    g.FillEllipse(idleBrush, cx - idleR, cy - idleR, idleR * 2f, idleR * 2f);
                }
                return;
            }

            float k = GraphicsHelper.Clamp01(intensity);

            // Outer soft neon bloom
            float outerR = 10.5f * s;
            using (GraphicsPath outerPath = new GraphicsPath())
            {
                outerPath.AddEllipse(cx - outerR, cy - outerR, outerR * 2f, outerR * 2f);
                using (PathGradientBrush ob = new PathGradientBrush(outerPath))
                {
                    ob.CenterColor = Color.FromArgb((int)Math.Round(95f * k), coreCol);
                    ob.SurroundColors = new Color[] { Color.FromArgb(0, coreCol) };
                    g.FillPath(ob, outerPath);
                }
            }

            // Tight intense neon corona
            float midR = 6.2f * s;
            using (GraphicsPath midPath = new GraphicsPath())
            {
                midPath.AddEllipse(cx - midR, cy - midR, midR * 2f, midR * 2f);
                using (PathGradientBrush mb = new PathGradientBrush(midPath))
                {
                    mb.CenterColor = Color.FromArgb((int)Math.Round(165f * k), coreCol);
                    mb.SurroundColors = new Color[] { Color.FromArgb(0, coreCol) };
                    g.FillPath(mb, midPath);
                }
            }

            // Saturated diode core
            float coreR = 3.1f * s;
            using (SolidBrush coreBrush = new SolidBrush(coreCol))
            {
                g.FillEllipse(coreBrush, cx - coreR, cy - coreR, coreR * 2f, coreR * 2f);
            }

            // Hot neon filament center
            float hotR = 1.45f * s;
            Color hotCol = Color.FromArgb((int)Math.Round(215f * k), GraphicsHelper.LerpColor(coreCol, Color.White, 0.78f));
            using (SolidBrush hotBrush = new SolidBrush(hotCol))
            {
                g.FillEllipse(hotBrush, cx - 0.3f * s - hotR, cy - 0.3f * s - hotR, hotR * 2f, hotR * 2f);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            bool invitePulse = _isStandaloneToggle && _state == ServiceLampState.Idle;
            float pulse = invitePulse ? (0.5f + 0.5f * (float)Math.Sin(_invitePhase)) : 0f;
            Color mintTone = UiTheme.IsLight ? Color.FromArgb(16, 185, 129) : Color.FromArgb(46, 242, 201);
            Color silverTone = UiTheme.IsLight ? Color.FromArgb(118, 126, 148) : Color.FromArgb(182, 190, 212);

            Color bgIdle = UiTheme.Surface;
            Color bgHover = UiTheme.SurfaceElevated;
            Color bg = GraphicsHelper.LerpColor(bgIdle, bgHover, _hoverAlpha);
            if (invitePulse)
            {
                bg = GraphicsHelper.LerpColor(bg, silverTone, 0.03f + 0.04f * pulse);
            }

            Color ledColor;
            float neonPower = 0f;
            bool isNeon = false;

            if (_state == ServiceLampState.Online)
            {
                ledColor = mintTone;
                neonPower = 0.84f + 0.16f * (0.5f + 0.5f * (float)Math.Sin(_onlineBreathPhase));
                isNeon = true;
            }
            else if (_state == ServiceLampState.Failed)
            {
                ledColor = UiTheme.IsLight ? Color.FromArgb(220, 38, 38) : Color.FromArgb(255, 59, 92);
                neonPower = 0.90f;
                isNeon = true;
            }
            else if (_state == ServiceLampState.Checking)
            {
                ledColor = UiTheme.Amber;
                neonPower = 0.45f + 0.55f * (0.5f + 0.5f * (float)Math.Sin(_pulsePhase));
                isNeon = true;
            }
            else if (invitePulse)
            {
                ledColor = silverTone;
                neonPower = 0.38f + 0.62f * pulse;
                isNeon = true;
            }
            else
            {
                ledColor = UiTheme.IsLight ? Color.FromArgb(196, 200, 214) : Color.FromArgb(72, 72, 88);
            }

            Color borderCol = UiTheme.SurfaceBorder;
            if (invitePulse)
            {
                borderCol = GraphicsHelper.LerpColor(UiTheme.SurfaceBorder, silverTone, 0.20f + 0.24f * pulse + 0.24f * _hoverAlpha);
            }
            else if (_state == ServiceLampState.Online)
            {
                float onlineBorderWeight = _isStandaloneToggle ? (0.42f + 0.24f * _hoverAlpha) : (0.28f * _hoverAlpha);
                if (onlineBorderWeight > 0.02f)
                {
                    borderCol = GraphicsHelper.LerpColor(UiTheme.SurfaceBorder, ledColor, onlineBorderWeight);
                }
            }

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 9f * s))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen border = new Pen(borderCol, penW))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);

                if (invitePulse)
                {
                    // Orbiting specular gleam along the pill edge
                    double rad = _gleamAngleDeg * Math.PI / 180.0;
                    float gx = Width * 0.5f + (float)Math.Cos(rad) * (Width * 0.48f);
                    float gy = Height * 0.5f + (float)Math.Sin(rad) * (Height * 0.54f);
                    float spotR = 34f * s;
                    Color gleamCenter = UiTheme.IsLight ? Color.FromArgb(165, 110, 122, 148) : Color.FromArgb(205, 224, 232, 250);
                    Color gleamEdge = Color.FromArgb(0, gleamCenter);
                    using (GraphicsPath spotPath = new GraphicsPath())
                    {
                        spotPath.AddEllipse(gx - spotR, gy - spotR, spotR * 2f, spotR * 2f);
                        using (PathGradientBrush spotBrush = new PathGradientBrush(spotPath))
                        {
                            spotBrush.CenterColor = gleamCenter;
                            spotBrush.SurroundColors = new Color[] { gleamEdge };
                            using (Pen softGleam = new Pen(spotBrush, 2.2f * s))
                            using (Pen crispGleam = new Pen(spotBrush, 1.15f * s))
                            {
                                g.DrawPath(softGleam, path);
                                g.DrawPath(crispGleam, path);
                            }
                        }
                    }
                }
            }

            float ledCx = 13.5f * s;
            float ledCy = Height * 0.5f;
            DrawNeonIndicator(g, ledCx, ledCy, ledColor, neonPower, isNeon, s);

            Color nameColor;
            if (invitePulse)
            {
                nameColor = GraphicsHelper.LerpColor(UiTheme.TextMuted, UiTheme.TextPrimary, 0.55f + 0.35f * pulse);
            }
            else
            {
                nameColor = (_state == ServiceLampState.Idle) ? UiTheme.TextMuted : UiTheme.TextPrimary;
            }

            using (StringFormat sf = new StringFormat())
            using (SolidBrush nb = new SolidBrush(nameColor))
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(_serviceName, _nameFont, nb, new RectangleF(23f * s, 0.5f, Width - 26f * s, Height - 1f), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_nameFont != null) { _nameFont.Dispose(); _nameFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class AccentNoticeBanner : Control
    {
        private string _noticeText;
        private Font _badgeFont;
        private Font _textFont;

        public AccentNoticeBanner()
        {
            _noticeText = "Только для опытных: правки могут нарушить обход";
            _badgeFont = UiFonts.CreateSmall(7.8f, true);
            _textFont = UiFonts.CreateSmall(7.5f, true);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = UiScale.Sz(284, 32);
        }

        public string NoticeText
        {
            get { return _noticeText; }
            set { _noticeText = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bg = UiTheme.IsLight ? Color.FromArgb(250, 241, 226) : Color.FromArgb(37, 29, 17);
            Color border = UiTheme.IsLight ? Color.FromArgb(228, 198, 146) : Color.FromArgb(92, 67, 26);
            Color badgeBg = UiTheme.IsLight ? Color.FromArgb(184, 107, 9) : Color.FromArgb(240, 184, 76);
            Color badgeFg = UiTheme.IsLight ? Color.White : Color.FromArgb(26, 20, 10);
            Color txtCol = UiTheme.IsLight ? Color.FromArgb(128, 74, 10) : Color.FromArgb(236, 196, 116);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 8f * s))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(border, penW))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            float badgeSize = 15f * s;
            float bx = 9f * s;
            float by = (Height - badgeSize) * 0.5f;
            using (SolidBrush bb = new SolidBrush(badgeBg))
            using (SolidBrush bf = new SolidBrush(badgeFg))
            using (StringFormat sfC = new StringFormat())
            {
                sfC.Alignment = StringAlignment.Center;
                sfC.LineAlignment = StringAlignment.Center;
                g.FillEllipse(bb, bx, by, badgeSize, badgeSize);
                g.DrawString("!", _badgeFont, bf, new RectangleF(bx, by + 0.5f, badgeSize, badgeSize), sfC);
            }

            using (StringFormat sfT = new StringFormat())
            using (SolidBrush tb = new SolidBrush(txtCol))
            {
                sfT.Alignment = StringAlignment.Near;
                sfT.LineAlignment = StringAlignment.Center;
                sfT.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(_noticeText, _textFont, tb, new RectangleF(29f * s, 0.5f, Width - 35f * s, Height - 1f), sfT);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_badgeFont != null) { _badgeFont.Dispose(); _badgeFont = null; }
                if (_textFont != null) { _textFont.Dispose(); _textFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public sealed class WispDropdownPopup : Form
    {
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int RowHeight = 28;
        private const int PadY = 5;
        private const int PadX = 5;

        private readonly List<ZapretListFile> _items = new List<ZapretListFile>();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private Font _font;
        private Control _anchorControl;
        private OutsideClickFilter _filter;

        public event EventHandler ItemSelected;
        public event EventHandler PopupClosed;

        public WispDropdownPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            DoubleBuffered = true;
            _font = UiFonts.CreateSmall(8.5f, false);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        public void SetItemsAndOpen(Control anchor, List<ZapretListFile> items, int selectedIndex)
        {
            _anchorControl = anchor;
            _items.Clear();
            if (items != null) _items.AddRange(items);
            _selectedIndex = selectedIndex;
            _hoverIndex = -1;

            int count = _items.Count;
            if (count <= 0) return;

            int popW = Math.Max(anchor.Width, 240);
            int popH = PadY * 2 + count * RowHeight;

            Point anchorScreen = anchor.PointToScreen(new Point(0, anchor.Height + 3));
            Rectangle work = Screen.FromControl(anchor).WorkingArea;
            int x = anchorScreen.X;
            int y = anchorScreen.Y;
            if (y + popH > work.Bottom - 6)
            {
                Point above = anchor.PointToScreen(new Point(0, -popH - 3));
                if (above.Y >= work.Top + 6) y = above.Y;
            }
            if (x + popW > work.Right - 6) x = work.Right - 6 - popW;
            if (x < work.Left + 6) x = work.Left + 6;

            SetBounds(x, y, popW, popH);
            if (!Visible) Show(anchor.FindForm());
            else Invalidate();
            InstallFilter();
        }

        public void ClosePopup()
        {
            RemoveFilter();
            if (Visible)
            {
                Hide();
                EventHandler h = PopupClosed;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private void InstallFilter()
        {
            if (_filter == null)
            {
                _filter = new OutsideClickFilter(this);
                Application.AddMessageFilter(_filter);
            }
        }

        private void RemoveFilter()
        {
            if (_filter != null)
            {
                Application.RemoveMessageFilter(_filter);
                _filter = null;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = (e.Y - PadY) / RowHeight;
            if (e.Y < PadY || idx < 0 || idx >= _items.Count) idx = -1;
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = (e.Y - PadY) / RowHeight;
            if (e.Y >= PadY && idx >= 0 && idx < _items.Count)
            {
                _selectedIndex = idx;
                ClosePopup();
                EventHandler h = ItemSelected;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public int SelectedIndex { get { return _selectedIndex; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            RectangleF outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath borderPath = GraphicsHelper.CreateRoundedRect(outer, 9f))
            using (SolidBrush bgBrush = new SolidBrush(UiTheme.Surface))
            using (Pen borderPen = new Pen(UiTheme.SurfaceBorderStrong, 1f))
            {
                g.FillPath(bgBrush, borderPath);
                g.DrawPath(borderPen, borderPath);
            }

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                for (int i = 0; i < _items.Count; i++)
                {
                    float ry = PadY + i * RowHeight;
                    RectangleF rowRect = new RectangleF(PadX, ry, Width - PadX * 2f, RowHeight);
                    bool selected = (i == _selectedIndex);
                    bool hovered = (i == _hoverIndex);

                    if (hovered || selected)
                    {
                        Color rowBg = hovered
                            ? UiTheme.SurfaceElevated
                            : GraphicsHelper.LerpColor(UiTheme.Surface, UiTheme.StateAccent, UiTheme.IsLight ? 0.10f : 0.14f);
                        using (GraphicsPath rp = GraphicsHelper.CreateRoundedRect(rowRect, 6f))
                        using (SolidBrush rb = new SolidBrush(rowBg))
                        {
                            g.FillPath(rb, rp);
                        }
                    }

                    if (selected)
                    {
                        using (SolidBrush db = new SolidBrush(UiTheme.StateAccent))
                        {
                            g.FillEllipse(db, PadX + 8f, ry + RowHeight * 0.5f - 2.5f, 5f, 5f);
                        }
                    }

                    Color txtCol = selected
                        ? UiTheme.TextPrimary
                        : (hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary);
                    using (SolidBrush tb = new SolidBrush(txtCol))
                    {
                        g.DrawString(_items[i].DisplayName, _font, tb, new RectangleF(PadX + 20f, ry, Width - PadX * 2f - 26f, RowHeight), sf);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            RemoveFilter();
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }

        private sealed class OutsideClickFilter : IMessageFilter
        {
            private const int WM_LBUTTONDOWN = 0x0201;
            private const int WM_RBUTTONDOWN = 0x0204;
            private const int WM_NCLBUTTONDOWN = 0x00A1;
            private const int WM_KEYDOWN = 0x0100;
            private readonly WispDropdownPopup _owner;

            public OutsideClickFilter(WispDropdownPopup owner)
            {
                _owner = owner;
            }

            public bool PreFilterMessage(ref Message m)
            {
                if (_owner == null || _owner.IsDisposed || !_owner.Visible) return false;

                if (m.Msg == WM_KEYDOWN && m.WParam.ToInt32() == (int)Keys.Escape)
                {
                    _owner.ClosePopup();
                    return true;
                }

                if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN)
                {
                    Point cur = Cursor.Position;
                    if (_owner.Bounds.Contains(cur)) return false;
                    if (_owner._anchorControl != null && !_owner._anchorControl.IsDisposed)
                    {
                        Rectangle anchorRect = _owner._anchorControl.RectangleToScreen(_owner._anchorControl.ClientRectangle);
                        if (anchorRect.Contains(cur)) return false;
                    }
                    _owner.ClosePopup();
                }
                return false;
            }
        }
    }

    public class WispListSelector : Control
    {
        private readonly List<ZapretListFile> _items = new List<ZapretListFile>();
        private int _selectedIndex = -1;
        private bool _isHovered;
        private float _hoverAlpha;
        private Font _textFont;
        private WispDropdownPopup _popup;
        private bool _isMenuOpen;
        private int _menuClosedTick;

        public event EventHandler SelectedIndexChanged;

        public WispListSelector()
        {
            _textFont = UiFonts.CreateSmall(8.6f, false);

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            Size = new Size(284, 30);
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= -1 && value < _items.Count && _selectedIndex != value)
                {
                    _selectedIndex = value;
                    Invalidate();
                    EventHandler handler = SelectedIndexChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        public ZapretListFile SelectedItem
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count)
                {
                    return _items[_selectedIndex];
                }
                return null;
            }
        }

        public void SetItems(List<ZapretListFile> items)
        {
            _items.Clear();
            if (items != null)
            {
                _items.AddRange(items);
            }
            _selectedIndex = _items.Count > 0 ? 0 : -1;
            Invalidate();
            EventHandler handler = SelectedIndexChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public bool StepAnimation(float dt)
        {
            float target = _isHovered ? 1f : 0f;
            float diff = target - _hoverAlpha;
            if (Math.Abs(diff) < 0.005f)
            {
                if (_hoverAlpha != target) { _hoverAlpha = target; Invalidate(); return true; }
                return false;
            }
            _hoverAlpha += diff * (1f - (float)Math.Exp(-dt * 14.0));
            Invalidate();
            return true;
        }

        public bool IsMenuOpen
        {
            get { return _isMenuOpen; }
        }

        public void RefreshDisplayText()
        {
            Invalidate();
        }

        public bool ShouldSuppressOpenOnClick(int nowTick)
        {
            if (_isMenuOpen || (_popup != null && _popup.Visible)) return true;
            return unchecked(nowTick - _menuClosedTick) < 180;
        }

        public void CloseDropdown()
        {
            if (_popup != null && _popup.Visible)
            {
                _popup.ClosePopup();
            }
        }

        public WispDropdownPopup GetPopupForPreview()
        {
            ShowDropdownMenu();
            return _popup;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && _items.Count > 0)
            {
                Focus();
                if (_isMenuOpen || (_popup != null && _popup.Visible))
                {
                    CloseDropdown();
                    return;
                }
                if (ShouldSuppressOpenOnClick(Environment.TickCount))
                {
                    return;
                }
                ShowDropdownMenu();
            }
        }

        private void ShowDropdownMenu()
        {
            if (_popup == null || _popup.IsDisposed)
            {
                _popup = new WispDropdownPopup();
                _popup.ItemSelected += delegate(object sender, EventArgs e)
                {
                    SelectedIndex = _popup.SelectedIndex;
                };
                _popup.PopupClosed += delegate(object sender, EventArgs e)
                {
                    _isMenuOpen = false;
                    _menuClosedTick = Environment.TickCount;
                    Invalidate();
                };
            }

            _isMenuOpen = true;
            Invalidate();
            _popup.SetItemsAndOpen(this, _items, _selectedIndex);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bgIdle = UiTheme.InputBg;
            Color bgHov = UiTheme.SurfaceElevated;
            Color bg = GraphicsHelper.LerpColor(bgIdle, bgHov, _isMenuOpen ? 1f : _hoverAlpha);

            Color borderIdle = UiTheme.InputBorder;
            Color borderHov = GraphicsHelper.LerpColor(borderIdle, UiTheme.StateAccent, 0.48f);
            Color borderCol = GraphicsHelper.LerpColor(borderIdle, borderHov, _isMenuOpen ? 1f : _hoverAlpha);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 8f))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen border = new Pen(borderCol, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            string text = (_selectedIndex >= 0 && _selectedIndex < _items.Count)
                ? _items[_selectedIndex].DisplayName
                : WispStrings.ListsNoneAvailable;

            using (StringFormat sf = new StringFormat())
            using (SolidBrush tb = new SolidBrush(UiTheme.TextPrimary))
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, _textFont, tb, new RectangleF(10f, 0.5f, Width - 34f, Height - 1f), sf);
            }

            // Crisp vector chevron on the right (flips up when dropdown is open)
            float cx = Width - 15f;
            float cy = Height * 0.5f;
            Color chevCol = GraphicsHelper.LerpColor(UiTheme.TextMuted, UiTheme.TextPrimary, _isMenuOpen ? 1f : _hoverAlpha);
            using (Pen p = new Pen(chevCol, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                if (_isMenuOpen)
                {
                    g.DrawLine(p, cx - 4.0f, cy + 2.0f, cx, cy - 2.0f);
                    g.DrawLine(p, cx, cy - 2.0f, cx + 4.0f, cy + 2.0f);
                }
                else
                {
                    g.DrawLine(p, cx - 4.0f, cy - 1.8f, cx, cy + 2.2f);
                    g.DrawLine(p, cx, cy + 2.2f, cx + 4.0f, cy - 1.8f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_popup != null) { _popup.Dispose(); _popup = null; }
                if (_textFont != null) { _textFont.Dispose(); _textFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class WispListFileGrid : Control
    {
        private const int Cols = 2;
        private int ChipH { get { return UiScale.Px(23); } }
        private int GapX { get { return UiScale.Px(6); } }
        private int GapY { get { return UiScale.Px(4); } }

        private readonly List<ZapretListFile> _items = new List<ZapretListFile>();
        private int _selectedIndex = -1;
        private int _hoverIndex = -1;
        private int _scrollRow;
        private Font _font;

        public event EventHandler SelectedIndexChanged;
        public event EventHandler HoveredItemChanged;

        public WispListFileGrid()
        {
            _font = UiFonts.CreateSmall(7.8f, false);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(284, 106);
            Cursor = Cursors.Hand;
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                if (value >= -1 && value < _items.Count && _selectedIndex != value)
                {
                    _selectedIndex = value;
                    Invalidate();
                    EventHandler h = SelectedIndexChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public ZapretListFile SelectedItem
        {
            get
            {
                if (_selectedIndex >= 0 && _selectedIndex < _items.Count) return _items[_selectedIndex];
                return null;
            }
        }

        public int HoveredIndex { get { return _hoverIndex; } }

        public ZapretListFile HoveredItem
        {
            get
            {
                if (_hoverIndex >= 0 && _hoverIndex < _items.Count) return _items[_hoverIndex];
                return null;
            }
        }

        public void SetItems(List<ZapretListFile> items)
        {
            _items.Clear();
            if (items != null) _items.AddRange(items);
            _scrollRow = 0;
            _hoverIndex = -1;
            _selectedIndex = _items.Count > 0 ? 0 : -1;
            Invalidate();
            EventHandler h = SelectedIndexChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        public void RefreshDisplayText()
        {
            Invalidate();
        }

        private int HitChip(int x, int y)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height) return -1;
            float colW = (Width - GapX) * 0.5f;
            int col = (x < colW) ? 0 : ((x >= colW + GapX) ? 1 : -1);
            if (col < 0) return -1;

            int rowStride = ChipH + GapY;
            int rowOffset = y / rowStride;
            int remY = y % rowStride;
            if (remY > ChipH) return -1;

            int idx = (_scrollRow + rowOffset) * Cols + col;
            if (idx < 0 || idx >= _items.Count) return -1;
            return idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitChip(e.X, e.Y);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();
                EventHandler h = HoveredItemChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverIndex != -1)
            {
                _hoverIndex = -1;
                Invalidate();
                EventHandler h = HoveredItemChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitChip(e.X, e.Y);
            if (idx >= 0 && idx < _items.Count)
            {
                SelectedIndex = idx;
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int totalRows = (_items.Count + Cols - 1) / Cols;
            int maxScroll = Math.Max(0, totalRows - 4);
            if (maxScroll <= 0) return;
            int next = _scrollRow + (e.Delta > 0 ? -1 : 1);
            if (next < 0) next = 0;
            if (next > maxScroll) next = maxScroll;
            if (next != _scrollRow)
            {
                _scrollRow = next;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            int chipH = ChipH;
            int gapX = GapX;
            int gapY = GapY;
            float colW = (Width - gapX) * 0.5f;
            int visibleRows = 4;
            Color accent = UiTheme.StateAccent;

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Near;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;

                for (int r = 0; r < visibleRows; r++)
                {
                    for (int c = 0; c < Cols; c++)
                    {
                        int idx = (_scrollRow + r) * Cols + c;
                        if (idx >= _items.Count) break;

                        float x = c * (colW + gapX);
                        float y = r * (chipH + gapY);
                        RectangleF rect = new RectangleF(x + 0.5f, y + 0.5f, colW - 1f, chipH - 1f);

                        bool selected = (idx == _selectedIndex);
                        bool hovered = (idx == _hoverIndex);

                        Color bg = selected
                            ? GraphicsHelper.LerpColor(UiTheme.TrackBg, accent, UiTheme.IsLight ? 0.14f : 0.18f)
                            : (hovered ? UiTheme.SurfaceElevated : UiTheme.TrackBg);
                        Color border = selected
                            ? accent
                            : (hovered ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder);

                        using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 6.5f * s))
                        using (SolidBrush fill = new SolidBrush(bg))
                        using (Pen pen = new Pen(border, (selected ? 1.25f : 1.0f) * s))
                        {
                            g.FillPath(fill, path);
                            g.DrawPath(pen, path);
                        }

                        if (selected)
                        {
                            float d = 4.6f * s;
                            using (SolidBrush dot = new SolidBrush(accent))
                            {
                                g.FillEllipse(dot, x + 7f * s, y + (chipH - d) * 0.5f, d, d);
                            }
                        }

                        float textPadLeft = (selected ? 15f : 8f) * s;
                        Color txtCol = selected
                            ? UiTheme.TextPrimary
                            : (hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary);
                        using (SolidBrush tb = new SolidBrush(txtCol))
                        {
                            string label = WispStrings.ListsChipShortName(_items[idx].FileName);
                            g.DrawString(label, _font, tb, new RectangleF(x + textPadLeft, y, colW - textPadLeft - 5f * s, chipH), sf);
                        }
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public enum DarkButtonStyle
    {
        Secondary,
        Primary,
        Danger
    }

    public class DarkButton : Control
    {
        private DarkButtonStyle _buttonStyle;
        private DialogResult _dialogResult;
        private bool _isHovered;
        private bool _isPressed;
        private float _hoverAlpha;

        public DarkButton()
        {
            _buttonStyle = DarkButtonStyle.Secondary;
            _dialogResult = DialogResult.None;

            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.Selectable,
                true);
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            ForeColor = UiTheme.TextPrimary;
            Font = UiFonts.CreateText(9.3f, true);
            Size = UiScale.Sz(120, 38);
            Cursor = Cursors.Hand;
        }

        public DarkButtonStyle ButtonStyle
        {
            get { return _buttonStyle; }
            set { _buttonStyle = value; Invalidate(); }
        }

        public DialogResult DialogResult
        {
            get { return _dialogResult; }
            set { _dialogResult = value; }
        }

        public bool StepAnimation(float dt)
        {
            float target = _isHovered ? 1f : 0f;
            float diff = target - _hoverAlpha;
            if (Math.Abs(diff) < 0.005f)
            {
                if (_hoverAlpha != target) { _hoverAlpha = target; Invalidate(); return true; }
                return false;
            }
            _hoverAlpha += diff * (1f - (float)Math.Exp(-dt * 14.0));
            Invalidate();
            return true;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _isHovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _isHovered = false; _isPressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); _isPressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); _isPressed = false; Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (_dialogResult != DialogResult.None)
            {
                Form parentForm = FindForm();
                if (parentForm != null) parentForm.DialogResult = _dialogResult;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bg;
            Color border;
            Color fg;

            if (_buttonStyle == DarkButtonStyle.Primary)
            {
                if (UiTheme.IsLight)
                {
                    Color idle = Color.FromArgb(38, 32, 29);
                    Color hov = Color.FromArgb(54, 45, 41);
                    bg = _isPressed ? Color.FromArgb(68, 56, 51) : GraphicsHelper.LerpColor(idle, hov, _hoverAlpha);
                    border = bg;
                    fg = Color.FromArgb(252, 249, 245);
                }
                else
                {
                    Color idle = Color.FromArgb(238, 239, 246);
                    Color hov = Color.White;
                    bg = _isPressed ? Color.FromArgb(215, 217, 228) : GraphicsHelper.LerpColor(idle, hov, _hoverAlpha);
                    border = bg;
                    fg = Color.FromArgb(14, 14, 18);
                }
            }
            else if (_buttonStyle == DarkButtonStyle.Danger)
            {
                bg = _isPressed ? Color.FromArgb(165, 40, 48) : GraphicsHelper.LerpColor(UiTheme.Danger, UiTheme.DangerHover, _hoverAlpha);
                border = bg;
                fg = Color.White;
            }
            else
            {
                if (UiTheme.IsLight)
                {
                    bg = _isPressed ? Color.FromArgb(224, 227, 236) : GraphicsHelper.LerpColor(Color.FromArgb(244, 245, 249), Color.FromArgb(234, 237, 245), _hoverAlpha);
                    border = Color.FromArgb(212, 216, 228);
                    fg = GraphicsHelper.LerpColor(UiTheme.TextMuted, UiTheme.TextPrimary, _hoverAlpha * 0.6f);
                }
                else
                {
                    bg = _isPressed ? UiTheme.InputBg : GraphicsHelper.LerpColor(UiTheme.Surface, UiTheme.SurfaceElevated, _hoverAlpha);
                    border = UiTheme.SurfaceBorderStrong;
                    fg = GraphicsHelper.LerpColor(UiTheme.TextMuted, UiTheme.TextPrimary, _hoverAlpha * 0.6f);
                }
            }

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(rect, 10f * s))
            {
                using (SolidBrush fill = new SolidBrush(bg))
                {
                    g.FillPath(fill, path);
                }
                using (Pen pen = new Pen(border, penW))
                {
                    g.DrawPath(pen, path);
                }
            }

            using (StringFormat sf = new StringFormat())
            using (SolidBrush textBrush = new SolidBrush(fg))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(Text, Font, textBrush, rect, sf);
            }
        }
    }

    public class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return UiTheme.Surface; } }
        public override Color MenuBorder { get { return UiTheme.SurfaceBorder; } }
        public override Color MenuItemBorder { get { return UiTheme.SurfaceBorder; } }
        public override Color MenuItemSelected { get { return UiTheme.SurfaceElevated; } }
        public override Color MenuItemSelectedGradientBegin { get { return MenuItemSelected; } }
        public override Color MenuItemSelectedGradientEnd { get { return MenuItemSelected; } }
        public override Color ImageMarginGradientBegin { get { return UiTheme.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return UiTheme.Surface; } }
        public override Color ImageMarginGradientEnd { get { return UiTheme.Surface; } }
        public override Color SeparatorDark { get { return UiTheme.SurfaceBorder; } }
        public override Color SeparatorLight { get { return UiTheme.SurfaceBorder; } }
        public override Color CheckBackground { get { return MenuItemSelected; } }
        public override Color CheckSelectedBackground { get { return MenuItemSelected; } }
    }

    public class DarkTrayMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkTrayMenuRenderer() : base(new DarkColorTable())
        {
            RoundedEdges = true;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? UiTheme.TextPrimary : UiTheme.TextWhisper;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = UiTheme.TextMuted;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = e.ImageRectangle;
            using (SolidBrush b = new SolidBrush(UiTheme.StateAccent))
            {
                g.FillEllipse(b, r.X + 5, r.Y + 5, 6, 6);
            }
        }
    }

    public class WispSavedPresetEventArgs : EventArgs
    {
        public int SlotIndex { get; private set; }
        public WispSavedPresetEventArgs(int slotIndex) { SlotIndex = slotIndex; }
    }

    public class WispSavedPresetsStrip : Control
    {
        private readonly WispNamedPreset[] _slots = new WispNamedPreset[4];
        private WispCustomPalette _activePalette;
        private int _hoverSlot = -1;
        private bool _hoverDelete;
        private Font _nameFont;
        private Font _plusFont;

        public event EventHandler<WispSavedPresetEventArgs> ApplySlotRequested;
        public event EventHandler<WispSavedPresetEventArgs> SaveSlotRequested;
        public event EventHandler<WispSavedPresetEventArgs> DeleteSlotRequested;

        public WispSavedPresetsStrip()
        {
            _nameFont = UiFonts.CreateSmall(6.8f, true);
            _plusFont = UiFonts.CreateSmall(8.4f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(284, 44);
            Cursor = Cursors.Hand;
        }

        public void BindSlots(WispNamedPreset[] slots, WispCustomPalette activePalette)
        {
            for (int i = 0; i < 4; i++)
            {
                _slots[i] = (slots != null && i < slots.Length) ? slots[i] : null;
            }
            _activePalette = activePalette;
            Invalidate();
        }

        private RectangleF GetDeleteRect(float sx, float w)
        {
            float s = UiScale.Factor;
            return new RectangleF(sx + w - 14f * s, 2.5f * s, 11.5f * s, 11.5f * s);
        }

        private void HitTest(int x, int y, out int slot, out bool onDelete)
        {
            slot = -1;
            onDelete = false;
            if (x < 0 || x >= Width || y < 0 || y >= Height) return;
            float gap = 6f * UiScale.Factor;
            float w = (Width - gap * 3f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                float sx = i * (w + gap);
                if (x >= sx && x <= sx + w)
                {
                    slot = i;
                    if (_slots[i] != null && GetDeleteRect(sx, w).Contains(x, y))
                    {
                        onDelete = true;
                    }
                    return;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int slot;
            bool del;
            HitTest(e.X, e.Y, out slot, out del);
            if (slot != _hoverSlot || del != _hoverDelete)
            {
                _hoverSlot = slot;
                _hoverDelete = del;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverSlot != -1 || _hoverDelete)
            {
                _hoverSlot = -1;
                _hoverDelete = false;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int slot;
            bool del;
            HitTest(e.X, e.Y, out slot, out del);
            if (slot < 0 || slot > 3) return;

            if (e.Button == MouseButtons.Right)
            {
                EventHandler<WispSavedPresetEventArgs> sh = SaveSlotRequested;
                if (sh != null) sh(this, new WispSavedPresetEventArgs(slot));
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            if (_slots[slot] == null)
            {
                EventHandler<WispSavedPresetEventArgs> sh = SaveSlotRequested;
                if (sh != null) sh(this, new WispSavedPresetEventArgs(slot));
            }
            else if (del)
            {
                EventHandler<WispSavedPresetEventArgs> dh = DeleteSlotRequested;
                if (dh != null) dh(this, new WispSavedPresetEventArgs(slot));
            }
            else
            {
                EventHandler<WispSavedPresetEventArgs> ah = ApplySlotRequested;
                if (ah != null) ah(this, new WispSavedPresetEventArgs(slot));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Surface);

            float s = UiScale.Factor;
            float gap = 6f * s;
            float w = (Width - gap * 3f) / 4f;
            Color accent = UiTheme.StateAccent;

            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;

                for (int i = 0; i < 4; i++)
                {
                    float sx = i * (w + gap);
                    RectangleF r = new RectangleF(sx + 0.5f, 0.5f, w - 1f, Height - 1.5f);
                    WispNamedPreset p = _slots[i];
                    bool hov = (_hoverSlot == i);

                    if (p == null)
                    {
                        using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(r, 8f * s))
                        using (SolidBrush bg = new SolidBrush(hov ? UiTheme.SurfaceElevated : UiTheme.TrackBg))
                        using (Pen dashed = new Pen(hov ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder, Math.Max(1f, s)))
                        {
                            dashed.DashStyle = DashStyle.Dash;
                            g.FillPath(bg, path);
                            g.DrawPath(dashed, path);
                        }
                        using (SolidBrush pb = new SolidBrush(hov ? UiTheme.TextPrimary : UiTheme.TextMuted))
                        {
                            g.DrawString("+", _plusFont, pb, new RectangleF(sx, 3f * s, w, 16f * s), sf);
                            g.DrawString(WispStrings.ThemeStudioSaveSlotEmpty(i + 1), _nameFont, pb, new RectangleF(sx + 2f * s, Height - 17f * s, w - 4f * s, 13f * s), sf);
                        }
                    }
                    else
                    {
                        bool active = WispCustomPalette.AreEqual(p.Palette, _activePalette);
                        Color bg = active
                            ? GraphicsHelper.LerpColor(UiTheme.ThumbBg, accent, 0.16f)
                            : (hov ? UiTheme.SurfaceElevated : UiTheme.TrackBg);
                        Color br = active ? accent : (hov ? UiTheme.SurfaceBorderStrong : UiTheme.SurfaceBorder);

                        using (GraphicsPath path = GraphicsHelper.CreateRoundedRect(r, 8f * s))
                        using (SolidBrush fill = new SolidBrush(bg))
                        using (Pen pen = new Pen(br, (active ? 1.35f : 1f) * s))
                        {
                            g.FillPath(fill, path);
                            g.DrawPath(pen, path);
                        }

                        // Mini palette swatches (Background, Surface, OffNeon, OnNeon)
                        float dotY = 9f * s;
                        float dotD = 7f * s;
                        float cx = sx + w * 0.5f - (hov ? 3f * s : 0f);
                        using (SolidBrush b0 = new SolidBrush(p.Palette.Background))
                        using (SolidBrush b1 = new SolidBrush(p.Palette.Surface))
                        using (SolidBrush b2 = new SolidBrush(p.Palette.OfflineNeon))
                        using (SolidBrush b3 = new SolidBrush(p.Palette.OnlineNeon))
                        using (Pen dp = new Pen(UiTheme.SurfaceBorderStrong, Math.Max(0.8f, 0.8f * s)))
                        {
                            g.FillEllipse(b0, cx - 15f * s, dotY, dotD, dotD);
                            g.DrawEllipse(dp, cx - 15f * s, dotY, dotD, dotD);
                            g.FillEllipse(b1, cx - 6f * s, dotY, dotD, dotD);
                            g.DrawEllipse(dp, cx - 6f * s, dotY, dotD, dotD);
                            g.FillEllipse(b2, cx + 3f * s, dotY, dotD, dotD);
                            g.FillEllipse(b3, cx + 11f * s, dotY, dotD, dotD);
                        }

                        if (hov)
                        {
                            RectangleF delRect = GetDeleteRect(sx, w);
                            float pad = 3.4f * s;
                            using (SolidBrush db = new SolidBrush(_hoverDelete ? UiTheme.Danger : Color.FromArgb(180, UiTheme.SurfaceBorderStrong)))
                            using (Pen xp = new Pen(Color.White, 1.15f * s))
                            {
                                xp.StartCap = LineCap.Round;
                                xp.EndCap = LineCap.Round;
                                g.FillEllipse(db, delRect);
                                g.DrawLine(xp, delRect.X + pad, delRect.Y + pad, delRect.Right - pad, delRect.Bottom - pad);
                                g.DrawLine(xp, delRect.Right - pad, delRect.Y + pad, delRect.X + pad, delRect.Bottom - pad);
                            }
                        }

                        using (SolidBrush tb = new SolidBrush(active ? UiTheme.TextPrimary : UiTheme.TextSecondary))
                        {
                            g.DrawString(p.Name, _nameFont, tb, new RectangleF(sx + 3f * s, Height - 18f * s, w - 6f * s, 14f * s), sf);
                        }
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_nameFont != null) { _nameFont.Dispose(); _nameFont = null; }
                if (_plusFont != null) { _plusFont.Dispose(); _plusFont = null; }
            }
            base.Dispose(disposing);
        }
    }

    public class WispPresetNameDialog : Form
    {
        private TextBox _input;

        public string PresetName { get { return _input.Text; } }

        public WispPresetNameDialog(string defaultName)
        {
            Text = WispStrings.PresetDialogTitle;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = UiTheme.IsLight ? UiTheme.Surface : Color.FromArgb(16, 16, 22);
            ForeColor = UiTheme.TextPrimary;
            ClientSize = UiScale.Sz(272, 134);
            DoubleBuffered = true;
            KeyPreview = true;

            Label title = new Label();
            title.Text = WispStrings.PresetDialogTitle;
            title.Font = UiFonts.CreateDisplay(10.5f, true);
            title.ForeColor = UiTheme.TextPrimary;
            title.BackColor = Color.Transparent;
            title.SetBounds(UiScale.Px(16), UiScale.Px(12), UiScale.Px(240), UiScale.Px(20));

            Label hint = new Label();
            hint.Text = WispStrings.PresetDialogHint;
            hint.Font = UiFonts.CreateSmall(8.0f, false);
            hint.ForeColor = UiTheme.TextMuted;
            hint.BackColor = Color.Transparent;
            hint.SetBounds(UiScale.Px(16), UiScale.Px(36), UiScale.Px(240), UiScale.Px(16));

            Panel inputBox = new Panel();
            inputBox.BackColor = UiTheme.InputBorder;
            inputBox.Padding = new Padding(Math.Max(1, UiScale.Px(1)));
            inputBox.SetBounds(UiScale.Px(16), UiScale.Px(56), UiScale.Px(240), UiScale.Px(26));

            Panel inputInner = new Panel();
            inputInner.BackColor = UiTheme.InputBg;
            inputInner.Padding = UiScale.Pad(7, 4, 7, 3);
            inputInner.Dock = DockStyle.Fill;

            _input = new TextBox();
            _input.BorderStyle = BorderStyle.None;
            _input.BackColor = UiTheme.InputBg;
            _input.ForeColor = UiTheme.TextPrimary;
            _input.Font = UiFonts.CreateText(9.0f, false);
            _input.MaxLength = 14;
            _input.Text = defaultName ?? string.Empty;
            _input.Dock = DockStyle.Fill;
            _input.SelectAll();

            inputInner.Controls.Add(_input);
            inputBox.Controls.Add(inputInner);

            DarkButton saveBtn = new DarkButton();
            saveBtn.Text = WispStrings.PresetDialogSave;
            saveBtn.ButtonStyle = DarkButtonStyle.Primary;
            saveBtn.SetBounds(UiScale.Px(16), UiScale.Px(92), UiScale.Px(114), UiScale.Px(30));
            saveBtn.Click += delegate(object sender, EventArgs e)
            {
                DialogResult = DialogResult.OK;
                Close();
            };

            DarkButton cancelBtn = new DarkButton();
            cancelBtn.Text = WispStrings.PresetDialogCancel;
            cancelBtn.ButtonStyle = DarkButtonStyle.Secondary;
            cancelBtn.SetBounds(UiScale.Px(142), UiScale.Px(92), UiScale.Px(114), UiScale.Px(30));
            cancelBtn.Click += delegate(object sender, EventArgs e)
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };

            Controls.Add(title);
            Controls.Add(hint);
            Controls.Add(inputBox);
            Controls.Add(saveBtn);
            Controls.Add(cancelBtn);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter)
            {
                DialogResult = DialogResult.OK;
                Close();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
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
            using (Pen borderPen = new Pen(UiTheme.SurfaceBorderStrong, 1f))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }
    }

    public class WispFooterUpdateButton : Control
    {
        private bool _hovered;
        private bool _isChecking;
        private bool _hasUpdateBadge;
        private Font _font;

        public bool IsChecking
        {
            get { return _isChecking; }
            set { if (_isChecking != value) { _isChecking = value; Invalidate(); } }
        }

        public bool HasUpdateBadge
        {
            get { return _hasUpdateBadge; }
            set { if (_hasUpdateBadge != value) { _hasUpdateBadge = value; Invalidate(); } }
        }

        public WispFooterUpdateButton()
        {
            _font = UiFonts.CreateSmall(7.4f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(98, 24);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Background);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            Color accent = UiTheme.StateAccent;
            Color bg = _hovered ? UiTheme.SurfaceElevated : UiTheme.TrackBg;
            Color br = _hovered ? accent : (_hasUpdateBadge ? Color.FromArgb(165, accent) : UiTheme.SurfaceBorder);

            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath p = GraphicsHelper.CreateRoundedRect(rect, 7.5f * s))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(br, penW))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }

            // Tiny crisp refresh-arrows glyph on left
            float gx = 13.5f * s;
            float gy = Height * 0.5f;
            float gr = 4.2f * s;
            Color glyphCol = _hovered || _hasUpdateBadge ? accent : UiTheme.TextMuted;
            using (Pen gp = new Pen(glyphCol, 1.35f * s))
            {
                gp.StartCap = LineCap.Round;
                gp.EndCap = LineCap.Round;
                g.DrawArc(gp, gx - gr, gy - gr, gr * 2f, gr * 2f, -155f, 125f);
                g.DrawArc(gp, gx - gr, gy - gr, gr * 2f, gr * 2f, 25f, 125f);
            }

            string text = _isChecking ? WispStrings.SettingsCheckingBtn : WispStrings.SettingsUpdatesBtn;
            using (StringFormat sf = new StringFormat())
            using (SolidBrush tb = new SolidBrush(_hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, _font, tb, new RectangleF(19f * s, 1f, Width - (_hasUpdateBadge ? 29f : 22f) * s, Height - 2f), sf);
            }

            if (_hasUpdateBadge && !_isChecking)
            {
                using (SolidBrush dotGlow = new SolidBrush(Color.FromArgb(85, accent)))
                using (SolidBrush dotCore = new SolidBrush(accent))
                {
                    float rGlow = 4.5f * s;
                    float rCore = 2.5f * s;
                    float dcx = Width - 9f * s;
                    g.FillEllipse(dotGlow, dcx - rGlow, gy - rGlow, rGlow * 2f, rGlow * 2f);
                    g.FillEllipse(dotCore, dcx - rCore, gy - rCore, rCore * 2f, rCore * 2f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public class WispFooterShortcutButton : Control
    {
        private bool _hovered;
        private bool _showDoneState;
        private Font _font;

        public bool ShowDoneState
        {
            get { return _showDoneState; }
            set { if (_showDoneState != value) { _showDoneState = value; Invalidate(); } }
        }

        public WispFooterShortcutButton()
        {
            _font = UiFonts.CreateSmall(7.4f, true);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            DoubleBuffered = true;
            Size = UiScale.Sz(70, 24);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UiTheme.Background);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            Color accent = _showDoneState ? UiTheme.OnlineMint : UiTheme.StateAccent;
            Color bg = _hovered ? UiTheme.SurfaceElevated : UiTheme.TrackBg;
            Color br = _showDoneState ? accent : (_hovered ? accent : UiTheme.SurfaceBorder);

            RectangleF rect = new RectangleF(0.5f * penW, 0.5f * penW, Width - 1.5f * penW, Height - 1.5f * penW);
            using (GraphicsPath p = GraphicsHelper.CreateRoundedRect(rect, 7.5f * s))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen pen = new Pen(br, penW))
            {
                g.FillPath(fill, p);
                g.DrawPath(pen, p);
            }

            if (!_showDoneState)
            {
                // Tiny crisp shortcut glyph (rounded square + launch arrow)
                float gx = 10f * s;
                float gy = Height * 0.5f - 4f * s;
                Color gCol = _hovered ? accent : UiTheme.TextMuted;
                using (Pen gp = new Pen(gCol, 1.25f * s))
                {
                    gp.StartCap = LineCap.Round;
                    gp.EndCap = LineCap.Round;
                    gp.LineJoin = LineJoin.Round;
                    g.DrawLine(gp, gx, gy + 2f * s, gx, gy + 7.5f * s);
                    g.DrawLine(gp, gx, gy + 7.5f * s, gx + 5.5f * s, gy + 7.5f * s);
                    g.DrawLine(gp, gx + 2.5f * s, gy + 5f * s, gx + 7.5f * s, gy);
                    g.DrawLine(gp, gx + 4.3f * s, gy, gx + 7.5f * s, gy);
                    g.DrawLine(gp, gx + 7.5f * s, gy, gx + 7.5f * s, gy + 3.2f * s);
                }
            }

            string text = _showDoneState ? WispStrings.SettingsShortcutDone : WispStrings.SettingsShortcutBtn;
            float textX = (_showDoneState ? 4f : 19f) * s;
            float textW = Width - (_showDoneState ? 8f : 22f) * s;
            using (StringFormat sf = new StringFormat())
            using (SolidBrush tb = new SolidBrush(_showDoneState ? UiTheme.OnlineMint : (_hovered ? UiTheme.TextPrimary : UiTheme.TextSecondary)))
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                g.DrawString(text, _font, tb, new RectangleF(textX, 1f, textW, Height - 2f), sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _font != null) { _font.Dispose(); _font = null; }
            base.Dispose(disposing);
        }
    }

    public static class WispShortcutHelper
    {
        public static bool CreateDesktopAndStartMenuShortcuts(string exePath, out string errorMsg)
        {
            errorMsg = string.Empty;
            try
            {
                if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                {
                    exePath = Application.ExecutablePath;
                }
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "WISP.lnk");
                string startMenuLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "WISP.lnk");

                bool ok1 = CreateShortcutAtPath(desktopLnk, exePath);
                bool ok2 = CreateShortcutAtPath(startMenuLnk, exePath);
                return ok1 || ok2;
            }
            catch (Exception ex)
            {
                errorMsg = ex.Message;
                return false;
            }
        }

        public static bool CreateShortcutAtPath(string lnkPath, string exePath)
        {
            if (string.IsNullOrEmpty(lnkPath) || string.IsNullOrEmpty(exePath)) return false;

            string dir = Path.GetDirectoryName(lnkPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;

            object shell = null;
            object shortcut = null;
            try
            {
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exePath) ?? string.Empty });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { "WISP \u2014 DPI Bypass" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                return File.Exists(lnkPath);
            }
            finally
            {
                if (shortcut != null && Marshal.IsComObject(shortcut)) { try { Marshal.ReleaseComObject(shortcut); } catch { } }
                if (shell != null && Marshal.IsComObject(shell)) { try { Marshal.ReleaseComObject(shell); } catch { } }
            }
        }
    }
}
