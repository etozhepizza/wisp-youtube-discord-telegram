using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZapretGUI
{
    public static class WispBrandMark
    {
        private const float WidthW = 1.56f;
        private const float WidthI = 0.24f;
        private const float WidthS = 1.10f;
        private const float WidthP = 1.08f;
        private const float Gap = 0.40f;

        public static float MeasureWordmarkWidth(float capHeight)
        {
            return capHeight * (WidthW + WidthI + WidthS + WidthP + Gap * 3f);
        }

        public static void DrawWordmark(
            Graphics g,
            float x,
            float y,
            float capHeight,
            Color fillColor,
            Color accentColor)
        {
            if (g == null || capHeight <= 0.5f)
            {
                return;
            }

            GraphicsState saved = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float h = capHeight;
            float sw = Math.Max(1.25f, h * 0.165f);
            float halfSw = sw * 0.5f;
            float drawH = Math.Max(2f, h - sw);
            float top = y + halfSw;
            float mid = y + h * 0.5f;
            float bot = y + h - halfSw;
            float gap = h * Gap;

            using (Pen mainPen = new Pen(fillColor, sw))
            {
                mainPen.StartCap = LineCap.Round;
                mainPen.EndCap = LineCap.Round;
                mainPen.LineJoin = LineJoin.Round;

                // W: crisp extended geometric W with subtle center peak
                float wx = x + halfSw;
                float wSpan = Math.Max(2f, h * WidthW - sw);
                PointF[] wPts = new PointF[]
                {
                    new PointF(wx, top),
                    new PointF(wx + wSpan * 0.24f, bot),
                    new PointF(wx + wSpan * 0.50f, y + h * 0.36f),
                    new PointF(wx + wSpan * 0.76f, bot),
                    new PointF(wx + wSpan, top)
                };
                g.DrawLines(mainPen, wPts);

                // I: precision vertical pillar + luminous iris accent beacon on top
                float ix = x + h * (WidthW + Gap + WidthI * 0.5f);
                g.DrawLine(mainPen, ix, y + h * 0.28f, ix, bot);
                float dotR = Math.Max(0.85f, sw * 0.62f);
                using (SolidBrush accBrush = new SolidBrush(accentColor))
                {
                    g.FillEllipse(accBrush, ix - dotR, y + halfSw - dotR * 0.65f, dotR * 2f, dotR * 2f);
                }

                // S: neo-futuristic continuous S-curve with extended horizontal shoulders
                float sx = x + h * (WidthW + WidthI + Gap * 2f) + halfSw;
                float sW = Math.Max(2f, h * WidthS - sw);
                using (GraphicsPath sPath = new GraphicsPath())
                {
                    sPath.AddLine(sx + sW * 0.94f, top + drawH * 0.08f, sx + sW * 0.34f, top);
                    sPath.AddBezier(
                        sx + sW * 0.34f, top,
                        sx - sW * 0.04f, top,
                        sx - sW * 0.04f, mid - drawH * 0.03f,
                        sx + sW * 0.30f, mid);
                    sPath.AddLine(sx + sW * 0.30f, mid, sx + sW * 0.70f, mid);
                    sPath.AddBezier(
                        sx + sW * 0.70f, mid,
                        sx + sW * 1.04f, mid + drawH * 0.03f,
                        sx + sW * 1.04f, bot,
                        sx + sW * 0.66f, bot);
                    sPath.AddLine(sx + sW * 0.66f, bot, sx + sW * 0.06f, bot - drawH * 0.08f);
                    g.DrawPath(mainPen, sPath);
                }

                // P: clean vertical stem + architectural rounded-right open-counter bowl
                float px = x + h * (WidthW + WidthI + WidthS + Gap * 3f) + halfSw;
                float pW = Math.Max(2f, h * WidthP - sw);
                float pMidY = y + h * 0.56f;
                float bowlR = (pMidY - top) * 0.5f;
                float bowlRight = px + pW;
                using (GraphicsPath pPath = new GraphicsPath())
                {
                    pPath.AddLine(px, bot, px, top);
                    pPath.AddLine(px, top, bowlRight - bowlR, top);
                    pPath.AddArc(bowlRight - bowlR * 2f, top, bowlR * 2f, bowlR * 2f, 270f, 180f);
                    pPath.AddLine(bowlRight - bowlR, pMidY, px + sw * 0.65f, pMidY);
                    g.DrawPath(mainPen, pPath);
                }
            }

            g.Restore(saved);
        }
    }
}
