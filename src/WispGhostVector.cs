using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZapretGUI
{
    public static class WispGhostVector
    {
        public static readonly PointF[] GhostContour = new PointF[]
        {
            new PointF(0.42370f, 0.00000f),
            new PointF(0.47349f, 0.00106f),
            new PointF(0.52272f, 0.00875f),
            new PointF(0.57060f, 0.02251f),
            new PointF(0.61638f, 0.04217f),
            new PointF(0.65913f, 0.06775f),
            new PointF(0.69764f, 0.09933f),
            new PointF(0.73187f, 0.13553f),
            new PointF(0.76106f, 0.17590f),
            new PointF(0.78459f, 0.21982f),
            new PointF(0.80195f, 0.26649f),
            new PointF(0.81477f, 0.31467f),
            new PointF(0.82687f, 0.36303f),
            new PointF(0.83896f, 0.41140f),
            new PointF(0.85106f, 0.45976f),
            new PointF(0.86317f, 0.50813f),
            new PointF(0.87562f, 0.55640f),
            new PointF(0.88813f, 0.60466f),
            new PointF(0.89977f, 0.65314f),
            new PointF(0.91155f, 0.70158f),
            new PointF(0.92338f, 0.75001f),
            new PointF(0.92917f, 0.79937f),
            new PointF(0.91417f, 0.84632f),
            new PointF(0.87691f, 0.87844f),
            new PointF(0.82836f, 0.88689f),
            new PointF(0.78108f, 0.87242f),
            new PointF(0.73597f, 0.85169f),
            new PointF(0.68814f, 0.85912f),
            new PointF(0.65667f, 0.89702f),
            new PointF(0.63007f, 0.93909f),
            new PointF(0.59314f, 0.97225f),
            new PointF(0.54793f, 0.99281f),
            new PointF(0.49878f, 1.00000f),
            new PointF(0.44985f, 0.99154f),
            new PointF(0.40569f, 0.96883f),
            new PointF(0.36992f, 0.93430f),
            new PointF(0.33472f, 0.89927f),
            new PointF(0.28694f, 0.89108f),
            new PointF(0.24502f, 0.91697f),
            new PointF(0.20436f, 0.94536f),
            new PointF(0.15579f, 0.95364f),
            new PointF(0.10991f, 0.93592f),
            new PointF(0.07972f, 0.89716f),
            new PointF(0.07164f, 0.84826f),
            new PointF(0.07405f, 0.79849f),
            new PointF(0.07824f, 0.74881f),
            new PointF(0.08221f, 0.69912f),
            new PointF(0.08478f, 0.64933f),
            new PointF(0.08665f, 0.59952f),
            new PointF(0.08385f, 0.54975f),
            new PointF(0.08008f, 0.50004f),
            new PointF(0.07539f, 0.45040f),
            new PointF(0.07145f, 0.40071f),
            new PointF(0.07083f, 0.35087f),
            new PointF(0.07383f, 0.30114f),
            new PointF(0.08516f, 0.25266f),
            new PointF(0.10420f, 0.20663f),
            new PointF(0.12938f, 0.16365f),
            new PointF(0.15983f, 0.12421f),
            new PointF(0.19566f, 0.08962f),
            new PointF(0.23585f, 0.06016f),
            new PointF(0.27954f, 0.03621f),
            new PointF(0.32582f, 0.01781f),
            new PointF(0.37423f, 0.00603f),
        };

        public static readonly RectangleF LeftEye = new RectangleF(0.15768f, 0.30232f, 0.13918f, 0.20441f);
        public static readonly RectangleF RightEye = new RectangleF(0.37080f, 0.30232f, 0.13918f, 0.20441f);

        private static readonly float[] StopAngles = new float[] { 35f, 115f, 195f, 270f, 325f };
        private static readonly Color[] StopColors = new Color[]
        {
            Color.FromArgb(46, 207, 168),   // Mint Emerald (#2ECFA8)
            Color.FromArgb(124, 245, 184),  // Bright Mint (#7CF5B8)
            Color.FromArgb(244, 63, 94),    // Crimson Rose (#F43F5E)
            Color.FromArgb(255, 107, 129),  // Warm Coral Red (#FF6B81)
            Color.FromArgb(46, 207, 168)    // Mint Emerald (#2ECFA8)
        };

        public static Color EvaluateIridescentColor(float angleDeg)
        {
            float a = angleDeg % 360f;
            if (a < 0f) a += 360f;

            for (int i = 0; i < StopAngles.Length; i++)
            {
                int next = (i + 1) % StopAngles.Length;
                float a0 = StopAngles[i];
                float a1 = StopAngles[next];
                float span = (a1 - a0) % 360f;
                if (span <= 0f) span += 360f;
                float dist = (a - a0) % 360f;
                if (dist < 0f) dist += 360f;

                if (dist <= span)
                {
                    float t = dist / span;
                    t = t * t * (3f - 2f * t);
                    Color c0 = StopColors[i];
                    Color c1 = StopColors[next];
                    int r = (int)Math.Round(c0.R + (c1.R - c0.R) * t);
                    int g = (int)Math.Round(c0.G + (c1.G - c0.G) * t);
                    int b = (int)Math.Round(c0.B + (c1.B - c0.B) * t);
                    return Color.FromArgb(r, g, b);
                }
            }
            return StopColors[0];
        }

        public static GraphicsPath CreateGhostPath(float x, float y, float size)
        {
            PointF[] scaled = new PointF[GhostContour.Length];
            for (int i = 0; i < GhostContour.Length; i++)
            {
                scaled[i] = new PointF(
                    x + GhostContour[i].X * size,
                    y + GhostContour[i].Y * size);
            }
            GraphicsPath path = new GraphicsPath();
            path.AddClosedCurve(scaled, 0.25f);
            return path;
        }

        public static void DrawGhost(
            Graphics g,
            float x,
            float y,
            float size,
            Color bodyColor,
            Color eyeColor,
            bool withIridescentRim,
            float rimWidth)
        {
            if (withIridescentRim && rimWidth > 0f)
            {
                float cx = x + size * 0.5f;
                float cy = y + size * 0.5f;
                int n = GhostContour.Length;
                float strokeW = rimWidth * 2.2f;
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    PointF p0 = new PointF(x + GhostContour[i].X * size, y + GhostContour[i].Y * size);
                    PointF p1 = new PointF(x + GhostContour[next].X * size, y + GhostContour[next].Y * size);
                    float mx = (p0.X + p1.X) * 0.5f;
                    float my = (p0.Y + p1.Y) * 0.5f;
                    float ang = (float)(Math.Atan2(my - cy, mx - cx) * 180.0 / Math.PI);
                    Color rimCol = EvaluateIridescentColor(ang);
                    using (Pen p = new Pen(rimCol, strokeW))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, p0, p1);
                    }
                }

                // Thin dark separator gap
                using (GraphicsPath gapPath = CreateGhostPath(x, y, size))
                using (Pen gapPen = new Pen(Color.FromArgb(20, 20, 24), Math.Max(1.4f, rimWidth * 0.72f)))
                {
                    gapPen.LineJoin = LineJoin.Round;
                    g.DrawPath(gapPen, gapPath);
                }
            }

            using (GraphicsPath bodyPath = CreateGhostPath(x, y, size))
            using (SolidBrush bodyBrush = new SolidBrush(bodyColor))
            {
                g.FillPath(bodyBrush, bodyPath);
            }

            using (SolidBrush eyeBrush = new SolidBrush(eyeColor))
            {
                g.FillEllipse(
                    eyeBrush,
                    x + LeftEye.X * size,
                    y + LeftEye.Y * size,
                    LeftEye.Width * size,
                    LeftEye.Height * size);
                g.FillEllipse(
                    eyeBrush,
                    x + RightEye.X * size,
                    y + RightEye.Y * size,
                    RightEye.Width * size,
                    RightEye.Height * size);
            }
        }

        [ThreadStatic]
        private static PointF[] _scratchAnimPts;

        public static void DrawAnimatedGhost(
            Graphics g,
            float cx,
            float cy,
            float size,
            Color bodyColor,
            Color eyeColor,
            bool withIridescentRim,
            float rimWidth,
            float wavePhase,
            float waveAmplitude,
            float tiltDegrees,
            float scaleX,
            float scaleY,
            float eyeOpenRatio,
            float eyeOffsetX,
            float eyeOffsetY)
        {
            DrawAnimatedGhost(
                g, cx, cy, size, bodyColor, eyeColor, withIridescentRim, rimWidth,
                wavePhase, waveAmplitude, tiltDegrees, scaleX, scaleY,
                eyeOpenRatio, eyeOffsetX, eyeOffsetY,
                GhostCosmeticId.None, Color.FromArgb(46, 207, 168));
        }

        public static void DrawAnimatedGhost(
            Graphics g,
            float cx,
            float cy,
            float size,
            Color bodyColor,
            Color eyeColor,
            bool withIridescentRim,
            float rimWidth,
            float wavePhase,
            float waveAmplitude,
            float tiltDegrees,
            float scaleX,
            float scaleY,
            float eyeOpenRatio,
            float eyeOffsetX,
            float eyeOffsetY,
            GhostCosmeticId cosmetic,
            Color cosmeticAccent)
        {
            float half = size * 0.5f;
            PointF[] pts = _scratchAnimPts;
            if (pts == null || pts.Length != GhostContour.Length)
            {
                pts = new PointF[GhostContour.Length];
                _scratchAnimPts = pts;
            }
            for (int i = 0; i < GhostContour.Length; i++)
            {
                float nx = GhostContour[i].X;
                float ny = GhostContour[i].Y;
                if (ny > 0.68f && waveAmplitude > 0f)
                {
                    float t = (ny - 0.68f) / 0.32f;
                    float weight = t * t;
                    ny += (float)Math.Sin(wavePhase + nx * 7.2f) * waveAmplitude * weight;
                    nx += (float)Math.Cos(wavePhase * 0.85f + nx * 5.0f) * (waveAmplitude * 0.35f) * weight;
                }
                pts[i] = new PointF((nx - 0.5f) * size, (ny - 0.5f) * size);
            }

            GraphicsState state = g.Save();
            g.TranslateTransform(cx, cy);
            if (Math.Abs(tiltDegrees) > 0.001f)
            {
                g.RotateTransform(tiltDegrees);
            }
            if (Math.Abs(scaleX - 1f) > 0.001f || Math.Abs(scaleY - 1f) > 0.001f)
            {
                g.ScaleTransform(scaleX, scaleY);
            }

            float cScale = size / 36f;
            if (cosmetic != GhostCosmeticId.None)
            {
                GraphicsState behindState = g.Save();
                g.ScaleTransform(cScale, cScale);
                WispCosmeticsRenderer.DrawBehindGhost(g, cosmetic, cosmeticAccent, eyeOffsetX / cScale, eyeOffsetY / cScale, wavePhase);
                g.Restore(behindState);
            }

            using (GraphicsPath bodyPath = new GraphicsPath())
            {
                bodyPath.AddClosedCurve(pts, 0.25f);

                if (withIridescentRim && rimWidth > 0f)
                {
                    RectangleF gradBounds = new RectangleF(-half - rimWidth, -half - rimWidth, size + rimWidth * 2f, size + rimWidth * 2f);
                    using (LinearGradientBrush irisBrush = new LinearGradientBrush(
                        new PointF(gradBounds.Left, gradBounds.Top),
                        new PointF(gradBounds.Right, gradBounds.Bottom),
                        Color.FromArgb(244, 63, 94),
                        Color.FromArgb(46, 207, 168)))
                    {
                        ColorBlend blend = new ColorBlend(4);
                        blend.Positions = new float[] { 0.0f, 0.35f, 0.68f, 1.0f };
                        blend.Colors = new Color[]
                        {
                            Color.FromArgb(244, 63, 94),
                            Color.FromArgb(255, 107, 129),
                            Color.FromArgb(46, 207, 168),
                            Color.FromArgb(124, 245, 184)
                        };
                        irisBrush.InterpolationColors = blend;

                        using (Pen rimPen = new Pen(irisBrush, rimWidth * 2.1f))
                        {
                            rimPen.LineJoin = LineJoin.Round;
                            g.DrawPath(rimPen, bodyPath);
                        }
                    }

                    using (Pen gapPen = new Pen(Color.FromArgb(14, 14, 18), Math.Max(1.4f, rimWidth * 0.75f)))
                    {
                        gapPen.LineJoin = LineJoin.Round;
                        g.DrawPath(gapPen, bodyPath);
                    }
                }

                using (SolidBrush bodyBrush = new SolidBrush(bodyColor))
                {
                    g.FillPath(bodyBrush, bodyPath);
                }
            }

            float open = eyeOpenRatio;
            if (open < 0.10f) open = 0.10f;
            if (open > 1.0f) open = 1.0f;

            using (SolidBrush eyeBrush = new SolidBrush(eyeColor))
            {
                DrawAnimatedEye(g, eyeBrush, LeftEye, size, eyeOffsetX, eyeOffsetY, open);
                DrawAnimatedEye(g, eyeBrush, RightEye, size, eyeOffsetX, eyeOffsetY, open);
            }

            if (cosmetic != GhostCosmeticId.None)
            {
                g.ScaleTransform(cScale, cScale);
                WispCosmeticsRenderer.DrawOnGhost(g, cosmetic, cosmeticAccent, eyeOffsetX / cScale, eyeOffsetY / cScale, wavePhase);
            }

            g.Restore(state);
        }

        private static void DrawAnimatedEye(
            Graphics g,
            SolidBrush brush,
            RectangleF eyeNorm,
            float size,
            float offsetX,
            float offsetY,
            float openRatio)
        {
            float ew = eyeNorm.Width * size;
            float eh = eyeNorm.Height * size * openRatio;
            float exCenter = (eyeNorm.X + eyeNorm.Width * 0.5f - 0.5f + offsetX) * size;
            float eyCenter = (eyeNorm.Y + eyeNorm.Height * 0.5f - 0.5f + offsetY) * size;
            g.FillEllipse(brush, exCenter - ew * 0.5f, eyCenter - eh * 0.5f, ew, eh);
        }

        public static Icon DrawTrayGhostIcon(int mode, out IntPtr rawHandle)
        {
            using (Bitmap hi = new Bitmap(64, 64))
            using (Graphics g = Graphics.FromImage(hi))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                float pad = 5f;
                float gsize = 54f;

                if (mode == 2)
                {
                    // Online: mint-aqua luminous glow rim + crisp white-mint ghost
                    using (GraphicsPath glowPath = CreateGhostPath(pad, pad, gsize))
                    using (Pen glowPen = new Pen(Color.FromArgb(46, 242, 201), 6.5f))
                    {
                        glowPen.LineJoin = LineJoin.Round;
                        g.DrawPath(glowPen, glowPath);
                    }
                    using (GraphicsPath gapPath = CreateGhostPath(pad, pad, gsize))
                    using (Pen gapPen = new Pen(Color.FromArgb(14, 24, 22), 2.5f))
                    {
                        gapPen.LineJoin = LineJoin.Round;
                        g.DrawPath(gapPen, gapPath);
                    }
                    DrawGhost(g, pad, pad, gsize, Color.FromArgb(240, 255, 250), Color.FromArgb(14, 32, 26), false, 0f);
                }
                else if (mode == 1)
                {
                    // Connecting: iridescent holographic rim
                    DrawGhost(g, pad, pad, gsize, Color.White, Color.FromArgb(20, 20, 26), true, 3.2f);
                }
                else
                {
                    // Offline: clean muted slate-silver silhouette with dark edge
                    using (GraphicsPath rimPath = CreateGhostPath(pad, pad, gsize))
                    using (Pen rimPen = new Pen(Color.FromArgb(95, 98, 114), 5.0f))
                    {
                        rimPen.LineJoin = LineJoin.Round;
                        g.DrawPath(rimPen, rimPath);
                    }
                    DrawGhost(g, pad, pad, gsize, Color.FromArgb(182, 185, 198), Color.FromArgb(20, 20, 25), false, 0f);
                }

                using (Bitmap bmp32 = new Bitmap(32, 32))
                using (Graphics g32 = Graphics.FromImage(bmp32))
                {
                    g32.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g32.SmoothingMode = SmoothingMode.AntiAlias;
                    g32.DrawImage(hi, 0, 0, 32, 32);
                    rawHandle = bmp32.GetHicon();
                    return Icon.FromHandle(rawHandle);
                }
            }
        }
    }
}
