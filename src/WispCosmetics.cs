using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZapretGUI
{
    public enum GhostCosmeticId
    {
        None = 0,
        Horns = 1,
        Halo = 2,
        Bucket = 3,
        Banana = 4,
        Cone = 5,
        StrawHat = 6,
        Duck = 7,
        GitHub = 8
    }

    public static class WispAchievements
    {
        public const string FirstBypass = "first_bypass";
        public const string CustomTheme = "custom_theme";
        public const string FirstTelegram = "first_telegram";
        public const string DialExplorer = "dial_explorer";
        public const string ListsInspector = "lists_inspector";
        public const string GrandLine = "grand_line";
        public const string OpenSource = "open_source";
        public const string OneHourUsage = "one_hour";
        public const int OneHourThresholdSeconds = 3600;

        public static string GetRequiredAchievement(GhostCosmeticId id)
        {
            switch (id)
            {
                case GhostCosmeticId.Halo: return FirstBypass;
                case GhostCosmeticId.Horns: return CustomTheme;
                case GhostCosmeticId.Bucket: return FirstTelegram;
                case GhostCosmeticId.Banana: return DialExplorer;
                case GhostCosmeticId.Cone: return ListsInspector;
                case GhostCosmeticId.StrawHat: return GrandLine;
                case GhostCosmeticId.GitHub: return OpenSource;
                default: return string.Empty;
            }
        }

        public static GhostCosmeticId GetRewardForAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return GhostCosmeticId.None;
            if (string.Equals(achievementId, FirstBypass, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.Halo;
            if (string.Equals(achievementId, CustomTheme, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.Horns;
            if (string.Equals(achievementId, FirstTelegram, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.Bucket;
            if (string.Equals(achievementId, DialExplorer, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.Banana;
            if (string.Equals(achievementId, ListsInspector, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.Cone;
            if (string.Equals(achievementId, GrandLine, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.StrawHat;
            if (string.Equals(achievementId, OpenSource, StringComparison.OrdinalIgnoreCase)) return GhostCosmeticId.GitHub;
            return GhostCosmeticId.None;
        }
    }

    public sealed class WispProgressState
    {
        private readonly HashSet<string> _unlockedAchievements = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public const int TotalCosmeticsCount = 9;

        public int TotalUsageSeconds { get; private set; }
        public GhostCosmeticId EquippedCosmetic { get; private set; }

        public WispProgressState()
        {
            EquippedCosmetic = GhostCosmeticId.None;
        }

        public void Load(string equippedKey, int totalUsageSec, string achievementsCsv)
        {
            _unlockedAchievements.Clear();
            TotalUsageSeconds = totalUsageSec < 0 ? 0 : totalUsageSec;

            if (!string.IsNullOrEmpty(achievementsCsv))
            {
                string[] parts = achievementsCsv.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string token = parts[i].Trim();
                    if (token.Length > 0)
                        _unlockedAchievements.Add(token);
                }
            }

            if (TotalUsageSeconds >= WispAchievements.OneHourThresholdSeconds)
                _unlockedAchievements.Add(WispAchievements.OneHourUsage);

            GhostCosmeticId parsed = ParseCosmeticKey(equippedKey);
            EquippedCosmetic = IsUnlocked(parsed) ? parsed : GhostCosmeticId.None;
        }

        public bool IsUnlocked(GhostCosmeticId id)
        {
            if (id == GhostCosmeticId.None || id == GhostCosmeticId.Duck)
                return true;

            string req = WispAchievements.GetRequiredAchievement(id);
            if (string.IsNullOrEmpty(req))
                return true;

            return _unlockedAchievements.Contains(req);
        }

        public bool HasAchievement(string achievementId)
        {
            return !string.IsNullOrEmpty(achievementId) && _unlockedAchievements.Contains(achievementId);
        }

        public int UnlockedCount()
        {
            int count = 0;
            for (int i = 0; i <= (int)GhostCosmeticId.GitHub; i++)
            {
                if (IsUnlocked((GhostCosmeticId)i)) count++;
            }
            return count;
        }

        public bool Equip(GhostCosmeticId id)
        {
            if (!IsUnlocked(id))
                return false;
            EquippedCosmetic = id;
            return true;
        }

        public bool TryUnlockAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId))
                return false;
            return _unlockedAchievements.Add(achievementId);
        }

        public bool AddActiveSeconds(int deltaSeconds)
        {
            if (deltaSeconds <= 0)
                return false;
            TotalUsageSeconds += deltaSeconds;
            if (TotalUsageSeconds >= WispAchievements.OneHourThresholdSeconds)
                return _unlockedAchievements.Add(WispAchievements.OneHourUsage);
            return false;
        }

        public string SerializeAchievements()
        {
            if (_unlockedAchievements.Count == 0)
                return string.Empty;

            List<string> ordered = new List<string>(_unlockedAchievements);
            ordered.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(",", ordered.ToArray());
        }

        public static string ToKey(GhostCosmeticId id)
        {
            switch (id)
            {
                case GhostCosmeticId.Horns: return "horns";
                case GhostCosmeticId.Halo: return "halo";
                case GhostCosmeticId.Bucket: return "bucket";
                case GhostCosmeticId.Banana: return "banana";
                case GhostCosmeticId.Cone: return "cone";
                case GhostCosmeticId.StrawHat: return "strawhat";
                case GhostCosmeticId.Duck: return "duck";
                case GhostCosmeticId.GitHub: return "github";
                default: return "none";
            }
        }

        public static GhostCosmeticId ParseCosmeticKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return GhostCosmeticId.None;

            string norm = key.Trim().ToLowerInvariant();
            if (norm == "horns" || norm == "cap") return GhostCosmeticId.Horns;
            if (norm == "halo") return GhostCosmeticId.Halo;
            if (norm == "bucket") return GhostCosmeticId.Bucket;
            if (norm == "banana") return GhostCosmeticId.Banana;
            if (norm == "cone") return GhostCosmeticId.Cone;
            if (norm == "strawhat" || norm == "luffy" || norm == "luffyhat") return GhostCosmeticId.StrawHat;
            if (norm == "duck") return GhostCosmeticId.Duck;
            if (norm == "github") return GhostCosmeticId.GitHub;
            return GhostCosmeticId.None;
        }
    }

    public static class WispCosmeticsRenderer
    {
        public static bool IsExclusive(GhostCosmeticId id)
        {
            return id == GhostCosmeticId.GitHub;
        }

        public static void DrawBehindGhost(Graphics g, GhostCosmeticId cosmetic, Color accent, float eyeShiftX, float eyeShiftY, float phase)
        {
            if (cosmetic != GhostCosmeticId.Horns &&
                cosmetic != GhostCosmeticId.Bucket &&
                cosmetic != GhostCosmeticId.Banana &&
                cosmetic != GhostCosmeticId.StrawHat &&
                cosmetic != GhostCosmeticId.GitHub)
            {
                return;
            }

            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            switch (cosmetic)
            {
                case GhostCosmeticId.Horns:
                    DrawFarDevilHorn(g, eyeShiftX, eyeShiftY);
                    break;
                case GhostCosmeticId.Bucket:
                    DrawBucketBehind(g, eyeShiftX, eyeShiftY);
                    break;
                case GhostCosmeticId.Banana:
                    DrawBananaBehind(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.StrawHat:
                    DrawStrawHatBehind(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.GitHub:
                    DrawGitHubCapBehind(g, eyeShiftX, eyeShiftY, phase);
                    break;
            }

            g.SmoothingMode = oldMode;
        }

        public static void DrawOnGhost(Graphics g, GhostCosmeticId cosmetic, Color accent, float eyeShiftX, float eyeShiftY, float phase)
        {
            if (cosmetic == GhostCosmeticId.None)
                return;

            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            switch (cosmetic)
            {
                case GhostCosmeticId.Horns:
                    DrawNearDevilHorn(g, eyeShiftX, eyeShiftY);
                    break;
                case GhostCosmeticId.Halo:
                    DrawHaloOnGhost(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.Bucket:
                    DrawBucketFront(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.Banana:
                    DrawBananaFront(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.Cone:
                    DrawConeFront(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.StrawHat:
                    DrawStrawHatFront(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.Duck:
                    DrawDuckFront(g, eyeShiftX, eyeShiftY, phase);
                    break;
                case GhostCosmeticId.GitHub:
                    DrawGitHubCapFront(g, eyeShiftX, eyeShiftY, phase, true);
                    break;
            }

            g.SmoothingMode = oldMode;
        }

        public static void DrawPreviewIcon(Graphics g, GhostCosmeticId cosmetic, RectangleF bounds, Color accent, bool unlocked)
        {
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            GraphicsState st = g.Save();
            float cx = bounds.X + bounds.Width * 0.5f;
            float cy = bounds.Y + bounds.Height * 0.5f;
            float scale = Math.Min(bounds.Width, bounds.Height) / 30f;
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(scale, scale);

            Color effectiveAccent = unlocked ? accent : Color.FromArgb(135, 138, 152);

            switch (cosmetic)
            {
                case GhostCosmeticId.None:
                    using (Pen ringPen = new Pen(Color.FromArgb(unlocked ? 185 : 95, effectiveAccent), 1.9f))
                    {
                        g.DrawEllipse(ringPen, -8.0f, -8.0f, 16f, 16f);
                        g.DrawLine(ringPen, -4.8f, 4.8f, 4.8f, -4.8f);
                    }
                    break;

                case GhostCosmeticId.Horns:
                    g.TranslateTransform(2.0f, 17.5f);
                    DrawFarDevilHorn(g, 0f, 0f);
                    DrawNearDevilHorn(g, 0f, 0f);
                    break;

                case GhostCosmeticId.Halo:
                    g.TranslateTransform(3.0f, 20.5f);
                    DrawHaloOnGhost(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.Bucket:
                    g.ScaleTransform(0.76f, 0.76f);
                    g.TranslateTransform(1.2f, 14.5f);
                    DrawBucketBehind(g, 0f, 0f);
                    DrawBucketFront(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.Banana:
                    g.ScaleTransform(0.84f, 0.84f);
                    g.TranslateTransform(1.5f, 16.5f);
                    DrawBananaBehind(g, 0f, 0f, 0f);
                    DrawBananaFront(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.Cone:
                    g.ScaleTransform(0.76f, 0.76f);
                    g.TranslateTransform(1.5f, 19.5f);
                    DrawConeFront(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.StrawHat:
                    g.ScaleTransform(0.80f, 0.80f);
                    g.TranslateTransform(1.5f, 16.5f);
                    DrawStrawHatBehind(g, 0f, 0f, 0f);
                    DrawStrawHatFront(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.Duck:
                    g.ScaleTransform(0.88f, 0.88f);
                    g.TranslateTransform(2.2f, 21.5f);
                    DrawDuckFront(g, 0f, 0f, 0f);
                    break;

                case GhostCosmeticId.GitHub:
                    g.ScaleTransform(0.82f, 0.82f);
                    g.TranslateTransform(1.4f, 16.5f);
                    DrawGitHubCapBehind(g, 0f, 0f, 0f);
                    DrawGitHubCapFront(g, 0f, 0f, 0f, false);
                    break;
            }

            g.Restore(st);
            g.SmoothingMode = oldMode;
        }

        // ------------------------------------------------------------------
        // 1. Smaller 3/4 Devil Horns
        // ------------------------------------------------------------------
        private static void DrawFarDevilHorn(Graphics g, float eyeShiftX, float eyeShiftY)
        {
            float px = eyeShiftX * 0.08f;
            float py = eyeShiftY * 0.08f;

            PointF outerBase = new PointF(-11.0f + px, -12.8f + py);
            PointF innerBase = new PointF(-7.6f + px, -15.8f + py);
            PointF tip = new PointF(-12.2f + px, -21.8f + py);

            using (GraphicsPath horn = new GraphicsPath())
            {
                horn.AddBezier(
                    outerBase,
                    new PointF(-14.0f + px, -15.2f + py),
                    new PointF(-13.8f + px, -19.2f + py),
                    tip);
                horn.AddBezier(
                    tip,
                    new PointF(-10.8f + px, -19.6f + py),
                    new PointF(-9.8f + px, -17.0f + py),
                    innerBase);
                horn.CloseFigure();

                RectangleF b = horn.GetBounds();
                if (b.Width < 1f) b.Width = 1f;
                if (b.Height < 1f) b.Height = 1f;

                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new PointF(b.X, b.Y),
                    new PointF(b.Right, b.Bottom),
                    Color.FromArgb(204, 34, 68),
                    Color.FromArgb(105, 14, 32)))
                {
                    g.FillPath(fill, horn);
                }

                using (Pen outline = new Pen(Color.FromArgb(210, 62, 10, 22), 0.80f))
                {
                    outline.LineJoin = LineJoin.Round;
                    g.DrawPath(outline, horn);
                }
            }
        }

        private static void DrawNearDevilHorn(Graphics g, float eyeShiftX, float eyeShiftY)
        {
            float px = eyeShiftX * 0.14f;
            float py = eyeShiftY * 0.12f;

            using (GraphicsPath shadow = new GraphicsPath())
            {
                shadow.AddEllipse(-0.4f + px, -14.0f + py, 5.6f, 2.3f);
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(46, 24, 18, 28)))
                {
                    g.FillPath(sb, shadow);
                }
            }

            PointF innerBase = new PointF(-0.8f + px, -14.4f + py);
            PointF outerBase = new PointF(4.2f + px, -12.6f + py);
            PointF tip = new PointF(6.5f + px, -22.2f + py);

            using (GraphicsPath horn = new GraphicsPath())
            {
                horn.AddBezier(
                    outerBase,
                    new PointF(8.2f + px, -14.8f + py),
                    new PointF(9.2f + px, -19.4f + py),
                    tip);
                horn.AddBezier(
                    tip,
                    new PointF(5.8f + px, -19.0f + py),
                    new PointF(2.8f + px, -16.4f + py),
                    innerBase);
                horn.AddBezier(
                    innerBase,
                    new PointF(0.6f + px, -13.2f + py),
                    new PointF(2.6f + px, -12.2f + py),
                    outerBase);
                horn.CloseFigure();

                RectangleF b = horn.GetBounds();
                if (b.Width < 1f) b.Width = 1f;
                if (b.Height < 1f) b.Height = 1f;

                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new PointF(b.Right, b.Y),
                    new PointF(b.X, b.Bottom),
                    Color.FromArgb(255, 76, 108),
                    Color.FromArgb(128, 17, 40)))
                {
                    g.FillPath(fill, horn);
                }

                using (Pen outline = new Pen(Color.FromArgb(220, 74, 10, 24), 0.85f))
                {
                    outline.LineJoin = LineJoin.Round;
                    g.DrawPath(outline, horn);
                }
            }

            using (Pen sheen = new Pen(Color.FromArgb(165, 255, 206, 218), 0.80f))
            {
                sheen.StartCap = LineCap.Round;
                sheen.EndCap = LineCap.Round;
                g.DrawBezier(
                    sheen,
                    new PointF(3.5f + px, -13.6f + py),
                    new PointF(6.5f + px, -15.8f + py),
                    new PointF(7.2f + px, -18.8f + py),
                    new PointF(6.4f + px, -21.0f + py));
            }
        }

        // ------------------------------------------------------------------
        // 2. Lowered 3/4 Halo
        // ------------------------------------------------------------------
        private static void DrawHaloOnGhost(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float hover = (float)Math.Sin(phase * 1.6f) * 0.55f;
            float cx = -3.0f + eyeShiftX * 0.16f;
            float cy = -20.5f + hover + eyeShiftY * 0.10f;

            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(-8.5f);

            using (Pen glowOuter = new Pen(Color.FromArgb(72, 255, 214, 92), 4.8f))
            using (Pen glowInner = new Pen(Color.FromArgb(148, 255, 232, 138), 2.5f))
            using (Pen core = new Pen(Color.FromArgb(245, 255, 246, 185), 1.4f))
            {
                g.DrawEllipse(glowOuter, -10.4f, -2.7f, 20.8f, 5.4f);
                g.DrawEllipse(glowInner, -10.4f, -2.7f, 20.8f, 5.4f);
                g.DrawEllipse(core, -10.4f, -2.7f, 20.8f, 5.4f);
            }

            g.Restore(st);
        }

        // ------------------------------------------------------------------
        // 3. Galvanized Metallic Bucket (with swaying chin bail handle)
        // ------------------------------------------------------------------
        private static void DrawBucketBehind(Graphics g, float eyeShiftX, float eyeShiftY)
        {
            float px = eyeShiftX * 0.10f;
            float py = eyeShiftY * 0.10f;
            GraphicsState st = g.Save();
            g.TranslateTransform(-1.2f + px, -14.5f + py);
            g.RotateTransform(10f);

            using (SolidBrush backRim = new SolidBrush(Color.FromArgb(52, 56, 66)))
            {
                g.FillEllipse(backRim, -13.5f, -1.8f, 27.0f, 7.2f);
            }
            g.Restore(st);
        }

        private static void DrawBucketFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.12f;
            float py = eyeShiftY * 0.10f;
            float sway = (float)Math.Sin(phase * 1.5f) * 0.85f;

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.2f + px, -14.5f + py);
            g.RotateTransform(10f);

            // Trapezoidal bucket body seated over top of head
            using (GraphicsPath body = new GraphicsPath())
            {
                body.AddBezier(
                    new PointF(-12.6f, 1.5f),
                    new PointF(-11.4f, -6.2f),
                    new PointF(-10.2f, -11.5f),
                    new PointF(-8.8f, -13.6f));
                body.AddBezier(
                    new PointF(-8.8f, -13.6f),
                    new PointF(-3.2f, -15.4f),
                    new PointF(3.2f, -15.4f),
                    new PointF(8.8f, -13.6f));
                body.AddBezier(
                    new PointF(8.8f, -13.6f),
                    new PointF(10.2f, -11.5f),
                    new PointF(11.4f, -6.2f),
                    new PointF(12.6f, 1.5f));
                body.AddBezier(
                    new PointF(12.6f, 1.5f),
                    new PointF(5.5f, 3.8f),
                    new PointF(-5.5f, 3.8f),
                    new PointF(-12.6f, 1.5f));
                body.CloseFigure();

                using (LinearGradientBrush metal = new LinearGradientBrush(
                    new RectangleF(-13f, -16f, 26f, 20f),
                    Color.FromArgb(164, 172, 184),
                    Color.FromArgb(88, 95, 108),
                    LinearGradientMode.Horizontal))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Positions = new float[] { 0.0f, 0.36f, 1.0f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(104, 112, 126),
                        Color.FromArgb(192, 200, 212),
                        Color.FromArgb(84, 90, 104)
                    };
                    metal.InterpolationColors = cb;
                    g.FillPath(metal, body);
                }

                // Vertical metallic sheen strip
                GraphicsState clipSt = g.Save();
                g.SetClip(body);
                using (SolidBrush sheen = new SolidBrush(Color.FromArgb(55, 255, 255, 255)))
                {
                    g.FillRectangle(sheen, -6.2f, -15f, 3.2f, 19f);
                }
                g.Restore(clipSt);

                using (Pen edge = new Pen(Color.FromArgb(220, 46, 50, 60), 0.95f))
                {
                    edge.LineJoin = LineJoin.Round;
                    g.DrawPath(edge, body);
                }
            }

            // Rolled front rim band
            using (GraphicsPath rim = new GraphicsPath())
            {
                rim.AddBezier(new PointF(-13.4f, 0.2f), new PointF(-5.0f, 2.8f), new PointF(5.0f, 2.8f), new PointF(13.4f, 0.2f));
                rim.AddBezier(new PointF(13.4f, 0.2f), new PointF(13.8f, 2.4f), new PointF(13.4f, 3.2f), new PointF(13.0f, 3.2f));
                rim.AddBezier(new PointF(13.0f, 3.2f), new PointF(5.0f, 5.6f), new PointF(-5.0f, 5.6f), new PointF(-13.0f, 3.2f));
                rim.CloseFigure();

                using (SolidBrush rb = new SolidBrush(Color.FromArgb(148, 156, 170)))
                using (Pen rp = new Pen(Color.FromArgb(225, 42, 46, 56), 0.85f))
                {
                    g.FillPath(rb, rim);
                    g.DrawPath(rp, rim);
                }
            }

            // Curved chin bail handle looping gracefully below ghost's eyes
            using (Pen handleDark = new Pen(Color.FromArgb(220, 44, 48, 58), 2.5f))
            using (Pen handleMetal = new Pen(Color.FromArgb(235, 134, 142, 156), 1.3f))
            {
                handleDark.StartCap = LineCap.Round;
                handleDark.EndCap = LineCap.Round;
                handleMetal.StartCap = LineCap.Round;
                handleMetal.EndCap = LineCap.Round;

                PointF p0 = new PointF(-12.8f, 2.0f);
                PointF p1 = new PointF(-11.2f, 15.8f + sway);
                PointF p2 = new PointF(5.6f, 18.2f + sway);
                PointF p3 = new PointF(12.2f, 2.2f);
                g.DrawBezier(handleDark, p0, p1, p2, p3);
                g.DrawBezier(handleMetal, p0, p1, p2, p3);
            }

            g.Restore(st);
        }

        // ------------------------------------------------------------------
        // 4. Banana Peel (3/4 draped petals + brown stem)
        // ------------------------------------------------------------------
        private static void DrawBananaBehind(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.10f;
            float py = eyeShiftY * 0.10f;
            float flutter = (float)Math.Sin(phase * 1.7f) * 0.45f;

            using (GraphicsPath rear = new GraphicsPath())
            {
                rear.AddBezier(
                    new PointF(0.5f + px, -16.5f + py),
                    new PointF(7.5f + px, -14.8f + py),
                    new PointF(12.6f + px, -9.8f + py + flutter),
                    new PointF(11.4f + px, -4.5f + py + flutter));
                rear.AddBezier(
                    new PointF(11.4f + px, -4.5f + py + flutter),
                    new PointF(8.2f + px, -6.2f + py),
                    new PointF(4.2f + px, -11.0f + py),
                    new PointF(0.5f + px, -16.5f + py));
                rear.CloseFigure();

                using (SolidBrush rb = new SolidBrush(Color.FromArgb(217, 148, 12)))
                using (Pen rp = new Pen(Color.FromArgb(200, 112, 72, 8), 0.8f))
                {
                    g.FillPath(rb, rear);
                    g.DrawPath(rp, rear);
                }
            }
        }

        private static void DrawBananaFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.13f;
            float py = eyeShiftY * 0.11f;
            float flutter = (float)Math.Sin(phase * 1.7f) * 0.60f;

            // Brown angled stem at apex
            using (GraphicsPath stem = new GraphicsPath())
            {
                stem.AddPolygon(new[]
                {
                    new PointF(-3.4f + px, -18.2f + py),
                    new PointF(-1.4f + px, -24.4f + py),
                    new PointF(1.4f + px, -23.8f + py),
                    new PointF(-0.4f + px, -18.0f + py)
                });
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(118, 74, 42)))
                using (Pen sp = new Pen(Color.FromArgb(215, 68, 40, 20), 0.85f))
                {
                    g.FillPath(sb, stem);
                    g.DrawPath(sp, stem);
                }
            }

            // Left draping peel petal
            DrawBananaPetal(g,
                new PointF(-2.4f + px, -19.2f + py),
                new PointF(-9.8f + px, -18.2f + py),
                new PointF(-16.0f + px, -12.6f + py + flutter),
                new PointF(-15.4f + px, -9.8f + py + flutter),
                new PointF(-10.8f + px, -11.8f + py),
                new PointF(-4.2f + px, -13.6f + py));

            // Right foreground peel petal
            DrawBananaPetal(g,
                new PointF(-0.8f + px, -19.2f + py),
                new PointF(5.8f + px, -17.2f + py),
                new PointF(11.6f + px, -10.4f + py - flutter * 0.5f),
                new PointF(9.6f + px, -4.4f + py - flutter * 0.5f),
                new PointF(6.2f + px, -8.8f + py),
                new PointF(1.6f + px, -12.8f + py));

            // Center brow peel petal
            DrawBananaPetal(g,
                new PointF(-2.2f + px, -19.0f + py),
                new PointF(-5.2f + px, -15.6f + py),
                new PointF(-6.4f + px, -11.4f + py + flutter * 0.4f),
                new PointF(-3.2f + px, -10.8f + py + flutter * 0.4f),
                new PointF(-1.4f + px, -13.2f + py),
                new PointF(-0.6f + px, -16.8f + py));
        }

        private static void DrawBananaPetal(
            Graphics g,
            PointF top,
            PointF outer1,
            PointF outer2,
            PointF tip,
            PointF inner1,
            PointF inner2)
        {
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddBezier(top, outer1, outer2, tip);
                p.AddBezier(tip, inner1, inner2, top);
                p.CloseFigure();

                RectangleF b = p.GetBounds();
                if (b.Width < 1f) b.Width = 1f;
                if (b.Height < 1f) b.Height = 1f;

                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new PointF(b.X, b.Y),
                    new PointF(b.X, b.Bottom),
                    Color.FromArgb(255, 228, 77),
                    Color.FromArgb(245, 158, 11)))
                using (Pen outline = new Pen(Color.FromArgb(215, 128, 76, 8), 0.9f))
                {
                    outline.LineJoin = LineJoin.Round;
                    g.FillPath(fill, p);
                    g.DrawPath(outline, p);
                }
            }
        }

        // ------------------------------------------------------------------
        // 5. Traffic Cone (tilted 3/4 with curved white reflective stripes)
        // ------------------------------------------------------------------
        private static void DrawConeFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.13f;
            float py = eyeShiftY * 0.11f;
            float rock = (float)Math.Sin(phase * 1.3f) * 1.6f;

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.4f + px, -14.8f + py);
            g.RotateTransform(13f + rock);

            // Curved base collar hugging head dome
            using (GraphicsPath collar = new GraphicsPath())
            {
                collar.AddBezier(new PointF(-13.8f, 0.8f), new PointF(-6.0f, -2.4f), new PointF(6.0f, -2.4f), new PointF(13.8f, 0.8f));
                collar.AddBezier(new PointF(13.8f, 0.8f), new PointF(14.6f, 2.8f), new PointF(13.8f, 4.0f), new PointF(12.8f, 4.0f));
                collar.AddBezier(new PointF(12.8f, 4.0f), new PointF(5.5f, 1.2f), new PointF(-5.5f, 1.2f), new PointF(-12.8f, 4.0f));
                collar.AddBezier(new PointF(-12.8f, 4.0f), new PointF(-13.8f, 4.0f), new PointF(-14.6f, 2.8f), new PointF(-13.8f, 0.8f));
                collar.CloseFigure();

                using (LinearGradientBrush cb = new LinearGradientBrush(
                    new RectangleF(-15f, -3f, 30f, 8f),
                    Color.FromArgb(255, 128, 48),
                    Color.FromArgb(218, 72, 20),
                    LinearGradientMode.Horizontal))
                using (Pen cp = new Pen(Color.FromArgb(215, 134, 40, 10), 0.9f))
                {
                    g.FillPath(cb, collar);
                    g.DrawPath(cp, collar);
                }
            }

            // Tapered cone body
            using (GraphicsPath cone = new GraphicsPath())
            {
                cone.AddBezier(new PointF(-9.8f, 0.2f), new PointF(-6.4f, -8.8f), new PointF(-3.4f, -15.4f), new PointF(-1.5f, -18.6f));
                cone.AddBezier(new PointF(-1.5f, -18.6f), new PointF(-0.5f, -19.6f), new PointF(0.5f, -19.6f), new PointF(1.5f, -18.6f));
                cone.AddBezier(new PointF(1.5f, -18.6f), new PointF(3.4f, -15.4f), new PointF(6.4f, -8.8f), new PointF(9.8f, 0.2f));
                cone.AddBezier(new PointF(9.8f, 0.2f), new PointF(4.2f, -1.6f), new PointF(-4.2f, -1.6f), new PointF(-9.8f, 0.2f));
                cone.CloseFigure();

                using (LinearGradientBrush bodyBrush = new LinearGradientBrush(
                    new RectangleF(-10f, -20f, 20f, 21f),
                    Color.FromArgb(255, 132, 54),
                    Color.FromArgb(224, 74, 18),
                    LinearGradientMode.Horizontal))
                {
                    ColorBlend cb = new ColorBlend(3);
                    cb.Positions = new float[] { 0.0f, 0.35f, 1.0f };
                    cb.Colors = new Color[]
                    {
                        Color.FromArgb(236, 92, 28),
                        Color.FromArgb(255, 148, 72),
                        Color.FromArgb(210, 68, 16)
                    };
                    bodyBrush.InterpolationColors = cb;
                    g.FillPath(bodyBrush, cone);
                }

                // 2 curved white reflective stripes clipped cleanly inside cone
                GraphicsState clipSt = g.Save();
                g.SetClip(cone);
                using (SolidBrush white = new SolidBrush(Color.FromArgb(245, 248, 250, 252)))
                {
                    using (GraphicsPath s1 = new GraphicsPath())
                    {
                        s1.AddBezier(new PointF(-10f, -5.0f), new PointF(-4f, -6.8f), new PointF(4f, -6.8f), new PointF(10f, -5.0f));
                        s1.AddLine(10f, -1.8f, 10f, -1.8f);
                        s1.AddBezier(new PointF(10f, -1.8f), new PointF(4f, -3.6f), new PointF(-4f, -3.6f), new PointF(-10f, -1.8f));
                        s1.CloseFigure();
                        g.FillPath(white, s1);
                    }
                    using (GraphicsPath s2 = new GraphicsPath())
                    {
                        s2.AddBezier(new PointF(-8f, -11.6f), new PointF(-3f, -13.1f), new PointF(3f, -13.1f), new PointF(8f, -11.6f));
                        s2.AddBezier(new PointF(8f, -8.8f), new PointF(3f, -10.3f), new PointF(-3f, -10.3f), new PointF(-8f, -8.8f));
                        s2.CloseFigure();
                        g.FillPath(white, s2);
                    }
                }
                g.Restore(clipSt);

                using (Pen outline = new Pen(Color.FromArgb(215, 134, 40, 10), 0.9f))
                {
                    outline.LineJoin = LineJoin.Round;
                    g.DrawPath(outline, cone);
                }
            }

            g.Restore(st);
        }

        // ------------------------------------------------------------------
        // 6. Straw Hat (with red band & breezy 3/4 brim)
        // ------------------------------------------------------------------
        private static void DrawStrawHatBehind(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.10f;
            float py = eyeShiftY * 0.09f;
            float tilt = (float)Math.Sin(phase * 1.4f) * 1.4f;

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.5f + px, -14.2f + py);
            g.RotateTransform(10f + tilt);

            using (SolidBrush backBrim = new SolidBrush(Color.FromArgb(196, 130, 22)))
            {
                g.FillEllipse(backBrim, -17.5f, -3.2f, 35.0f, 9.6f);
            }
            g.Restore(st);
        }

        private static void DrawStrawHatFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.13f;
            float py = eyeShiftY * 0.11f;
            float tilt = (float)Math.Sin(phase * 1.4f) * 1.4f;

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.5f + px, -14.2f + py);
            g.RotateTransform(10f + tilt);

            // Wide curved straw brim with subtle notched straw edges
            using (GraphicsPath brim = new GraphicsPath())
            {
                brim.AddBezier(new PointF(-18.2f, 0.2f), new PointF(-10.0f, -4.4f), new PointF(10.0f, -4.4f), new PointF(18.2f, 0.2f));
                brim.AddLine(18.2f, 0.2f, 16.6f, 2.0f);
                brim.AddLine(16.6f, 2.0f, 18.0f, 3.0f);
                brim.AddBezier(new PointF(18.0f, 3.0f), new PointF(8.5f, 5.4f), new PointF(-8.5f, 5.4f), new PointF(-17.8f, 2.8f));
                brim.AddLine(-17.8f, 2.8f, -16.4f, 1.5f);
                brim.CloseFigure();

                using (LinearGradientBrush brimBrush = new LinearGradientBrush(
                    new RectangleF(-19f, -5f, 38f, 11f),
                    Color.FromArgb(253, 224, 71),
                    Color.FromArgb(217, 154, 18),
                    LinearGradientMode.Vertical))
                using (Pen brimPen = new Pen(Color.FromArgb(215, 132, 82, 10), 0.9f))
                {
                    brimPen.LineJoin = LineJoin.Round;
                    g.FillPath(brimBrush, brim);
                    g.DrawPath(brimPen, brim);
                }
            }

            // Rounded straw dome
            using (GraphicsPath dome = new GraphicsPath())
            {
                dome.AddBezier(new PointF(-10.2f, 0.2f), new PointF(-9.8f, -9.2f), new PointF(-5.2f, -11.4f), new PointF(0f, -11.4f));
                dome.AddBezier(new PointF(0f, -11.4f), new PointF(5.2f, -11.4f), new PointF(9.8f, -9.2f), new PointF(10.2f, 0.2f));
                dome.AddBezier(new PointF(10.2f, 0.2f), new PointF(4.2f, 1.8f), new PointF(-4.2f, 1.8f), new PointF(-10.2f, 0.2f));
                dome.CloseFigure();

                using (LinearGradientBrush domeBrush = new LinearGradientBrush(
                    new RectangleF(-11f, -12f, 22f, 14f),
                    Color.FromArgb(254, 232, 92),
                    Color.FromArgb(234, 179, 8),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(domeBrush, dome);
                }

                // Classic crimson red ribbon band clipped to dome
                GraphicsState clipSt = g.Save();
                g.SetClip(dome);
                using (GraphicsPath band = new GraphicsPath())
                {
                    band.AddBezier(new PointF(-11f, -3.4f), new PointF(-4f, -1.8f), new PointF(4f, -1.8f), new PointF(11f, -3.4f));
                    band.AddBezier(new PointF(11f, -0.2f), new PointF(4f, 1.4f), new PointF(-4f, 1.4f), new PointF(-11f, -0.2f));
                    band.CloseFigure();
                    using (SolidBrush red = new SolidBrush(Color.FromArgb(220, 38, 38)))
                    {
                        g.FillPath(red, band);
                    }
                }
                g.Restore(clipSt);

                using (Pen domePen = new Pen(Color.FromArgb(215, 132, 82, 10), 0.9f))
                {
                    domePen.LineJoin = LineJoin.Round;
                    g.DrawPath(domePen, dome);
                }
            }

            g.Restore(st);
        }

        // ------------------------------------------------------------------
        // 7. Cute Rubber Duck (perched facing left with squash-bob)
        // ------------------------------------------------------------------
        private static void DrawDuckFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.14f;
            float py = eyeShiftY * 0.12f;
            float bob = (float)Math.Sin(phase * 2.0f) * 0.55f;
            float sy = 1.0f + (float)Math.Sin(phase * 2.0f) * 0.03f;
            float sx = 1.0f / sy;

            // Soft contact shadow on head dome
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(42, 24, 18, 28)))
            {
                g.FillEllipse(shadow, -10.0f + px, -18.5f + py, 16.0f, 3.2f);
            }

            GraphicsState st = g.Save();
            g.TranslateTransform(-2.2f + px, -17.4f + py + bob);
            g.ScaleTransform(sx, sy);

            // Plump yellow body + upturned right tail + left head
            using (GraphicsPath duck = new GraphicsPath())
            {
                duck.AddBezier(new PointF(-6.2f, -3.2f), new PointF(-7.8f, -1.6f), new PointF(-7.6f, 0.8f), new PointF(-3.2f, 1.2f));
                duck.AddBezier(new PointF(-3.2f, 1.2f), new PointF(2.8f, 1.6f), new PointF(8.6f, 0.2f), new PointF(9.8f, -4.6f));
                duck.AddBezier(new PointF(9.8f, -4.6f), new PointF(7.6f, -4.4f), new PointF(6.2f, -3.4f), new PointF(4.4f, -3.8f));
                duck.AddBezier(new PointF(4.4f, -3.8f), new PointF(2.4f, -4.2f), new PointF(0.8f, -5.2f), new PointF(0.2f, -7.8f));
                duck.AddBezier(new PointF(0.2f, -7.8f), new PointF(-0.2f, -11.4f), new PointF(-4.4f, -12.4f), new PointF(-6.8f, -10.2f));
                duck.AddBezier(new PointF(-6.8f, -10.2f), new PointF(-8.8f, -8.2f), new PointF(-8.2f, -4.8f), new PointF(-6.2f, -3.2f));
                duck.CloseFigure();

                using (LinearGradientBrush fill = new LinearGradientBrush(
                    new RectangleF(-9f, -13f, 20f, 15f),
                    Color.FromArgb(255, 232, 72),
                    Color.FromArgb(245, 168, 12),
                    LinearGradientMode.Vertical))
                using (Pen outline = new Pen(Color.FromArgb(215, 138, 84, 8), 0.9f))
                {
                    outline.LineJoin = LineJoin.Round;
                    g.FillPath(fill, duck);
                    g.DrawPath(outline, duck);
                }
            }

            // Cute wing curve
            using (Pen wing = new Pen(Color.FromArgb(195, 168, 102, 10), 0.95f))
            {
                wing.StartCap = LineCap.Round;
                wing.EndCap = LineCap.Round;
                g.DrawBezier(wing, new PointF(0.2f, -3.0f), new PointF(2.2f, -0.6f), new PointF(5.8f, -1.2f), new PointF(6.2f, -3.2f));
            }

            // Bright orange duck bill on left
            using (GraphicsPath bill = new GraphicsPath())
            {
                bill.AddBezier(new PointF(-7.8f, -7.4f), new PointF(-12.4f, -7.0f), new PointF(-12.4f, -4.8f), new PointF(-7.4f, -4.8f));
                bill.CloseFigure();
                using (SolidBrush bb = new SolidBrush(Color.FromArgb(249, 115, 22)))
                using (Pen bp = new Pen(Color.FromArgb(215, 154, 52, 18), 0.8f))
                {
                    g.FillPath(bb, bill);
                    g.DrawPath(bp, bill);
                }
            }

            // Glossy duck eye with white glint
            using (SolidBrush eye = new SolidBrush(Color.FromArgb(24, 24, 30)))
            {
                g.FillEllipse(eye, -6.2f, -9.2f, 2.2f, 2.2f);
            }
            using (SolidBrush glint = new SolidBrush(Color.White))
            {
                g.FillEllipse(glint, -5.8f, -8.9f, 0.8f, 0.8f);
            }

            g.Restore(st);
        }

        // ------------------------------------------------------------------
        // 8. Exclusive GitHub Developer Snapback Cap (3/4 holographic visor + Octocat)
        // ------------------------------------------------------------------
        private static void DrawGitHubCapBehind(Graphics g, float eyeShiftX, float eyeShiftY, float phase)
        {
            float px = eyeShiftX * 0.10f;
            float py = eyeShiftY * 0.09f;
            float breathe = (float)Math.Sin(phase * 1.4f) * 0.6f;

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.6f + px, -14.2f + py);
            g.RotateTransform(8f + breathe);

            using (SolidBrush backCrown = new SolidBrush(Color.FromArgb(13, 17, 23)))
            {
                g.FillEllipse(backCrown, -12.6f, -3.0f, 25.0f, 7.6f);
            }
            g.Restore(st);
        }

        private static void DrawGitHubCapFront(Graphics g, float eyeShiftX, float eyeShiftY, float phase, bool showSparkles)
        {
            float px = eyeShiftX * 0.14f;
            float py = eyeShiftY * 0.11f;
            float breathe = (float)Math.Sin(phase * 1.4f) * 0.6f;
            float pulse = 0.5f + 0.5f * (float)Math.Sin(phase * 2.2f);

            GraphicsState st = g.Save();
            g.TranslateTransform(-1.6f + px, -14.2f + py);
            g.RotateTransform(8f + breathe);

            // Crown (carbon-obsidian snapback dome)
            using (GraphicsPath crown = new GraphicsPath())
            {
                crown.AddBezier(
                    new PointF(-11.2f, 0.6f),
                    new PointF(-11.4f, -9.6f),
                    new PointF(-5.6f, -12.6f),
                    new PointF(0.2f, -12.4f));
                crown.AddBezier(
                    new PointF(0.2f, -12.4f),
                    new PointF(6.2f, -12.2f),
                    new PointF(10.8f, -8.8f),
                    new PointF(11.4f, 0.8f));
                crown.AddBezier(
                    new PointF(11.4f, 0.8f),
                    new PointF(4.2f, 2.2f),
                    new PointF(-4.2f, 2.2f),
                    new PointF(-11.2f, 0.6f));
                crown.CloseFigure();

                using (LinearGradientBrush crownFill = new LinearGradientBrush(
                    new RectangleF(-12f, -13f, 24f, 16f),
                    Color.FromArgb(40, 46, 56),
                    Color.FromArgb(13, 17, 23),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(crownFill, crown);
                }

                // Subtle 3/4 panel seam ribs clipped inside crown
                GraphicsState clipSt = g.Save();
                g.SetClip(crown);
                using (Pen seamPen = new Pen(Color.FromArgb(165, 48, 54, 61), 0.75f))
                {
                    g.DrawBezier(seamPen, new PointF(-1.0f, -12.4f), new PointF(2.8f, -7.2f), new PointF(3.6f, -2.8f), new PointF(3.2f, 1.8f));
                    g.DrawBezier(seamPen, new PointF(-1.0f, -12.4f), new PointF(-6.8f, -8.4f), new PointF(-9.2f, -3.5f), new PointF(-9.8f, 1.0f));
                }
                g.Restore(clipSt);

                using (Pen crownBorder = new Pen(Color.FromArgb(220, 68, 76, 86), 0.85f))
                {
                    crownBorder.LineJoin = LineJoin.Round;
                    g.DrawPath(crownBorder, crown);
                }
            }

            // Tiny violet-silver top button
            using (SolidBrush topBtn = new SolidBrush(Color.FromArgb(163, 113, 247)))
            using (Pen topBtnEdge = new Pen(Color.FromArgb(200, 13, 17, 23), 0.6f))
            {
                g.FillEllipse(topBtn, -2.2f, -13.6f, 2.8f, 2.0f);
                g.DrawEllipse(topBtnEdge, -2.2f, -13.6f, 2.8f, 2.0f);
            }

            // Curved 3/4 left-sweeping visor with animated violet-cyan holographic sheen
            using (GraphicsPath visor = new GraphicsPath())
            {
                visor.AddBezier(
                    new PointF(-11.2f, 0.1f),
                    new PointF(-16.5f, -0.4f),
                    new PointF(-19.2f, -0.1f),
                    new PointF(-18.5f, 1.2f));
                visor.AddBezier(
                    new PointF(-18.5f, 1.2f),
                    new PointF(-14.6f, 3.2f),
                    new PointF(-4.2f, 3.8f),
                    new PointF(11.5f, 1.8f));
                visor.AddBezier(
                    new PointF(11.5f, 1.8f),
                    new PointF(4.4f, 0.8f),
                    new PointF(-4.2f, 0.2f),
                    new PointF(-11.2f, 0.1f));
                visor.CloseFigure();

                using (LinearGradientBrush visorDark = new LinearGradientBrush(
                    new RectangleF(-19f, -1f, 31f, 6f),
                    Color.FromArgb(30, 35, 45),
                    Color.FromArgb(13, 17, 23),
                    LinearGradientMode.Horizontal))
                {
                    g.FillPath(visorDark, visor);
                }

                // Animated holographic violet-cyan sheen
                int holoAlpha = (int)Math.Round(70 + 45 * pulse);
                using (LinearGradientBrush holo = new LinearGradientBrush(
                    new RectangleF(-19f, -1f, 31f, 6f),
                    Color.FromArgb(holoAlpha, 137, 87, 229),
                    Color.FromArgb(holoAlpha, 88, 166, 255),
                    LinearGradientMode.Horizontal))
                {
                    g.FillPath(holo, visor);
                }

                using (Pen visorEdge = new Pen(Color.FromArgb(190, 137, 87, 229), 0.85f))
                {
                    visorEdge.LineJoin = LineJoin.Round;
                    g.DrawPath(visorEdge, visor);
                }
            }

            // GitHub Octocat Emblem centered on front-left crown (-2.8, -6.2)
            float ex = -2.8f;
            float ey = -6.2f;
            int glowAlpha = (int)Math.Round(65 + 40 * pulse);
            using (SolidBrush halo = new SolidBrush(Color.FromArgb(glowAlpha, 137, 87, 229)))
            {
                g.FillEllipse(halo, ex - 6.0f, ey - 6.0f, 12.0f, 12.0f);
            }

            float discR = 4.5f;
            using (GraphicsPath discPath = new GraphicsPath())
            {
                discPath.AddEllipse(ex - discR, ey - discR, discR * 2f, discR * 2f);
                using (SolidBrush discFill = new SolidBrush(Color.FromArgb(240, 246, 252)))
                {
                    g.FillPath(discFill, discPath);
                }

                // Clip dark #0D1117 negative-space Octocat silhouette inside white disc
                GraphicsState octoClip = g.Save();
                g.SetClip(discPath);
                using (SolidBrush octoDark = new SolidBrush(Color.FromArgb(13, 17, 23)))
                {
                    // Cat head
                    g.FillEllipse(octoDark, ex - 2.6f, ey - 2.0f, 5.2f, 3.8f);

                    // Two crisp triangular cat ears on top
                    PointF[] leftEar = new PointF[]
                    {
                        new PointF(ex - 2.3f, ey - 0.8f),
                        new PointF(ex - 2.4f, ey - 3.0f),
                        new PointF(ex - 0.8f, ey - 1.7f)
                    };
                    PointF[] rightEar = new PointF[]
                    {
                        new PointF(ex + 2.3f, ey - 0.8f),
                        new PointF(ex + 2.4f, ey - 3.0f),
                        new PointF(ex + 0.8f, ey - 1.7f)
                    };
                    g.FillPolygon(octoDark, leftEar);
                    g.FillPolygon(octoDark, rightEar);

                    // Rounded torso/shoulders extending to lower rim of disc
                    g.FillEllipse(octoDark, ex - 2.0f, ey + 1.2f, 4.0f, 4.2f);

                    // Curved cat tail sweeping left
                    using (Pen tailPen = new Pen(Color.FromArgb(13, 17, 23), 0.95f))
                    {
                        tailPen.StartCap = LineCap.Round;
                        tailPen.EndCap = LineCap.Round;
                        g.DrawBezier(
                            tailPen,
                            new PointF(ex - 1.5f, ey + 3.2f),
                            new PointF(ex - 3.2f, ey + 3.1f),
                            new PointF(ex - 3.0f, ey + 1.5f),
                            new PointF(ex - 4.0f, ey + 1.5f));
                    }
                }
                g.Restore(octoClip);

                using (Pen discEdge = new Pen(Color.FromArgb(200, 163, 113, 247), 0.65f))
                {
                    g.DrawPath(discEdge, discPath);
                }
            }

            // Animated exclusive 4-point sparkles (shown on ghost, hidden in wardrobe card preview)
            if (showSparkles)
            {
                DrawSparkleStar(g, -11.6f, -11.4f, 1.6f + 0.6f * pulse, Color.FromArgb((int)Math.Round(130 + 110 * pulse), 210, 184, 255));
                DrawSparkleStar(g, 9.6f, -10.8f, 1.4f + 0.5f * (1f - pulse), Color.FromArgb((int)Math.Round(130 + 110 * (1f - pulse)), 138, 210, 255));
            }

            g.Restore(st);
        }

        private static void DrawSparkleStar(Graphics g, float cx, float cy, float r, Color color)
        {
            float inner = r * 0.30f;
            PointF[] pts = new PointF[]
            {
                new PointF(cx, cy - r),
                new PointF(cx + inner, cy - inner),
                new PointF(cx + r, cy),
                new PointF(cx + inner, cy + inner),
                new PointF(cx, cy + r),
                new PointF(cx - inner, cy + inner),
                new PointF(cx - r, cy),
                new PointF(cx - inner, cy - inner)
            };
            using (SolidBrush sb = new SolidBrush(color))
            {
                g.FillPolygon(sb, pts);
            }
        }

        // ------------------------------------------------------------------
        // Mystery Hat Silhouettes (0..3 clean silhouettes, 4..6 animated glitch)
        // ------------------------------------------------------------------
        public static void DrawMysterySilhouette(Graphics g, int mysteryIndex, RectangleF bounds, bool hovered, float phase)
        {
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            GraphicsState st = g.Save();
            float cx = bounds.X + bounds.Width * 0.5f;
            float cy = bounds.Y + bounds.Height * 0.5f;
            float scale = Math.Min(bounds.Width, bounds.Height) / 30f;
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(scale, scale);

            if (mysteryIndex >= 4)
            {
                DrawGlitchMysterySilhouette(g, mysteryIndex, hovered, phase);
                g.Restore(st);
                g.SmoothingMode = oldMode;
                return;
            }

            using (GraphicsPath shape = new GraphicsPath())
            {
                GraphicsState shapeSt = null;
                switch (mysteryIndex)
                {
                    case 0:
                        // Ramen Bowl with Crossed Chopsticks
                        shape.AddBezier(new PointF(-10.8f, -0.5f), new PointF(-10.2f, 4.6f), new PointF(-8.6f, 6.6f), new PointF(-7.2f, 7.0f));
                        shape.AddLine(-7.2f, 7.0f, 7.2f, 7.0f);
                        shape.AddBezier(new PointF(7.2f, 7.0f), new PointF(8.6f, 6.6f), new PointF(10.2f, 4.6f), new PointF(10.8f, -0.5f));
                        shape.CloseFigure();

                        shape.AddPolygon(new PointF[]
                        {
                            new PointF(-5.2f, 6.8f),
                            new PointF(5.2f, 6.8f),
                            new PointF(4.6f, 8.8f),
                            new PointF(-4.6f, 8.8f)
                        });

                        shape.AddBezier(new PointF(-9.5f, -0.5f), new PointF(-7.2f, -4.4f), new PointF(-3.4f, -4.8f), new PointF(-1.5f, -2.2f));
                        shape.AddBezier(new PointF(-1.5f, -2.2f), new PointF(1.2f, -4.8f), new PointF(6.8f, -4.5f), new PointF(9.5f, -0.5f));
                        shape.CloseFigure();

                        shape.AddPolygon(new PointF[]
                        {
                            new PointF(0.6f, -1.8f),
                            new PointF(9.6f, -11.8f),
                            new PointF(11.0f, -10.8f),
                            new PointF(2.4f, -1.0f)
                        });
                        shape.AddPolygon(new PointF[]
                        {
                            new PointF(3.8f, -1.6f),
                            new PointF(13.0f, -8.8f),
                            new PointF(13.8f, -7.4f),
                            new PointF(5.0f, -0.6f)
                        });
                        break;

                    case 1:
                        // Toilet Plunger (slightly tilted -12 deg)
                        shapeSt = g.Save();
                        g.TranslateTransform(0f, 1.0f);
                        g.RotateTransform(-12f);
                        g.TranslateTransform(0f, -1.0f);

                        shape.AddBezier(new PointF(-9.5f, 6.2f), new PointF(-8.0f, 0.2f), new PointF(-3.8f, -1.8f), new PointF(0f, -1.8f));
                        shape.AddBezier(new PointF(0f, -1.8f), new PointF(3.8f, -1.8f), new PointF(8.0f, 0.2f), new PointF(9.5f, 6.2f));
                        shape.CloseFigure();

                        shape.AddPolygon(new PointF[]
                        {
                            new PointF(-11.2f, 6.2f),
                            new PointF(11.2f, 6.2f),
                            new PointF(10.8f, 8.2f),
                            new PointF(-10.8f, 8.2f)
                        });

                        shape.AddLine(-1.6f, -1.5f, -1.4f, -11.4f);
                        shape.AddArc(-1.4f, -12.8f, 2.8f, 2.8f, 180f, 180f);
                        shape.AddLine(1.4f, -11.4f, 1.6f, -1.5f);
                        shape.CloseFigure();
                        break;

                    case 2:
                        // Propeller Beanie
                        shape.AddBezier(new PointF(-9.2f, 6.4f), new PointF(-9.0f, -2.5f), new PointF(-4.2f, -3.2f), new PointF(0f, -3.2f));
                        shape.AddBezier(new PointF(0f, -3.2f), new PointF(4.2f, -3.2f), new PointF(9.0f, -2.5f), new PointF(9.2f, 6.4f));
                        shape.AddBezier(new PointF(9.2f, 6.4f), new PointF(4.0f, 7.2f), new PointF(-4.0f, 7.2f), new PointF(-9.2f, 6.4f));
                        shape.CloseFigure();

                        shape.AddBezier(new PointF(-8.8f, 4.4f), new PointF(-11.8f, 4.7f), new PointF(-13.4f, 5.4f), new PointF(-12.6f, 6.2f));
                        shape.AddBezier(new PointF(-12.6f, 6.2f), new PointF(-10.2f, 7.0f), new PointF(-7.2f, 7.0f), new PointF(-5.2f, 6.8f));
                        shape.CloseFigure();

                        shape.AddPolygon(new PointF[]
                        {
                            new PointF(-1.1f, -3.0f),
                            new PointF(1.1f, -3.0f),
                            new PointF(1.1f, -7.8f),
                            new PointF(-1.1f, -7.8f)
                        });
                        shape.AddEllipse(-2.2f, -9.2f, 4.4f, 2.8f);

                        shape.AddBezier(new PointF(-1.8f, -7.8f), new PointF(-7.2f, -10.8f), new PointF(-12.2f, -10.2f), new PointF(-11.6f, -8.2f));
                        shape.AddBezier(new PointF(-11.6f, -8.2f), new PointF(-10.6f, -6.4f), new PointF(-5.8f, -6.6f), new PointF(-1.8f, -7.2f));
                        shape.CloseFigure();

                        shape.AddBezier(new PointF(1.8f, -7.8f), new PointF(7.2f, -4.8f), new PointF(12.2f, -5.4f), new PointF(11.6f, -7.4f));
                        shape.AddBezier(new PointF(11.6f, -7.4f), new PointF(10.6f, -9.2f), new PointF(5.8f, -9.0f), new PointF(1.8f, -7.2f));
                        shape.CloseFigure();
                        break;

                    default:
                        // Little Octopus
                        shape.AddEllipse(-6.6f, -10.8f, 13.2f, 11.4f);

                        // Far-left tentacle
                        shape.AddBezier(new PointF(-5.5f, -1.2f), new PointF(-8.6f, 1.8f), new PointF(-10.6f, 4.4f), new PointF(-12.6f, 5.2f));
                        shape.AddBezier(new PointF(-12.6f, 5.2f), new PointF(-13.8f, 4.6f), new PointF(-13.8f, 2.8f), new PointF(-13.2f, 2.6f));
                        shape.AddBezier(new PointF(-13.2f, 2.6f), new PointF(-11.6f, 4.2f), new PointF(-7.4f, 2.6f), new PointF(-3.8f, 2.0f));
                        shape.CloseFigure();

                        // Mid-left tentacle
                        shape.AddBezier(new PointF(-4.2f, 0.2f), new PointF(-6.4f, 4.2f), new PointF(-7.6f, 7.0f), new PointF(-7.2f, 8.8f));
                        shape.AddBezier(new PointF(-7.2f, 8.8f), new PointF(-6.0f, 9.6f), new PointF(-4.8f, 9.2f), new PointF(-4.2f, 8.4f));
                        shape.AddBezier(new PointF(-4.2f, 8.4f), new PointF(-3.6f, 6.2f), new PointF(-2.4f, 4.2f), new PointF(-1.5f, 2.4f));
                        shape.CloseFigure();

                        // Mid-right tentacle
                        shape.AddBezier(new PointF(4.2f, 0.2f), new PointF(6.4f, 4.2f), new PointF(7.6f, 7.0f), new PointF(7.2f, 8.8f));
                        shape.AddBezier(new PointF(7.2f, 8.8f), new PointF(6.0f, 9.6f), new PointF(4.8f, 9.2f), new PointF(4.2f, 8.4f));
                        shape.AddBezier(new PointF(4.2f, 8.4f), new PointF(3.6f, 6.2f), new PointF(2.4f, 4.2f), new PointF(1.5f, 2.4f));
                        shape.CloseFigure();

                        // Far-right tentacle
                        shape.AddBezier(new PointF(5.5f, -1.2f), new PointF(8.6f, 1.8f), new PointF(10.6f, 4.4f), new PointF(12.6f, 5.2f));
                        shape.AddBezier(new PointF(12.6f, 5.2f), new PointF(13.8f, 4.6f), new PointF(13.8f, 2.8f), new PointF(13.2f, 2.6f));
                        shape.AddBezier(new PointF(13.2f, 2.6f), new PointF(11.6f, 4.2f), new PointF(7.4f, 2.6f), new PointF(3.8f, 2.0f));
                        shape.CloseFigure();
                        break;
                }

                shape.FillMode = FillMode.Winding;
                using (SolidBrush blackFill = new SolidBrush(Color.FromArgb(4, 4, 8)))
                using (Pen rimPen = new Pen(Color.FromArgb(hovered ? 120 : 72, 92, 98, 130), 1.05f))
                {
                    rimPen.LineJoin = LineJoin.Round;
                    g.FillPath(blackFill, shape);
                    g.DrawPath(rimPen, shape);
                }
                if (shapeSt != null)
                {
                    g.Restore(shapeSt);
                }
            }

            g.Restore(st);
            g.SmoothingMode = oldMode;
        }

        private static void DrawGlitchMysterySilhouette(Graphics g, int mysteryIndex, bool hovered, float phase)
        {
            float tick = (float)Math.Floor(phase * 6.5f) + mysteryIndex * 1.7f;
            float seed = mysteryIndex * 3.13f;

            // Unreadable glitched horizontal slices
            float[] baseWidths = new float[] { 8.5f, 15.0f, 20.5f, 17.0f, 23.0f, 13.5f };
            float[] baseOffsets = new float[] { -1.2f, 1.4f, -0.8f, 1.8f, -1.6f, 0.9f };

            int rgbAlpha = hovered ? 110 : 75;
            using (SolidBrush blackFill = new SolidBrush(Color.FromArgb(4, 4, 8)))
            using (Pen rimPen = new Pen(Color.FromArgb(hovered ? 110 : 62, 96, 102, 138), 0.75f))
            using (SolidBrush cyanGhost = new SolidBrush(Color.FromArgb(rgbAlpha, 56, 189, 248)))
            using (SolidBrush magGhost = new SolidBrush(Color.FromArgb(rgbAlpha, 244, 63, 94)))
            {
                for (int s = 0; s < baseWidths.Length; s++)
                {
                    float jitterX = (float)Math.Sin(tick * 2.7f + s * 1.9f + seed) * 2.8f;
                    float jitterW = (float)Math.Cos(tick * 3.1f + s * 2.3f + seed) * 3.0f;
                    float w = Math.Max(5.5f, baseWidths[s] + jitterW);
                    float x = -w * 0.5f + baseOffsets[s] * 0.5f + jitterX;
                    float y = -8.6f + s * 3.0f;
                    float h = (s % 2 == 0) ? 2.5f : 2.1f;

                    // Chromatic aberration edge slivers on alternating slices
                    if (((int)tick + s) % 3 == 0)
                    {
                        g.FillRectangle(cyanGhost, x - 1.7f, y, w, h);
                        g.FillRectangle(magGhost, x + 1.7f, y, w, h);
                    }

                    g.FillRectangle(blackFill, x, y, w, h);
                    g.DrawRectangle(rimPen, x, y, w, h);
                }

                // Tiny flickering scanline static specks
                float speckX1 = (float)Math.Sin(tick * 4.3f + seed) * 9.5f;
                float speckX2 = (float)Math.Cos(tick * 5.1f + seed) * 10.0f;
                g.FillRectangle(cyanGhost, speckX1 - 2.0f, -10.5f, 4.0f, 1.1f);
                g.FillRectangle(magGhost, speckX2 - 2.2f, 9.6f, 4.4f, 1.1f);
            }
        }
    }
}
