import math
import os
import re
import sys
from collections import deque
import numpy as np
from PIL import Image, ImageDraw

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_DIR = os.path.dirname(SCRIPT_DIR)
REF_LOGO = os.environ.get("WISP_REF_LOGO", os.path.join(SCRIPT_DIR, "logo.jpg"))
OUT_ICO = os.path.join(SCRIPT_DIR, "wisp.ico")
OUT_SVG = os.path.join(SCRIPT_DIR, "wisp_logo.svg")
OUT_CS = os.path.join(PROJECT_DIR, "src", "WispGhostVector.cs")
OUT_SHEET = os.environ.get("WISP_OUT_SHEET", "")

# Pure Red & Green dual-polarity stops matching WISP offline (rose) <-> online (mint) palette
IRIDESCENT_STOPS = [
    (35.0, (46, 207, 168)),    # #2ECFA8 Mint Emerald
    (115.0, (124, 245, 184)),  # #7CF5B8 Bright Mint
    (195.0, (244, 63, 94)),    # #F43F5E Crimson Rose
    (270.0, (255, 107, 129)),  # #FF6B81 Warm Coral Red
    (325.0, (46, 207, 168)),   # #2ECFA8 Mint Emerald
]


def eval_iridescent_rgb(angle_deg):
    a = angle_deg % 360.0
    stops = IRIDESCENT_STOPS
    for i in range(len(stops)):
        a0, c0 = stops[i]
        a1, c1 = stops[(i + 1) % len(stops)]
        span = (a1 - a0) % 360.0
        dist = (a - a0) % 360.0
        if dist <= span:
            t = dist / span if span > 0 else 0.0
            # Smoothstep for organic gradient transition
            t = t * t * (3.0 - 2.0 * t)
            r = int(round(c0[0] + (c1[0] - c0[0]) * t))
            g = int(round(c0[1] + (c1[1] - c0[1]) * t))
            b = int(round(c0[2] + (c1[2] - c0[2]) * t))
            return (r, g, b)
    return stops[0][1]


def fill_holes(binary_mask):
    """Flood-fill background from border to obtain solid filled ghost mask."""
    h, w = binary_mask.shape
    padded = np.pad(binary_mask, 1, mode="constant", constant_values=False)
    visited = np.zeros_like(padded, dtype=bool)
    q = deque([(0, 0)])
    visited[0, 0] = True
    while q:
        y, x = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = y + dy, x + dx
            if 0 <= ny < h + 2 and 0 <= nx < w + 2:
                if not visited[ny, nx] and not padded[ny, nx]:
                    visited[ny, nx] = True
                    q.append((ny, nx))
    filled = ~visited[1:-1, 1:-1]
    return filled


def moore_trace(mask):
    """Moore-neighbor boundary trace on 2D boolean mask (returns ordered list of (x, y))."""
    h, w = mask.shape
    ys, xs = np.where(mask)
    # Start at topmost, then leftmost foreground pixel
    start_idx = np.lexsort((xs, ys))[0]
    sy, sx = int(ys[start_idx]), int(xs[start_idx])

    # Clockwise 8-neighborhood starting from West
    dirs = [(-1, 0), (-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1)]  # (dx, dy)
    contour = [(sx, sy)]
    cx, cy = sx, sy
    backtrack_dir = 0  # came from west

    max_steps = h * w * 4
    for _ in range(max_steps):
        found = False
        for k in range(8):
            d_idx = (backtrack_dir + k) % 8
            dx, dy = dirs[d_idx]
            nx, ny = cx + dx, cy + dy
            if 0 <= nx < w and 0 <= ny < h and mask[ny, nx]:
                contour.append((nx, ny))
                # Next search starts from the neighbor before the entry direction
                backtrack_dir = (d_idx + 5) % 8
                cx, cy = nx, ny
                found = True
                break
        if not found:
            break
        if cx == sx and cy == sy and len(contour) > 10:
            break

    return np.array(contour[:-1], dtype=np.float64)


def smooth_and_resample(pts, num_points=64, smooth_passes=6):
    # Resample finely first to uniform arc length, smooth, then resample to final count
    pts = np.vstack([pts, pts[0:1]])
    diffs = np.diff(pts, axis=0)
    seg_lens = np.sqrt((diffs ** 2).sum(axis=1))
    cum = np.concatenate([[0.0], np.cumsum(seg_lens)])
    total = cum[-1]

    dense_n = 256
    t_dense = np.linspace(0.0, total, dense_n, endpoint=False)
    x_dense = np.interp(t_dense, cum, pts[:, 0])
    y_dense = np.interp(t_dense, cum, pts[:, 1])

    for _ in range(smooth_passes):
        x_dense = 0.25 * np.roll(x_dense, 1) + 0.5 * x_dense + 0.25 * np.roll(x_dense, -1)
        y_dense = 0.25 * np.roll(y_dense, 1) + 0.5 * y_dense + 0.25 * np.roll(y_dense, -1)

    closed_x = np.concatenate([x_dense, [x_dense[0]]])
    closed_y = np.concatenate([y_dense, [y_dense[0]]])
    diffs2 = np.sqrt(np.diff(closed_x) ** 2 + np.diff(closed_y) ** 2)
    cum2 = np.concatenate([[0.0], np.cumsum(diffs2)])
    t_final = np.linspace(0.0, cum2[-1], num_points, endpoint=False)
    fx = np.interp(t_final, cum2, closed_x)
    fy = np.interp(t_final, cum2, closed_y)
    return np.column_stack([fx, fy])


def extract_eyes(rgb_crop, filled_mask):
    eye_mask = filled_mask & (rgb_crop[:, :, 0] < 95) & (rgb_crop[:, :, 1] < 95) & (rgb_crop[:, :, 2] < 95)
    h, w = eye_mask.shape
    visited = np.zeros_like(eye_mask, dtype=bool)
    components = []

    for y in range(h):
        for x in range(w):
            if eye_mask[y, x] and not visited[y, x]:
                comp = []
                q = deque([(y, x)])
                visited[y, x] = True
                while q:
                    cy, cx = q.popleft()
                    comp.append((cx, cy))
                    for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and eye_mask[ny, nx] and not visited[ny, nx]:
                            visited[ny, nx] = True
                            q.append((ny, nx))
                if len(comp) > 20:
                    components.append(np.array(comp, dtype=np.float64))

    components.sort(key=lambda c: len(c), reverse=True)
    eyes = components[:2]
    eyes.sort(key=lambda c: c[:, 0].mean())
    result = []
    for c in eyes:
        minx, miny = c.min(axis=0)
        maxx, maxy = c.max(axis=0)
        result.append((minx, miny, maxx - minx + 1.0, maxy - miny + 1.0))
    return result


def extract_ghost_vector():
    if not os.path.exists(REF_LOGO) and os.path.exists(OUT_CS):
        with open(OUT_CS, "r", encoding="utf-8") as f:
            txt = f.read()
        pts = [(float(x), float(y)) for x, y in re.findall(r"new PointF\(([\d.]+)f,\s*([\d.]+)f\)", txt)]
        eyes = [tuple(float(v) for v in m) for m in re.findall(r"(?:LeftEye|RightEye)\s*=\s*new RectangleF\(([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f\)", txt)]
        if pts and len(eyes) == 2:
            return np.array(pts, dtype=np.float64), eyes

    img = Image.open(REF_LOGO).convert("RGB")
    arr = np.array(img)
    x0, y0, x1, y1 = 440, 420, 760, 780
    crop = arr[y0:y1, x0:x1]
    white = (crop[:, :, 0] > 200) & (crop[:, :, 1] > 200) & (crop[:, :, 2] > 200)
    filled = fill_holes(white)
    raw_contour = moore_trace(filled)
    pts = smooth_and_resample(raw_contour, num_points=64, smooth_passes=8)
    eyes = extract_eyes(crop, filled)

    # Normalize into [0..1] square centered around ghost bounding box
    minx, miny = pts.min(axis=0)
    maxx, maxy = pts.max(axis=0)
    gw = maxx - minx
    gh = maxy - miny
    scale = max(gw, gh)
    ox = (scale - gw) / 2.0 - minx
    oy = (scale - gh) / 2.0 - miny

    norm_pts = np.column_stack([(pts[:, 0] + ox) / scale, (pts[:, 1] + oy) / scale])
    norm_eyes = []
    for ex, ey, ew, eh in eyes:
        norm_eyes.append(((ex + ox) / scale, (ey + oy) / scale, ew / scale, eh / scale))

    return norm_pts, norm_eyes


def render_app_icon_frame(size, norm_pts, norm_eyes):
    scale = 4
    w = size * scale
    img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    margin = max(1, int(round(w * 0.03)))
    rad = int(round((w - 2 * margin) * 0.235))

    # Squircle vertical gradient (#232323 -> #131313)
    grad = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    grad_px = np.zeros((w, w, 4), dtype=np.uint8)
    for y in range(w):
        t = y / float(max(1, w - 1))
        val = int(round(36 - t * 17))
        grad_px[y, :, 0] = val
        grad_px[y, :, 1] = val
        grad_px[y, :, 2] = val + 2 if val < 253 else val
        grad_px[y, :, 3] = 255
    grad = Image.fromarray(grad_px, "RGBA")

    sq_mask = Image.new("L", (w, w), 0)
    sq_draw = ImageDraw.Draw(sq_mask)
    sq_draw.rounded_rectangle([margin, margin, w - margin - 1, w - margin - 1], radius=rad, fill=255)
    img.paste(grad, (0, 0), sq_mask)

    # Subtle 1px rim highlight on squircle
    border_w = max(1, int(round(w * 0.012)))
    draw.rounded_rectangle(
        [margin, margin, w - margin - 1, w - margin - 1],
        radius=rad,
        outline=(52, 52, 60, 190),
        width=border_w,
    )

    # Small icon sizes get slightly larger ghost for Windows Explorer clarity
    ghost_frac = 0.67 if size <= 32 else 0.57
    rim_frac = 0.088 if size <= 32 else 0.068
    gap_frac = 0.022 if size <= 32 else 0.024

    gsize = w * ghost_frac
    gx = (w - gsize) / 2.0
    gy = (w - gsize) / 2.0
    poly = [(gx + px * gsize, gy + py * gsize) for px, py in norm_pts]

    # Build solid ghost mask at oversampled res
    gmask = Image.new("L", (w, w), 0)
    ImageDraw.Draw(gmask).polygon(poly, fill=255)
    garr = np.array(gmask) > 127

    # Exact Euclidean distance outside ghost using coordinate grid on bounding box
    # (fast enough on w <= 1024 with simple distance transform via BFS/scipy-free chamfer or radial blur? No, exact distance to polygon / mask!)
    # Let's compute exact distance via multi-ring PIL or numpy distance transform on cropped region!
    ys_idx, xs_idx = np.indices((w, w))
    # Use fast 2-pass Chamfer distance transform on uint16 (exact to <0.5px, super fast!)
    dist = np.where(garr, 0.0, 1e6)
    sqrt2 = 1.41421356
    for y in range(1, w - 1):
        row = dist[y]
        prev = dist[y - 1]
        for x in range(1, w - 1):
            if row[x] > 0:
                m = min(prev[x] + 1.0, row[x - 1] + 1.0, prev[x - 1] + sqrt2, prev[x + 1] + sqrt2)
                if m < row[x]:
                    row[x] = m
    for y in range(w - 2, 0, -1):
        row = dist[y]
        nxt = dist[y + 1]
        for x in range(w - 2, 0, -1):
            if row[x] > 0:
                m = min(nxt[x] + 1.0, row[x + 1] + 1.0, nxt[x + 1] + sqrt2, nxt[x - 1] + sqrt2)
                if m < row[x]:
                    row[x] = m

    gap_px = gsize * gap_frac
    rim_px = gsize * rim_frac
    outer_r = gap_px + rim_px

    # Colorize iridescent band [gap_px .. outer_r] with anti-aliased edges
    band_alpha = np.zeros((w, w), dtype=np.float64)
    in_band = (dist >= gap_px - 1.0) & (dist <= outer_r + 1.0)
    # Soft inner & outer AA
    inner_aa = np.clip((dist - (gap_px - 0.8)) / 1.6, 0.0, 1.0)
    outer_aa = np.clip(((outer_r + 0.8) - dist) / 1.6, 0.0, 1.0)
    band_alpha = np.where(in_band, inner_aa * outer_aa, 0.0)

    ring_rgba = np.zeros((w, w, 4), dtype=np.uint8)
    cy_center = w / 2.0
    cx_center = w / 2.0
    by, bx = np.where(band_alpha > 0.01)
    for y, x in zip(by, bx):
        ang = math.degrees(math.atan2(y - cy_center, x - cx_center))
        r, g, b = eval_iridescent_rgb(ang)
        ring_rgba[y, x] = (r, g, b, int(round(band_alpha[y, x] * 255)))

    ring_img = Image.fromarray(ring_rgba, "RGBA")
    img = Image.alpha_composite(img, ring_img)

    # White ghost body
    draw = ImageDraw.Draw(img)
    draw.polygon(poly, fill=(255, 255, 255, 255))

    # Eyes
    for ex, ey, ew, eh in norm_eyes:
        box = [gx + ex * gsize, gy + ey * gsize, gx + (ex + ew) * gsize, gy + (ey + eh) * gsize]
        draw.ellipse(box, fill=(22, 22, 26, 255))

    return img.resize((size, size), Image.LANCZOS)


def render_tray_preview(size, mode, norm_pts, norm_eyes):
    """mode: 0=Offline (muted white/silver), 1=Connecting (iridescent), 2=Online (mint-lime)"""
    scale = 4
    w = size * scale
    img = Image.new("RGBA", (w, w), (0, 0, 0, 0))
    draw = ImageDraw.Draw(img)

    gsize = w * 0.84
    gx = (w - gsize) / 2.0
    gy = (w - gsize) / 2.0
    poly = [(gx + px * gsize, gy + py * gsize) for px, py in norm_pts]

    if mode == 2:
        # Mint-lime glow outline + crisp white-mint body
        draw.polygon(poly, fill=(236, 255, 248, 255), outline=(46, 242, 201, 255), width=max(2, int(w * 0.06)))
        eye_col = (14, 34, 28, 255)
    elif mode == 1:
        draw.polygon(poly, fill=(245, 245, 255, 255), outline=(169, 107, 250, 255), width=max(2, int(w * 0.06)))
        eye_col = (24, 20, 38, 255)
    else:
        draw.polygon(poly, fill=(175, 178, 190, 255), outline=(92, 95, 108, 255), width=max(2, int(w * 0.05)))
        eye_col = (22, 22, 26, 255)

    for ex, ey, ew, eh in norm_eyes:
        box = [gx + ex * gsize, gy + ey * gsize, gx + (ex + ew) * gsize, gy + (ey + eh) * gsize]
        draw.ellipse(box, fill=eye_col)

    return img.resize((size, size), Image.LANCZOS)


def write_svg(norm_pts, norm_eyes):
    # Scale ghost inside 512x512 SVG
    w = 512.0
    gsize = 292.0
    gx = (w - gsize) / 2.0
    gy = (w - gsize) / 2.0
    pts_str = " ".join(
        "{0} {1:.2f} {2:.2f}".format("M" if i == 0 else "L", gx + px * gsize, gy + py * gsize)
        for i, (px, py) in enumerate(norm_pts)
    ) + " Z"

    eye_tags = []
    for ex, ey, ew, eh in norm_eyes:
        cx = gx + (ex + ew / 2.0) * gsize
        cy = gy + (ey + eh / 2.0) * gsize
        rx = (ew / 2.0) * gsize
        ry = (eh / 2.0) * gsize
        eye_tags.append('  <ellipse cx="{0:.2f}" cy="{1:.2f}" rx="{2:.2f}" ry="{3:.2f}" fill="#18181B" />'.format(cx, cy, rx, ry))

    svg = '''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512" width="512" height="512">
  <defs>
    <linearGradient id="bgGrad" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0%" stop-color="#242426" />
      <stop offset="100%" stop-color="#131315" />
    </linearGradient>
    <linearGradient id="irisGrad" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0%" stop-color="#7F99F6" />
      <stop offset="30%" stop-color="#B665FF" />
      <stop offset="65%" stop-color="#79DCB0" />
      <stop offset="100%" stop-color="#C5FF54" />
    </linearGradient>
  </defs>
  <rect x="16" y="16" width="480" height="480" rx="112" fill="url(#bgGrad)" stroke="#32323A" stroke-width="3" />
  <path d="{0}" fill="none" stroke="url(#irisGrad)" stroke-width="32" stroke-linejoin="round" />
  <path d="{0}" fill="none" stroke="#18181B" stroke-width="11" stroke-linejoin="round" />
  <path d="{0}" fill="#FFFFFF" />
{1}
</svg>
'''.format(pts_str, "\n".join(eye_tags))
    with open(OUT_SVG, "w", encoding="utf-8") as f:
        f.write(svg)


def write_csharp_vector(norm_pts, norm_eyes):
    pts_lines = []
    for px, py in norm_pts:
        pts_lines.append("            new PointF({0:.5f}f, {1:.5f}f),".format(px, py))

    le = norm_eyes[0]
    re = norm_eyes[1]

    cs = '''using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace ZapretGUI
{
    public static class WispGhostVector
    {
        public static readonly PointF[] GhostContour = new PointF[]
        {
''' + "\n".join(pts_lines) + '''
        };

        public static readonly RectangleF LeftEye = new RectangleF(''' + "{0:.5f}f, {1:.5f}f, {2:.5f}f, {3:.5f}f".format(*le) + ''');
        public static readonly RectangleF RightEye = new RectangleF(''' + "{0:.5f}f, {1:.5f}f, {2:.5f}f, {3:.5f}f".format(*re) + ''');

        private static readonly float[] StopAngles = new float[] { 35f, 90f, 145f, 225f, 270f, 315f };
        private static readonly Color[] StopColors = new Color[]
        {
            Color.FromArgb(121, 220, 176),
            Color.FromArgb(165, 255, 108),
            Color.FromArgb(197, 255, 84),
            Color.FromArgb(127, 153, 246),
            Color.FromArgb(169, 107, 250),
            Color.FromArgb(182, 101, 255)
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
'''
    with open(OUT_CS, "w", encoding="utf-8") as f:
        f.write(cs)


def save_preview_sheet(frames_by_size, norm_pts, norm_eyes):
    os.makedirs(os.path.dirname(OUT_SHEET), exist_ok=True)
    sheet = Image.new("RGBA", (820, 420), (15, 15, 19, 255))
    draw = ImageDraw.Draw(sheet)

    # Dark backdrop preview
    draw.rounded_rectangle([20, 20, 420, 390], radius=18, fill=(11, 11, 13, 255), outline=(36, 36, 46, 255))
    f256 = frames_by_size[256]
    sheet.alpha_composite(f256, (40, 40))

    # Light checker backdrop for small sizes + tray icons
    draw.rounded_rectangle([440, 20, 800, 390], radius=18, fill=(235, 236, 240, 255))
    x_cursor = 470
    for s in (64, 32, 24, 16):
        fr = frames_by_size[s]
        sheet.alpha_composite(fr, (x_cursor, 60))
        x_cursor += s + 24

    # Dark taskbar strip for 32/16px + tray icons
    draw.rounded_rectangle([460, 170, 780, 240], radius=10, fill=(24, 24, 30, 255))
    sheet.alpha_composite(frames_by_size[32], (485, 189))
    sheet.alpha_composite(frames_by_size[16], (545, 197))

    for idx, mode in enumerate((0, 1, 2)):
        tr = render_tray_preview(32, mode, norm_pts, norm_eyes)
        sheet.alpha_composite(tr, (600 + idx * 52, 189))

    sheet.save(OUT_SHEET, "PNG")


def main():
    norm_pts, norm_eyes = extract_ghost_vector()
    print("Extracted ghost contour points:", len(norm_pts), "eyes:", len(norm_eyes))

    write_svg(norm_pts, norm_eyes)
    if "--write-cs" in sys.argv:
        write_csharp_vector(norm_pts, norm_eyes)

    sizes = [16, 24, 32, 48, 64, 128, 256]
    frames = [render_app_icon_frame(s, norm_pts, norm_eyes) for s in sizes]
    frames_map = dict(zip(sizes, frames))

    frames[-1].save(
        OUT_ICO,
        format="ICO",
        sizes=[(s, s) for s in sizes],
        append_images=frames[:-1],
    )
    if OUT_SHEET:
        save_preview_sheet(frames_map, norm_pts, norm_eyes)
        print("Generated:", OUT_ICO, OUT_SVG, OUT_CS, OUT_SHEET)
    else:
        print("Generated:", OUT_ICO, OUT_SVG, OUT_CS)


if __name__ == "__main__":
    main()
