using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ZapretGUI
{
    public class WispRadialDial : Control
    {
        private const float WheelCenterX = -14f;
        private const float StepDeg = 18.5f;
        private const float InnerRingRadius = 29f;
        private const float DotRingRadius = 40f;
        private const float MinorTickIn = 47f;
        private const float MinorTickOut = 52f;
        private const float MajorTickIn = 45f;
        private const float MajorTickOut = 58f;
        private const float LabelRadius = 84f;
        private const float DividerX = 194f;

        private readonly List<ZapretProfile> _profiles = new List<ZapretProfile>();
        private int _targetIndex;
        private float _anglePos;
        private float _angularVel;
        private int _lastDetentPassed;

        private bool _isOnline;
        private bool _isDraggingWheel;
        private bool _isCoasting;
        private float _dragStartY;
        private float _dragLastY;
        private float _dragTotalMoved;
        private float _dragEstVel;

        private bool _isHelpActive;
        private int _hoveredButton; // 0 = none, 1 = prev, 2 = next, 3 = help
        private int _pressedButton;
        private float _reticlePulse;
        private float _lockGlow;
        private float _prevBtnHover;
        private float _nextBtnHover;

        private bool _commitPending;
        private float _commitCooldown;
        private int _wheelAccum;

        private Font _labelFont;
        private Font _labelActiveFont;
        private Font _microFont;
        private Font _headingFont;
        private Font _descFont;
        private Font _monoCountFont;

        // Cached GDI+ paint resources for zero-GC 144Hz dial spinning
        private readonly StringFormat _sfNear = new StringFormat();
        private readonly StringFormat _sfCenter = new StringFormat();
        private readonly StringFormat _sfHeading = new StringFormat();
        private readonly PointF[] _triPts = new PointF[3];
        private Bitmap _auraBmp;
        private Color _cachedAuraAccent = Color.Empty;
        private LinearGradientBrush _topFadeBrush;
        private LinearGradientBrush _botFadeBrush;
        private LinearGradientBrush _dividerBrush;
        private WispThemeId _cachedSurfaceTheme;
        private int _cachedSurfaceRevision = -1;
        private bool _surfaceCacheBuilt;

        public delegate void DetentTickHandler(int detentIndex);

        public event EventHandler SelectedIndexChanged;
        public event EventHandler SelectedIndexCommitted;
        public event DetentTickHandler DetentTicked;
        public event EventHandler HelpBadgeClicked;

        public WispRadialDial()
        {
            _labelFont = UiFonts.CreateSmall(8.8f, false);
            _labelActiveFont = UiFonts.CreateText(9.6f, true);
            _microFont = UiFonts.CreateSmall(7.2f, true);
            _headingFont = UiFonts.CreateDisplay(12.4f, true);
            _descFont = UiFonts.CreateSmall(7.9f, false);
            _monoCountFont = UiFonts.CreateMono(8.5f);

            _sfNear.Alignment = StringAlignment.Near;
            _sfNear.LineAlignment = StringAlignment.Center;
            _sfCenter.Alignment = StringAlignment.Center;
            _sfCenter.LineAlignment = StringAlignment.Center;
            _sfHeading.Alignment = StringAlignment.Near;
            _sfHeading.LineAlignment = StringAlignment.Near;
            _sfHeading.Trimming = StringTrimming.EllipsisCharacter;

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
            Size = UiScale.Sz(314, 160);
            Cursor = Cursors.Hand;
        }

        public int ProfileCount
        {
            get { return _profiles.Count; }
        }

        public int SelectedIndex
        {
            get { return _targetIndex; }
            set
            {
                if (_profiles.Count == 0)
                {
                    _targetIndex = 0;
                    return;
                }
                int clamped = ClampIndex(value);
                if (clamped != _targetIndex)
                {
                    _targetIndex = clamped;
                    _isCoasting = false;
                    _reticlePulse = Math.Max(_reticlePulse, 0.55f);
                    Invalidate();
                    RaiseSelectedIndexChanged();
                }
            }
        }

        public bool IsOnline
        {
            get { return _isOnline; }
            set
            {
                if (_isOnline != value)
                {
                    _isOnline = value;
                    Invalidate();
                }
            }
        }

        public bool IsHelpActive
        {
            get { return _isHelpActive; }
            set
            {
                if (_isHelpActive != value)
                {
                    _isHelpActive = value;
                    Invalidate();
                }
            }
        }

        public bool IsHighMotion
        {
            get
            {
                if (_isDraggingWheel || _isCoasting) return true;
                if (Math.Abs(_targetIndex - _anglePos) > 0.015f) return true;
                if (Math.Abs(_angularVel) > 0.08f) return true;
                if (_reticlePulse > 0.03f || _lockGlow > 0.03f) return true;
                return false;
            }
        }

        public Rectangle HelpBadgeBounds
        {
            get { return UiScale.Rect(284, 12, 18, 18); }
        }

        private Rectangle PrevButtonBounds
        {
            get { return UiScale.Rect(162, 50, 22, 22); }
        }

        private Rectangle NextButtonBounds
        {
            get { return UiScale.Rect(162, 88, 22, 22); }
        }

        public void SetProfiles(List<ZapretProfile> profiles, int initialIndex)
        {
            _profiles.Clear();
            if (profiles != null)
            {
                _profiles.AddRange(profiles);
            }
            SetInitialIndex(initialIndex);
        }

        public void SetInitialIndex(int index)
        {
            int clamped = ClampIndex(index);
            _targetIndex = clamped;
            _anglePos = clamped;
            _angularVel = 0f;
            _lastDetentPassed = clamped;
            _isDraggingWheel = false;
            _isCoasting = false;
            _commitPending = false;
            _commitCooldown = 0f;
            _wheelAccum = 0;
            _reticlePulse = 0f;
            _lockGlow = 0f;
            Invalidate();
        }

        public void SetPreviewPos(int index)
        {
            SetInitialIndex(index);
            _lockGlow = 0.85f;
            _reticlePulse = 0.35f;
        }

        private int ClampIndex(int idx)
        {
            if (_profiles.Count == 0) return 0;
            if (idx < 0) return 0;
            if (idx >= _profiles.Count) return _profiles.Count - 1;
            return idx;
        }

        private void RaiseSelectedIndexChanged()
        {
            EventHandler handler = SelectedIndexChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void RaiseSelectedIndexCommitted()
        {
            EventHandler handler = SelectedIndexCommitted;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public bool StepAnimation(float dt)
        {
            if (dt <= 0f) return false;
            if (dt > 0.05f) dt = 0.05f;

            bool changed = false;

            if (_isDraggingWheel)
            {
                changed = true;
            }
            else if (_isCoasting && _profiles.Count > 0)
            {
                _anglePos += _angularVel * dt;
                _angularVel *= (float)Math.Exp(-dt * 4.4);

                float maxIdx = _profiles.Count - 1;
                if (_anglePos < -0.35f)
                {
                    _anglePos = -0.35f;
                    _angularVel = Math.Abs(_angularVel) * 0.35f;
                }
                else if (_anglePos > maxIdx + 0.35f)
                {
                    _anglePos = maxIdx + 0.35f;
                    _angularVel = -Math.Abs(_angularVel) * 0.35f;
                }

                int midDetent = ClampIndex((int)Math.Round(_anglePos));
                if (midDetent != _targetIndex)
                {
                    _targetIndex = midDetent;
                    RaiseSelectedIndexChanged();
                }

                if (Math.Abs(_angularVel) < 1.55f || _anglePos < 0f || _anglePos > maxIdx)
                {
                    _isCoasting = false;
                    int snap = ClampIndex((int)Math.Round(_anglePos + _angularVel * 0.08f));
                    if (snap != _targetIndex)
                    {
                        _targetIndex = snap;
                        RaiseSelectedIndexChanged();
                    }
                }
                changed = true;
            }
            else if (_profiles.Count > 0)
            {
                float diff = _targetIndex - _anglePos;
                if (Math.Abs(diff) > 0.003f || Math.Abs(_angularVel) > 0.02f)
                {
                    float accel = 225f * diff - 21f * _angularVel;
                    _angularVel += accel * dt;
                    _anglePos += _angularVel * dt;
                    changed = true;

                    if (Math.Abs(_targetIndex - _anglePos) < 0.004f && Math.Abs(_angularVel) < 0.05f)
                    {
                        _anglePos = _targetIndex;
                        _angularVel = 0f;
                        _lockGlow = 1.0f;
                    }
                }
                else if (_anglePos != _targetIndex)
                {
                    _anglePos = _targetIndex;
                    _angularVel = 0f;
                    _lockGlow = 1.0f;
                    changed = true;
                }
            }

            // Detect detent pass while wheel spins for tactile reticle kick
            int currentDetent = ClampIndex((int)Math.Round(_anglePos));
            if (currentDetent != _lastDetentPassed)
            {
                _lastDetentPassed = currentDetent;
                _reticlePulse = 1.0f;
                DetentTickHandler tickHandler = DetentTicked;
                if (tickHandler != null) tickHandler(currentDetent);
                changed = true;
            }

            if (_reticlePulse > 0.004f)
            {
                _reticlePulse *= (float)Math.Exp(-dt * 13.0);
                if (_reticlePulse < 0.004f) _reticlePulse = 0f;
                changed = true;
            }

            if (_lockGlow > 0.004f)
            {
                _lockGlow *= (float)Math.Exp(-dt * 5.2);
                if (_lockGlow < 0.004f) _lockGlow = 0f;
                changed = true;
            }

            float pTarget = (_hoveredButton == 1) ? 1f : 0f;
            float nTarget = (_hoveredButton == 2) ? 1f : 0f;
            float kBtn = 1f - (float)Math.Exp(-dt * 15.0);
            if (Math.Abs(pTarget - _prevBtnHover) > 0.005f) { _prevBtnHover += (pTarget - _prevBtnHover) * kBtn; changed = true; }
            else if (_prevBtnHover != pTarget) { _prevBtnHover = pTarget; changed = true; }

            if (Math.Abs(nTarget - _nextBtnHover) > 0.005f) { _nextBtnHover += (nTarget - _nextBtnHover) * kBtn; changed = true; }
            else if (_nextBtnHover != nTarget) { _nextBtnHover = nTarget; changed = true; }

            if (_commitPending && !_isDraggingWheel && !_isCoasting)
            {
                if (_commitCooldown > 0f)
                {
                    _commitCooldown -= dt;
                }
                if (_commitCooldown <= 0f && Math.Abs(_targetIndex - _anglePos) < 0.08f)
                {
                    _commitPending = false;
                    _commitCooldown = 0f;
                    RaiseSelectedIndexCommitted();
                }
            }

            if (changed) Invalidate();
            return changed;
        }

        private void StepTarget(int delta, bool withCooldown)
        {
            if (_profiles.Count <= 0) return;
            int next = ClampIndex(_targetIndex + delta);
            if (next != _targetIndex)
            {
                _targetIndex = next;
                _isCoasting = false;
                _reticlePulse = 0.85f;
                _commitPending = true;
                _commitCooldown = withCooldown ? 0.25f : 0f;
                Invalidate();
                RaiseSelectedIndexChanged();
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right ||
                keyData == Keys.Up || keyData == Keys.Down ||
                keyData == Keys.Home || keyData == Keys.End)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoveredButton = 0;
            _pressedButton = 0;
            _wheelAccum = 0;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _profiles.Count == 0) return;
            Focus();

            if (PrevButtonBounds.Contains(e.Location))
            {
                _pressedButton = 1;
                Invalidate();
                return;
            }
            if (NextButtonBounds.Contains(e.Location))
            {
                _pressedButton = 2;
                Invalidate();
                return;
            }
            if (HelpBadgeBounds.Contains(e.Location))
            {
                _pressedButton = 3;
                Invalidate();
                return;
            }

            if (e.X <= UiScale.Px(156))
            {
                _isDraggingWheel = true;
                _isCoasting = false;
                _dragStartY = e.Y;
                _dragLastY = e.Y;
                _dragTotalMoved = 0f;
                _dragEstVel = 0f;
                _angularVel = 0f;
                Capture = true;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            if (_isDraggingWheel)
            {
                float dy = e.Y - _dragLastY;
                _dragLastY = e.Y;
                _dragTotalMoved += Math.Abs(dy);

                float deltaUnits = -dy / (33.0f * UiScale.Factor);
                float nextPos = _anglePos + deltaUnits;
                float maxIdx = Math.Max(0, _profiles.Count - 1);
                if (nextPos < 0f)
                {
                    nextPos = _anglePos + deltaUnits * 0.28f;
                    if (nextPos < -0.55f) nextPos = -0.55f;
                }
                else if (nextPos > maxIdx)
                {
                    nextPos = _anglePos + deltaUnits * 0.28f;
                    if (nextPos > maxIdx + 0.55f) nextPos = maxIdx + 0.55f;
                }

                _anglePos = nextPos;
                float instVel = deltaUnits / 0.016f;
                _dragEstVel = _dragEstVel * 0.65f + instVel * 0.35f;

                int snapped = ClampIndex((int)Math.Round(_anglePos));
                if (snapped != _targetIndex)
                {
                    _targetIndex = snapped;
                    _reticlePulse = 1.0f;
                    RaiseSelectedIndexChanged();
                }

                Invalidate();
                return;
            }

            int prevHover = _hoveredButton;
            if (PrevButtonBounds.Contains(e.Location)) _hoveredButton = 1;
            else if (NextButtonBounds.Contains(e.Location)) _hoveredButton = 2;
            else if (HelpBadgeBounds.Contains(e.Location)) _hoveredButton = 3;
            else _hoveredButton = 0;

            if (prevHover != _hoveredButton) Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (_pressedButton != 0)
            {
                int pressed = _pressedButton;
                _pressedButton = 0;
                if (pressed == 1 && PrevButtonBounds.Contains(e.Location))
                {
                    StepTarget(-1, true);
                }
                else if (pressed == 2 && NextButtonBounds.Contains(e.Location))
                {
                    StepTarget(1, true);
                }
                else if (pressed == 3 && HelpBadgeBounds.Contains(e.Location))
                {
                    EventHandler h = HelpBadgeClicked;
                    if (h != null) h(this, EventArgs.Empty);
                }
                Invalidate();
                return;
            }

            if (_isDraggingWheel)
            {
                _isDraggingWheel = false;
                Capture = false;

                if (_dragTotalMoved < 5f * UiScale.Factor)
                {
                    // Treat as click on wheel item: jump smoothly to clicked radial angle
                    float s = UiScale.Factor;
                    float cy = Height * 0.5f;
                    float dx = e.X - WheelCenterX * s;
                    float dy = e.Y - cy;
                    if (dx > 8f * s)
                    {
                        float deg = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI);
                        int deltaIdx = (int)Math.Round(deg / StepDeg);
                        int clickedIdx = ClampIndex(_targetIndex + deltaIdx);
                        if (clickedIdx != _targetIndex)
                        {
                            _targetIndex = clickedIdx;
                            _commitPending = true;
                            _commitCooldown = 0.12f;
                            RaiseSelectedIndexChanged();
                        }
                    }
                }
                else if (Math.Abs(_dragEstVel) > 1.25f)
                {
                    _isCoasting = true;
                    _angularVel = Math.Max(-22f, Math.Min(22f, _dragEstVel));
                    _commitPending = true;
                    _commitCooldown = 0.08f;
                }
                else
                {
                    int finalIdx = ClampIndex((int)Math.Round(_anglePos));
                    if (finalIdx != _targetIndex)
                    {
                        _targetIndex = finalIdx;
                        RaiseSelectedIndexChanged();
                    }
                    _commitPending = true;
                    _commitCooldown = 0.05f;
                }
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            HandledMouseEventArgs hme = e as HandledMouseEventArgs;
            if (hme != null)
            {
                hme.Handled = true;
            }
        }

        public void ApplyExternalWheelDelta(int wheelDelta)
        {
            if (_profiles.Count == 0 || wheelDelta == 0) return;
            _wheelAccum += wheelDelta;
            while (_wheelAccum >= 120)
            {
                _wheelAccum -= 120;
                StepTarget(-1, true);
            }
            while (_wheelAccum <= -120)
            {
                _wheelAccum += 120;
                StepTarget(1, true);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_profiles.Count == 0) return;

            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Left)
            {
                StepTarget(-1, true);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Right)
            {
                StepTarget(1, true);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Home)
            {
                SelectedIndex = 0;
                _commitPending = true;
                _commitCooldown = 0.20f;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.End)
            {
                SelectedIndex = _profiles.Count - 1;
                _commitPending = true;
                _commitCooldown = 0.20f;
                e.Handled = true;
            }
        }

        private Color ActiveAccentColor(ZapretProfile current)
        {
            return UiTheme.StateAccent;
        }

        private void EnsureSurfaceCaches()
        {
            if (_surfaceCacheBuilt && _cachedSurfaceTheme == UiTheme.CurrentTheme && _cachedSurfaceRevision == UiTheme.ThemeRevision) return;

            DisposeSurfaceCaches();
            _cachedSurfaceTheme = UiTheme.CurrentTheme;
            _cachedSurfaceRevision = UiTheme.ThemeRevision;
            _surfaceCacheBuilt = true;

            float s = UiScale.Factor;
            Color surf = UiTheme.Surface;
            Color surfClear = Color.FromArgb(0, surf);
            float fadeH = 26f * s;
            _topFadeBrush = new LinearGradientBrush(new PointF(0f, 0f), new PointF(0f, fadeH), surf, surfClear);
            _botFadeBrush = new LinearGradientBrush(new PointF(0f, Height - fadeH), new PointF(0f, Height), surfClear, surf);

            Color divCol = UiTheme.SurfaceBorder;
            Color divClear = Color.FromArgb(0, divCol);
            float divX = DividerX * s;
            _dividerBrush = new LinearGradientBrush(new PointF(divX, 16f * s), new PointF(divX, Height - 16f * s), divClear, divCol);
            ColorBlend cb = new ColorBlend(3);
            cb.Positions = new float[] { 0.0f, 0.5f, 1.0f };
            cb.Colors = new Color[] { divClear, divCol, divClear };
            _dividerBrush.InterpolationColors = cb;
        }

        private void EnsureAuraBitmap(Color accent)
        {
            if (_auraBmp != null && _cachedAuraAccent.ToArgb() == accent.ToArgb()) return;
            if (_auraBmp != null) { _auraBmp.Dispose(); _auraBmp = null; }
            _cachedAuraAccent = accent;

            int aw = UiScale.Px(142);
            int ah = UiScale.Px(128);
            _auraBmp = new Bitmap(aw, ah, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (Graphics ag = Graphics.FromImage(_auraBmp))
            {
                ag.SmoothingMode = SmoothingMode.AntiAlias;
                ag.Clear(Color.Transparent);
                using (GraphicsPath auraPath = new GraphicsPath())
                {
                    auraPath.AddEllipse(0f, 0f, aw, ah);
                    using (PathGradientBrush pgb = new PathGradientBrush(auraPath))
                    {
                        pgb.CenterColor = Color.FromArgb(30, accent);
                        pgb.SurroundColors = new Color[] { Color.FromArgb(0, accent) };
                        ag.FillPath(pgb, auraPath);
                    }
                }
            }
        }

        private void DisposeSurfaceCaches()
        {
            if (_topFadeBrush != null) { _topFadeBrush.Dispose(); _topFadeBrush = null; }
            if (_botFadeBrush != null) { _botFadeBrush.Dispose(); _botFadeBrush = null; }
            if (_dividerBrush != null) { _dividerBrush.Dispose(); _dividerBrush = null; }
            if (_auraBmp != null) { _auraBmp.Dispose(); _auraBmp = null; }
            _cachedAuraAccent = Color.Empty;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            EnsureSurfaceCaches();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float s = UiScale.Factor;
            float wcx = WheelCenterX * s;
            float innerR = InnerRingRadius * s;
            float dotR = DotRingRadius * s;
            float minTickIn = MinorTickIn * s;
            float minTickOut = MinorTickOut * s;
            float majTickIn = MajorTickIn * s;
            float majTickOut = MajorTickOut * s;
            float lblR = LabelRadius * s;
            float divX = DividerX * s;
            float wheelClipW = 158f * s;
            float fadeH = 26f * s;
            float cy = Height * 0.5f;
            ZapretProfile current = (_targetIndex >= 0 && _targetIndex < _profiles.Count) ? _profiles[_targetIndex] : null;
            Color accent = ActiveAccentColor(current);
            EnsureAuraBitmap(accent);

            RectangleF clipRect = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            using (GraphicsPath clipPath = GraphicsHelper.CreateRoundedRect(clipRect, 12.5f * s))
            {
                GraphicsState rootState = g.Save();
                g.SetClip(clipPath);

                // Left wheel half clip
                GraphicsState wheelState = g.Save();
                g.SetClip(new RectangleF(0f, 0f, wheelClipW, Height), CombineMode.Intersect);

                // Cached radial aura behind reticle
                if (_auraBmp != null)
                {
                    g.DrawImageUnscaled(_auraBmp, UiScale.Px(20), (int)Math.Round(cy - _auraBmp.Height * 0.5f));
                }

                // Concentric inner hairline ring (reference inner wheel ring)
                Color ringCol = UiTheme.SurfaceBorderStrong;
                using (Pen ringPen = new Pen(ringCol, Math.Max(1f, s)))
                {
                    g.DrawEllipse(ringPen, wcx - innerR, cy - innerR, innerR * 2f, innerR * 2f);
                }

                // Orbiting dots + minor & major radial ticks
                int minStart = (int)Math.Floor((_anglePos - 3.6f) * 5f);
                int minEnd = (int)Math.Ceiling((_anglePos + 3.6f) * 5f);

                Color dimTickCol = UiTheme.SliderTickDim;
                Color dotDimCol = UiTheme.TextWhisper;

                using (Pen minorPen = new Pen(dimTickCol, Math.Max(1f, s)))
                using (Pen majorDimPen = new Pen(dimTickCol, 1.4f * s))
                using (Pen majorLitPen = new Pen(accent, 1.8f * s))
                using (SolidBrush dotBrush = new SolidBrush(dotDimCol))
                using (SolidBrush dotLitBrush = new SolidBrush(accent))
                {
                    minorPen.StartCap = LineCap.Round;
                    minorPen.EndCap = LineCap.Round;
                    majorDimPen.StartCap = LineCap.Round;
                    majorDimPen.EndCap = LineCap.Round;
                    majorLitPen.StartCap = LineCap.Round;
                    majorLitPen.EndCap = LineCap.Round;

                    for (int m = minStart; m <= minEnd; m++)
                    {
                        bool isMajor = (m % 5 == 0);
                        float itemUnit = m / 5.0f;
                        float deltaDeg = (itemUnit - _anglePos) * StepDeg;
                        if (Math.Abs(deltaDeg) > 64f) continue;

                        double rad = deltaDeg * Math.PI / 180.0;
                        float cos = (float)Math.Cos(rad);
                        float sin = (float)Math.Sin(rad);

                        if (isMajor)
                        {
                            int profIdx = m / 5;
                            bool validProfile = (profIdx >= 0 && profIdx < _profiles.Count);
                            bool isCenter = Math.Abs(deltaDeg) < StepDeg * 0.45f;

                            float x1 = wcx + cos * majTickIn;
                            float y1 = cy + sin * majTickIn;
                            float x2 = wcx + cos * majTickOut;
                            float y2 = cy + sin * majTickOut;
                            g.DrawLine((validProfile && isCenter) ? majorLitPen : majorDimPen, x1, y1, x2, y2);

                            float dx = wcx + cos * dotR;
                            float dy = cy + sin * dotR;
                            float dr = ((validProfile && isCenter) ? 1.8f : 1.15f) * s;
                            g.FillEllipse((validProfile && isCenter) ? dotLitBrush : dotBrush, dx - dr, dy - dr, dr * 2f, dr * 2f);
                        }
                        else
                        {
                            float x1 = wcx + cos * minTickIn;
                            float y1 = cy + sin * minTickIn;
                            float x2 = wcx + cos * minTickOut;
                            float y2 = cy + sin * minTickOut;
                            g.DrawLine(minorPen, x1, y1, x2, y2);
                        }
                    }
                }

                // Radially fanned ALT labels orbiting into the horizontal 3 o'clock reticle
                using (SolidBrush tb = new SolidBrush(UiTheme.TextPrimary))
                {
                    for (int i = 0; i < _profiles.Count; i++)
                    {
                        float deltaDeg = (i - _anglePos) * StepDeg;
                        if (Math.Abs(deltaDeg) > 58f) continue;

                        float distNorm = Math.Abs(deltaDeg) / 56f;
                        float alphaF = 1.0f - distNorm * distNorm * 0.85f;
                        if (alphaF <= 0.04f) continue;

                        bool isFocus = Math.Abs(deltaDeg) < StepDeg * 0.38f;
                        Color baseTxt = isFocus ? UiTheme.TextPrimary : UiTheme.TextMuted;
                        int txtAlpha = (int)Math.Round(255f * GraphicsHelper.Clamp01(alphaF));
                        tb.Color = Color.FromArgb(txtAlpha, baseTxt);
                        Font fnt = isFocus ? _labelActiveFont : _labelFont;

                        GraphicsState itemSt = g.Save();
                        g.TranslateTransform(wcx, cy);
                        g.RotateTransform(deltaDeg);
                        g.DrawString(_profiles[i].DisplayName, fnt, tb, new RectangleF(lblR, -12f * s, 68f * s, 24f * s), _sfNear);
                        g.Restore(itemSt);
                    }
                }

                // Cached top/bottom vignette fades on wheel drum edge
                g.FillRectangle(_topFadeBrush, 0f, 0f, wheelClipW, fadeH);
                g.FillRectangle(_botFadeBrush, 0f, Height - fadeH, wheelClipW, fadeH);

                // Stationary 3 o'clock Stadium Pill Reticle [ ALT N  ◀ ]
                float pulseExpand = _reticlePulse * 1.8f * s;
                float pillX = 62f * s - pulseExpand * 0.5f;
                float pillW = 90f * s + pulseExpand;
                float pillH = 30f * s + pulseExpand * 0.6f;
                float pillY = cy - pillH * 0.5f;
                RectangleF pillRect = new RectangleF(pillX, pillY, pillW, pillH);

                int pillFillA = UiTheme.IsLight ? (int)Math.Round(18f + _lockGlow * 16f) : (int)Math.Round(26f + _lockGlow * 22f);
                int pillBorderA = (int)Math.Round(165f + _reticlePulse * 75f + _lockGlow * 60f);
                if (pillBorderA > 255) pillBorderA = 255;

                using (GraphicsPath pillPath = GraphicsHelper.CreateRoundedRect(pillRect, pillH * 0.5f))
                using (SolidBrush pillFill = new SolidBrush(Color.FromArgb(pillFillA, accent)))
                using (Pen pillPen = new Pen(Color.FromArgb(pillBorderA, accent), 1.45f * s))
                {
                    g.FillPath(pillFill, pillPath);
                    g.DrawPath(pillPen, pillPath);
                }

                // Left-pointing reticle triangle inside pill (kicks inward on detent pass)
                float kick = _reticlePulse * 2.6f * s;
                float tipX = pillX + pillW - 14f * s - kick;
                _triPts[0] = new PointF(tipX, cy);
                _triPts[1] = new PointF(tipX + 6.2f * s, cy - 4.0f * s);
                _triPts[2] = new PointF(tipX + 6.2f * s, cy + 4.0f * s);
                using (SolidBrush triBrush = new SolidBrush(accent))
                {
                    g.FillPolygon(triBrush, _triPts);
                }

                g.Restore(wheelState);

                // Two sleek micro chevron controls mounted cleanly next to the wheel reticle
                bool canPrev = (_profiles.Count > 0 && _targetIndex > 0);
                bool canNext = (_profiles.Count > 0 && _targetIndex < _profiles.Count - 1);
                DrawMicroChevronButton(g, PrevButtonBounds, true, canPrev, _prevBtnHover, _pressedButton == 1, accent);
                DrawMicroChevronButton(g, NextButtonBounds, false, canNext, _nextBtnHover, _pressedButton == 2, accent);

                // Cached vertical divider between wheel controls & minimal telemetry column
                using (Pen divPen = new Pen(_dividerBrush, Math.Max(1f, s)))
                {
                    g.DrawLine(divPen, divX, 18f * s, divX, Height - 18f * s);
                }

                // '?' click-to-toggle help badge in top-right corner
                Rectangle hb = HelpBadgeBounds;
                bool helpHov = (_hoveredButton == 3);
                bool helpLit = helpHov || _isHelpActive;
                Color hbFill = _isHelpActive
                    ? Color.FromArgb(UiTheme.IsLight ? 28 : 40, accent)
                    : (helpHov ? UiTheme.ThumbBg : UiTheme.SurfaceElevated);
                Color hbBorder = helpLit ? accent : UiTheme.SurfaceBorder;
                Color hbFg = helpLit ? UiTheme.TextPrimary : UiTheme.TextMuted;
                using (SolidBrush hbf = new SolidBrush(hbFill))
                using (Pen hbp = new Pen(hbBorder, Math.Max(1f, s)))
                using (SolidBrush hbt = new SolidBrush(hbFg))
                {
                    g.FillEllipse(hbf, hb);
                    g.DrawEllipse(hbp, hb);
                    g.DrawString("?", _microFont, hbt, new RectangleF(hb.X, hb.Y + 0.5f, hb.Width, hb.Height), _sfCenter);
                }

                // Minimalist right info column: label, clean mode number, compact index counter
                using (SolidBrush whisperBrush = new SolidBrush(UiTheme.TextWhisper))
                {
                    g.DrawString(WispStrings.DialHeaderLabel, _microFont, whisperBrush, new RectangleF(206f * s, 40f * s, 96f * s, 16f * s), _sfNear);
                }

                if (current != null)
                {
                    string heading = WispStrings.DialModeTitle(current.Index);
                    using (SolidBrush hBrush = new SolidBrush(UiTheme.TextPrimary))
                    {
                        g.DrawString(heading, _headingFont, hBrush, new RectangleF(205f * s, 60f * s, 106f * s, 28f * s), _sfHeading);
                    }

                    string counterText = string.Format("{0:00} / {1:00}", _targetIndex + 1, _profiles.Count);
                    using (SolidBrush dBrush = new SolidBrush(UiTheme.TextMuted))
                    {
                        g.DrawString(counterText, _monoCountFont, dBrush, new RectangleF(206f * s, 92f * s, 102f * s, 20f * s), _sfHeading);
                    }
                }
                else
                {
                    using (SolidBrush errBrush = new SolidBrush(UiTheme.Danger))
                    {
                        g.DrawString(WispStrings.DialNoProfiles, _descFont, errBrush, new RectangleF(206f * s, 64f * s, 102f * s, 32f * s));
                    }
                }

                g.Restore(rootState);
            }
        }

        private void DrawMicroChevronButton(Graphics g, Rectangle bounds, bool isUp, bool enabled, float hoverAlpha, bool pressed, Color accent)
        {
            Color bgIdle = UiTheme.SurfaceElevated;
            Color bgHover = UiTheme.ThumbBg;
            Color bg = pressed
                ? UiTheme.SurfaceBorderStrong
                : GraphicsHelper.LerpColor(bgIdle, bgHover, enabled ? hoverAlpha : 0f);

            Color border = GraphicsHelper.LerpColor(UiTheme.SurfaceBorder, accent, enabled ? (hoverAlpha * 0.72f) : 0f);
            Color fg = !enabled
                ? UiTheme.TextWhisper
                : GraphicsHelper.LerpColor(UiTheme.TextMuted, UiTheme.TextPrimary, hoverAlpha);

            float s = UiScale.Factor;
            float penW = Math.Max(1f, s);
            RectangleF r = new RectangleF(bounds.X + 0.5f * penW, bounds.Y + 0.5f * penW, bounds.Width - 1.5f * penW, bounds.Height - 1.5f * penW);
            using (SolidBrush fb = new SolidBrush(bg))
            using (Pen bp = new Pen(border, penW))
            {
                g.FillEllipse(fb, r);
                g.DrawEllipse(bp, r);
            }

            float mx = bounds.X + bounds.Width * 0.5f;
            float my = bounds.Y + bounds.Height * 0.5f;
            using (Pen cp = new Pen(fg, 1.5f * s))
            {
                cp.StartCap = LineCap.Round;
                cp.EndCap = LineCap.Round;
                cp.LineJoin = LineJoin.Round;
                if (isUp)
                {
                    g.DrawLine(cp, mx - 3.6f * s, my + 1.6f * s, mx, my - 2.0f * s);
                    g.DrawLine(cp, mx, my - 2.0f * s, mx + 3.6f * s, my + 1.6f * s);
                }
                else
                {
                    g.DrawLine(cp, mx - 3.6f * s, my - 1.6f * s, mx, my + 2.0f * s);
                    g.DrawLine(cp, mx, my + 2.0f * s, mx + 3.6f * s, my - 1.6f * s);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeSurfaceCaches();
                _sfNear.Dispose();
                _sfCenter.Dispose();
                _sfHeading.Dispose();
                if (_labelFont != null) { _labelFont.Dispose(); _labelFont = null; }
                if (_labelActiveFont != null) { _labelActiveFont.Dispose(); _labelActiveFont = null; }
                if (_microFont != null) { _microFont.Dispose(); _microFont = null; }
                if (_headingFont != null) { _headingFont.Dispose(); _headingFont = null; }
                if (_descFont != null) { _descFont.Dispose(); _descFont = null; }
                if (_monoCountFont != null) { _monoCountFont.Dispose(); _monoCountFont = null; }
            }
            base.Dispose(disposing);
        }
    }
}
