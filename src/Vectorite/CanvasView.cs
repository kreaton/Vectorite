using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vectorite.Core;
using SkiaSharp;

namespace Vectorite;

public enum Tool { Select, Rectangle, Rounded, Ellipse, Line, Triangle, Polygon, Star, Heart, Text, Pen }

/// <summary>The drawing surface: renders with Skia and handles selecting, moving, resizing and drawing.</summary>
public sealed class CanvasView : FrameworkElement
{
    private enum Drag { None, Move, Resize, Rotate, Create, Marquee, Pan, PenHandle }
    private sealed record PenNode(SKPoint P, SKPoint Handle);

    public Editor Editor { get; set; } = null!;
    public Func<Shape> NewShape { get; set; } = () => new Shape();
    public Action<Shape>? TextCreated;
    public Action? ToolChanged, ViewChanged, Edited;

    private Tool _tool;
    public Tool Tool
    {
        get => _tool;
        set { FinishPen(false); _tool = value; Cursor = value == Tool.Select ? Cursors.Arrow : Cursors.Cross; ToolChanged?.Invoke(); InvalidateVisual(); }
    }

    public bool ShowGrid { get; set; }
    public bool Snap { get; set; } = true;
    public float Zoom { get; private set; } = 1;
    private SKPoint _origin;          // canvas top-left, in view units
    private bool _fitPending = true;
    private WriteableBitmap? _bitmap;

    private Drag _drag;
    private SKPoint _start, _last;    // document coordinates
    private Point _panStart;
    private int _handle;
    private List<Shape> _before = new();
    private Shape? _creating;
    private readonly List<PenNode> _pen = new();
    private float? _guideX, _guideY;
    private bool _changed;

    public CanvasView() { Focusable = true; ClipToBounds = true; }

    private float GridStep => Math.Max(1, (float)Math.Round(Editor.Doc.Width / 32));
    private SKPoint ToDoc(Point p) => new(((float)p.X - _origin.X) / Zoom, ((float)p.Y - _origin.Y) / Zoom);
    private SKPoint ToView(SKPoint d) => new(d.X * Zoom + _origin.X, d.Y * Zoom + _origin.Y);

    public void Fit()
    {
        if (ActualWidth < 10 || ActualHeight < 10) { _fitPending = true; return; }
        var d = Editor.Doc;
        Zoom = Math.Clamp((float)Math.Min((ActualWidth - 60) / d.Width, (ActualHeight - 60) / d.Height), .02f, 40);
        _origin = new SKPoint((float)(ActualWidth - d.Width * Zoom) / 2, (float)(ActualHeight - d.Height * Zoom) / 2);
        _fitPending = false;
        ViewChanged?.Invoke();
        InvalidateVisual();
    }

    public void ZoomBy(float factor, Point? around = null)
    {
        var p = around ?? new Point(ActualWidth / 2, ActualHeight / 2);
        var anchor = ToDoc(p);
        Zoom = Math.Clamp(Zoom * factor, .02f, 40);
        _origin = new SKPoint((float)p.X - anchor.X * Zoom, (float)p.Y - anchor.Y * Zoom);
        ViewChanged?.Invoke();
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo info)
    {
        base.OnRenderSizeChanged(info);
        if (_fitPending) Fit();
    }

    // ---------- drawing ----------

    protected override void OnRender(DrawingContext dc)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX), h = (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY);
        if (w < 1 || h < 1 || Editor == null) return;
        if (_bitmap == null || _bitmap.PixelWidth != w || _bitmap.PixelHeight != h)
            _bitmap = new WriteableBitmap(w, h, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32, null);

        _bitmap.Lock();
        try
        {
            using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul), _bitmap.BackBuffer, _bitmap.BackBufferStride);
            var c = surface.Canvas;
            c.Clear(new SKColor(0xD4, 0xD7, 0xDD));
            c.Scale((float)dpi.DpiScaleX, (float)dpi.DpiScaleY);
            Paint(c);
            _bitmap.AddDirtyRect(new Int32Rect(0, 0, w, h));
        }
        finally { _bitmap.Unlock(); }
        dc.DrawImage(_bitmap, new Rect(0, 0, w / dpi.DpiScaleX, h / dpi.DpiScaleY));
    }

    private void Paint(SKCanvas c)
    {
        var doc = Editor.Doc;
        var page = SKRect.Create(_origin.X, _origin.Y, doc.Width * Zoom, doc.Height * Zoom);
        DrawChecker(c, page);

        c.Save();
        c.Translate(_origin.X, _origin.Y);
        c.Scale(Zoom);
        Renderer.Draw(c, doc);
        if (_creating != null) Renderer.Draw(c, _creating);
        c.Restore();

        using var line = new SKPaint { Style = SKPaintStyle.Stroke, IsAntialias = true, StrokeWidth = 1 };
        if (ShowGrid && GridStep * Zoom >= 4)
        {
            line.Color = new SKColor(0, 0, 0, 40);
            for (float x = GridStep; x < doc.Width; x += GridStep) c.DrawLine(ToView(new(x, 0)), ToView(new(x, doc.Height)), line);
            for (float y = GridStep; y < doc.Height; y += GridStep) c.DrawLine(ToView(new(0, y)), ToView(new(doc.Width, y)), line);
        }
        line.Color = new SKColor(0x80, 0x84, 0x90);
        c.DrawRect(page, line);

        line.Color = new SKColor(0xEC, 0x48, 0x99);
        if (_guideX is { } gx) c.DrawLine(ToView(new(gx, 0)).X, 0, ToView(new(gx, 0)).X, (float)ActualHeight, line);
        if (_guideY is { } gy) c.DrawLine(0, ToView(new(0, gy)).Y, (float)ActualWidth, ToView(new(0, gy)).Y, line);

        line.Color = new SKColor(0x25, 0x63, 0xEB);
        var selected = Editor.Selected;
        foreach (var s in selected)
        {
            var m = Geometry.Transform(s);
            var pts = new[] { new SKPoint(0, 0), new(s.Width, 0), new(s.Width, s.Height), new(0, s.Height) }.Select(p => ToView(m.MapPoint(p))).ToArray();
            for (int i = 0; i < 4; i++) c.DrawLine(pts[i], pts[(i + 1) % 4], line);
        }
        if (Tool == Tool.Select && selected.Count > 0)
        {
            using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
            foreach (var (index, p) in Handles())
            {
                var v = ToView(p);
                if (index == 8) { c.DrawCircle(v, 6, white); c.DrawCircle(v, 6, line); }
                else { c.DrawRect(v.X - 4, v.Y - 4, 8, 8, white); c.DrawRect(v.X - 4, v.Y - 4, 8, 8, line); }
            }
        }
        if (_drag == Drag.Marquee)
        {
            var a = ToView(_start); var b = ToView(_last);
            c.DrawRect(new SKRect(a.X, a.Y, b.X, b.Y).Standardized, line);
        }
        if (_pen.Count > 0)
        {
            using var path = PenPath(false, _last);
            path.Transform(SKMatrix.CreateScaleTranslation(Zoom, Zoom, _origin.X, _origin.Y));
            c.DrawPath(path, line);
            foreach (var n in _pen) c.DrawCircle(ToView(n.P), 3, line);
        }
    }

    private static void DrawChecker(SKCanvas c, SKRect page)
    {
        using var bitmap = new SKBitmap(16, 16);
        bitmap.Erase(SKColors.White);
        using (var tile = new SKCanvas(bitmap))
        {
            using var grey = new SKPaint { Color = new SKColor(0xE5, 0xE7, 0xEB) };
            tile.DrawRect(0, 0, 8, 8, grey);
            tile.DrawRect(8, 8, 8, 8, grey);
        }
        using var paint = new SKPaint { Shader = SKShader.CreateBitmap(bitmap, SKShaderTileMode.Repeat, SKShaderTileMode.Repeat) };
        c.DrawRect(page, paint);
    }

    // ---------- handles ----------

    private static readonly (float X, float Y)[] Unit = { (0, 0), (.5f, 0), (1, 0), (1, .5f), (1, 1), (.5f, 1), (0, 1), (0, .5f) };

    private SKRect SelectionBounds(IEnumerable<Shape> shapes) =>
        shapes.Select(Geometry.Bounds).Aggregate((a, b) => { a.Union(b); return a; });

    /// <summary>Handle positions in document units. 0-7 resize (clockwise from top-left), 8 rotates.</summary>
    private IEnumerable<(int, SKPoint)> Handles()
    {
        var sel = Editor.Selected;
        if (sel.Count == 1)
        {
            var s = sel[0];
            var m = Geometry.Transform(s);
            for (int i = 0; i < 8; i++) yield return (i, m.MapPoint(Unit[i].X * s.Width, Unit[i].Y * s.Height));
            var top = m.MapPoint(s.Width / 2, s.FlipY ? s.Height : 0);
            var dir = top - new SKPoint(s.CenterX, s.CenterY);
            if (dir.Length < .001f) dir = new SKPoint(0, -1);
            float k = 24 / Zoom / dir.Length;
            yield return (8, new SKPoint(top.X + dir.X * k, top.Y + dir.Y * k));
        }
        else if (sel.Count > 1)
        {
            var b = SelectionBounds(sel);
            foreach (var i in new[] { 0, 2, 4, 6 }) yield return (i, new SKPoint(b.Left + Unit[i].X * b.Width, b.Top + Unit[i].Y * b.Height));
        }
    }

    // ---------- mouse ----------

    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        Focus();
        var view = e.GetPosition(this);
        var p = ToDoc(view);
        _start = _last = p;
        _changed = false;

        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space)))
        {
            _drag = Drag.Pan; _panStart = view; CaptureMouse(); return;
        }
        if (e.ChangedButton != MouseButton.Left) { if (_pen.Count > 0) FinishPen(false); return; }

        if (Tool == Tool.Pen) { PenDown(p, e.ClickCount); return; }

        if (Tool == Tool.Text)
        {
            var text = NewShape();
            text.Kind = ShapeKind.Text; text.Text = "Text";
            var layout = TextLayout.Layout(text);
            text.Height = Editor.Doc.Height / 6;
            text.Width = text.Height * layout.Width / layout.Height;
            text.X = p.X - text.Width / 2; text.Y = p.Y - text.Height / 2;
            text.Stroke = null;
            Editor.Add(text);
            Tool = Tool.Select;
            TextCreated?.Invoke(text);
            return;
        }

        if (Tool != Tool.Select)
        {
            _start = SnapPoint(p);
            _creating = NewShape();
            _creating.Kind = Tool switch
            {
                Tool.Rounded => ShapeKind.Rectangle, Tool.Ellipse => ShapeKind.Ellipse, Tool.Line => ShapeKind.Line,
                Tool.Triangle => ShapeKind.Triangle, Tool.Polygon => ShapeKind.Polygon, Tool.Star => ShapeKind.Star,
                Tool.Heart => ShapeKind.Heart, _ => ShapeKind.Rectangle
            };
            if (Tool == Tool.Star) _creating.Sides = 5;
            if (Tool == Tool.Line) { _creating.Fill = null; _creating.Stroke ??= "#111827"; }
            _creating.X = _start.X; _creating.Y = _start.Y;
            _drag = Drag.Create; CaptureMouse(); return;
        }

        float tolerance = 7 / Zoom;
        foreach (var (index, hp) in Handles())
            if (SKPoint.Distance(hp, p) <= tolerance)
            {
                _handle = index;
                _drag = index == 8 ? Drag.Rotate : Drag.Resize;
                BeginTransform(); CaptureMouse(); return;
            }

        bool add = (Keyboard.Modifiers & (ModifierKeys.Shift | ModifierKeys.Control)) != 0;
        var hit = Editor.Doc.Shapes.LastOrDefault(s => Geometry.HitTest(s, p, 4 / Zoom));
        if (hit == null)
        {
            if (!add) Editor.Select();
            _drag = Drag.Marquee; CaptureMouse(); return;
        }
        if (add) Editor.Toggle(hit);
        else if (!Editor.IsSelected(hit)) Editor.Select(hit);
        if (e.ClickCount == 2 && hit.Kind == ShapeKind.Text) { TextCreated?.Invoke(hit); return; }
        if (Editor.IsSelected(hit)) { _drag = Drag.Move; BeginTransform(); CaptureMouse(); }
    }

    private void BeginTransform()
    {
        Editor.Checkpoint();
        _before = Editor.Selected.Select(s => s.Clone()).ToList();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var view = e.GetPosition(this);
        var p = ToDoc(view);
        var shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        switch (_drag)
        {
            case Drag.None:
                if (_pen.Count > 0) { _last = p; InvalidateVisual(); }
                return;
            case Drag.Pan:
                _origin.X += (float)(view.X - _panStart.X); _origin.Y += (float)(view.Y - _panStart.Y);
                _panStart = view; break;
            case Drag.Create: UpdateCreate(SnapPoint(p), shift); break;
            case Drag.Marquee: _last = p; break;
            case Drag.Move: Move(p, shift); break;
            case Drag.Resize: Resize(p, shift); break;
            case Drag.Rotate: Rotate(p, shift); break;
            case Drag.PenHandle:
                _pen[^1] = _pen[^1] with { Handle = p - _pen[^1].P }; _last = p; break;
        }
        InvalidateVisual();
    }

    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        var drag = _drag;
        _drag = Drag.None;
        _guideX = _guideY = null;
        ReleaseMouseCapture();
        if (drag == Drag.Create && _creating is { } s)
        {
            _creating = null;
            if (s.Width < 2 / Zoom && s.Height < 2 / Zoom)
            {   // a plain click makes a default-sized shape
                s.Width = Editor.Doc.Width / 4; s.Height = s.Kind == ShapeKind.Line ? 0 : Editor.Doc.Height / 4;
                s.X = _start.X - s.Width / 2; s.Y = _start.Y - s.Height / 2;
            }
            Editor.Add(s);
            Tool = Tool.Select;
        }
        else if (drag == Drag.Marquee)
        {
            var r = new SKRect(_start.X, _start.Y, _last.X, _last.Y).Standardized;
            if (r.Width > 1 / Zoom || r.Height > 1 / Zoom)
                Editor.Select(Editor.Doc.Shapes.Where(x => r.IntersectsWith(Geometry.Bounds(x))).ToArray());
        }
        else if (drag is Drag.Move or Drag.Resize or Drag.Rotate)
        {
            if (_changed) { Editor.NotifyChanged(); Edited?.Invoke(); } else Editor.DiscardCheckpoint();
        }
        InvalidateVisual();
    }

    // Another window can steal the mouse mid-drag; don't leave the drag half-finished.
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_drag == Drag.None) return;
        if (_changed && _drag is Drag.Move or Drag.Resize or Drag.Rotate) { Editor.NotifyChanged(); Edited?.Invoke(); }
        _drag = Drag.None; _creating = null; _guideX = _guideY = null;
        InvalidateVisual();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e) => ZoomBy(e.Delta > 0 ? 1.15f : 1 / 1.15f, e.GetPosition(this));

    private void UpdateCreate(SKPoint p, bool shift)
    {
        var s = _creating!;
        float dx = p.X - _start.X, dy = p.Y - _start.Y;
        if (shift)
        {
            if (s.Kind == ShapeKind.Line) { if (Math.Abs(dx) > Math.Abs(dy) * 2) dy = 0; else if (Math.Abs(dy) > Math.Abs(dx) * 2) dx = 0; else dy = Math.Sign(dy) * Math.Abs(dx); }
            else { float side = Math.Max(Math.Abs(dx), Math.Abs(dy)); dx = side * (dx < 0 ? -1 : 1); dy = side * (dy < 0 ? -1 : 1); }
        }
        s.Width = Math.Abs(dx); s.Height = Math.Abs(dy);
        s.X = Math.Min(_start.X, _start.X + dx); s.Y = Math.Min(_start.Y, _start.Y + dy);
        if (s.Kind == ShapeKind.Line) { s.FlipX = dx < 0; s.FlipY = dy < 0; }
        if (Tool == Tool.Rounded) s.CornerRadius = Math.Min(s.Width, s.Height) * .2f;
    }

    private SKPoint SnapPoint(SKPoint p) => Snap && ShowGrid
        ? new SKPoint(MathF.Round(p.X / GridStep) * GridStep, MathF.Round(p.Y / GridStep) * GridStep) : p;

    private void Move(SKPoint p, bool shift)
    {
        float dx = p.X - _start.X, dy = p.Y - _start.Y;
        if (shift) { if (Math.Abs(dx) > Math.Abs(dy)) dy = 0; else dx = 0; }
        if (!_changed && Math.Abs(dx) * Zoom < 3 && Math.Abs(dy) * Zoom < 3) return;
        _guideX = _guideY = null;
        if (Snap)
        {
            var b = SelectionBounds(_before);
            var others = Editor.Doc.Shapes.Where(s => !Editor.IsSelected(s)).Select(Geometry.Bounds).ToList();
            others.Add(SKRect.Create(Editor.Doc.Width, Editor.Doc.Height));
            (dx, _guideX) = SnapAxis(dx, new[] { b.Left, b.MidX, b.Right }, others.SelectMany(o => new[] { o.Left, o.MidX, o.Right }));
            (dy, _guideY) = SnapAxis(dy, new[] { b.Top, b.MidY, b.Bottom }, others.SelectMany(o => new[] { o.Top, o.MidY, o.Bottom }));
            if (ShowGrid)
            {
                if (_guideX == null) dx = MathF.Round((b.Left + dx) / GridStep) * GridStep - b.Left;
                if (_guideY == null) dy = MathF.Round((b.Top + dy) / GridStep) * GridStep - b.Top;
            }
        }
        var sel = Editor.Selected;
        for (int i = 0; i < sel.Count; i++) { sel[i].X = _before[i].X + dx; sel[i].Y = _before[i].Y + dy; }
        _changed = true;
    }

    private (float, float?) SnapAxis(float delta, float[] mine, IEnumerable<float> targets)
    {
        float best = 6 / Zoom, result = delta;
        float? guide = null;
        foreach (var t in targets)
            foreach (var m in mine)
                if (Math.Abs(t - (m + delta)) < best) { best = Math.Abs(t - (m + delta)); result = t - m; guide = t; }
        return (result, guide);
    }

    private void Rotate(SKPoint p, bool shift)
    {
        var s = Editor.Selected[0];
        float angle = (float)(Math.Atan2(p.Y - s.CenterY, p.X - s.CenterX) * 180 / Math.PI) + (s.FlipY ? -90 : 90);
        if (shift) angle = MathF.Round(angle / 15) * 15;
        s.Rotation = (angle % 360 + 360) % 360;
        _changed = true;
    }

    private void Resize(SKPoint p, bool shift)
    {
        _changed = true;
        p = SnapPoint(p);
        var sel = Editor.Selected;
        var (ux, uy) = Unit[_handle];
        if (sel.Count > 1)
        {   // scale the whole selection evenly about the opposite corner
            var b = SelectionBounds(_before);
            var anchor = new SKPoint(b.Left + (1 - ux) * b.Width, b.Top + (1 - uy) * b.Height);
            var grabbed = new SKPoint(b.Left + ux * b.Width, b.Top + uy * b.Height);
            float k = Math.Max(.02f, SKPoint.Distance(p, anchor) / Math.Max(1, SKPoint.Distance(grabbed, anchor)));
            for (int i = 0; i < sel.Count; i++) Editor.Scale(sel[i], _before[i], anchor, k);
            return;
        }

        var s = sel[0];
        var o = _before[0];
        var local = LocalPoint(o, p);
        // Work in the box's own axes: the anchor (opposite handle) stays put.
        float ax = (1 - ux) * o.Width, ay = (1 - uy) * o.Height;
        float w = ux == .5f ? o.Width : (local.X - ax) * (ux == 1 ? 1 : -1);
        float h = uy == .5f ? o.Height : (local.Y - ay) * (uy == 1 ? 1 : -1);
        w = Math.Max(s.Kind == ShapeKind.Line ? 0 : 1, w);
        h = Math.Max(s.Kind == ShapeKind.Line ? 0 : 1, h);
        bool corner = ux != .5f && uy != .5f;
        bool keepByDefault = s.Kind is ShapeKind.Text or ShapeKind.Image or ShapeKind.Svg;
        if (corner && (shift != keepByDefault) && o.Width > 0 && o.Height > 0)
        {
            float k = Math.Max(w / o.Width, h / o.Height);
            w = o.Width * k; h = o.Height * k;
        }

        // New centre relative to the old one, along the box axes, then rotated into the document.
        float cx = ux == .5f ? 0 : (ux == 1 ? 1 : -1) * (w - o.Width) / 2;
        float cy = uy == .5f ? 0 : (uy == 1 ? 1 : -1) * (h - o.Height) / 2;
        var turn = SKMatrix.CreateRotationDegrees(o.Rotation);
        var shift2 = turn.MapPoint(cx * (o.FlipX ? -1 : 1), cy * (o.FlipY ? -1 : 1));
        s.Width = w; s.Height = h;
        s.X = o.CenterX + shift2.X - w / 2;
        s.Y = o.CenterY + shift2.Y - h / 2;
        if (o.CornerRadius > 0 && o.Width > 0 && o.Height > 0) s.CornerRadius = o.CornerRadius * Math.Min(w / o.Width, h / o.Height);
    }

    // Inverse transform that also works for flat (zero height or width) lines.
    private static SKPoint LocalPoint(Shape o, SKPoint p)
    {
        var v = SKMatrix.CreateRotationDegrees(-o.Rotation).MapPoint(p.X - o.CenterX, p.Y - o.CenterY);
        return new SKPoint(v.X * (o.FlipX ? -1 : 1) + o.Width / 2, v.Y * (o.FlipY ? -1 : 1) + o.Height / 2);
    }

    // ---------- pen ----------

    private void PenDown(SKPoint p, int clicks)
    {
        p = SnapPoint(p);
        if (clicks == 2) { FinishPen(false); return; }
        if (_pen.Count > 2 && SKPoint.Distance(p, _pen[0].P) < 8 / Zoom) { FinishPen(true); return; }
        _pen.Add(new PenNode(p, SKPoint.Empty));
        _last = p;
        _drag = Drag.PenHandle;
        CaptureMouse();
        InvalidateVisual();
    }

    private SKPath PenPath(bool close, SKPoint? preview)
    {
        var path = new SKPath();
        path.MoveTo(_pen[0].P);
        void Segment(PenNode a, PenNode b) => path.CubicTo(a.P + a.Handle, b.P - b.Handle, b.P);
        for (int i = 1; i < _pen.Count; i++) Segment(_pen[i - 1], _pen[i]);
        if (close) { Segment(_pen[^1], _pen[0]); path.Close(); }
        else if (preview is { } q && _drag != Drag.PenHandle) Segment(_pen[^1], new PenNode(q, SKPoint.Empty));
        return path;
    }

    public void FinishPen(bool close)
    {
        if (_pen.Count >= 2)
        {
            using var path = PenPath(close, null);
            var style = NewShape();
            if (!close) { style.Fill = null; style.Stroke ??= "#111827"; }
            var shape = Geometry.FromPath(path, style);
            _pen.Clear();
            Editor.Add(shape);
            Tool = Tool.Select;
        }
        _pen.Clear();
        InvalidateVisual();
    }

    public void CancelPen() { _pen.Clear(); InvalidateVisual(); }
    public bool Drawing => _pen.Count > 0;
}
