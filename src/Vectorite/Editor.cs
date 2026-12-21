using Vectorite.Core;
using SkiaSharp;

namespace Vectorite;

/// <summary>The open document, the selection and undo/redo.</summary>
public sealed class Editor
{
    private readonly List<Document> _undo = new(), _redo = new();
    private readonly HashSet<string> _selection = new();
    private string _saved = new Document().ToJson();

    public Document Doc { get; private set; } = new();
    public event Action? Changed, SelectionChanged;

    public List<Shape> Selected => Doc.Shapes.Where(s => _selection.Contains(s.Id)).ToList();
    public bool IsSelected(Shape s) => _selection.Contains(s.Id);
    public bool Dirty => Doc.ToJson() != _saved;
    public void MarkSaved() => _saved = Doc.ToJson();

    public void Load(Document doc, bool saved = true)
    {
        Doc = doc;
        _undo.Clear(); _redo.Clear(); _selection.Clear();
        _saved = saved ? doc.ToJson() : "";
        SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    public void Checkpoint()
    {
        _undo.Add(Doc.Clone());
        if (_undo.Count > 200) _undo.RemoveAt(0);
        _redo.Clear();
    }

    public void DiscardCheckpoint() { if (_undo.Count > 0) _undo.RemoveAt(_undo.Count - 1); }
    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>Makes an undoable change.</summary>
    public void Apply(Action change) { Checkpoint(); change(); Changed?.Invoke(); }

    public void Undo() => Step(_undo, _redo);
    public void Redo() => Step(_redo, _undo);

    private void Step(List<Document> from, List<Document> to)
    {
        if (from.Count == 0) return;
        to.Add(Doc.Clone());
        Doc = from[^1];
        from.RemoveAt(from.Count - 1);
        SelectionChanged?.Invoke(); Changed?.Invoke();
    }

    // Clicking one member of a group selects the whole group.
    private IEnumerable<string> WithGroup(Shape s) =>
        s.GroupId == null ? new[] { s.Id } : Doc.Shapes.Where(x => x.GroupId == s.GroupId).Select(x => x.Id);

    public void Select(params Shape[] shapes)
    {
        _selection.Clear();
        foreach (var s in shapes) _selection.UnionWith(WithGroup(s));
        SelectionChanged?.Invoke();
    }

    public void SelectOnly(Shape s) { _selection.Clear(); _selection.Add(s.Id); SelectionChanged?.Invoke(); }

    public void Toggle(Shape s)
    {
        if (_selection.Contains(s.Id)) _selection.ExceptWith(WithGroup(s));
        else _selection.UnionWith(WithGroup(s));
        SelectionChanged?.Invoke();
    }

    public void Add(params Shape[] shapes)
    {
        Apply(() => Doc.Shapes.AddRange(shapes));
        Select(shapes);
    }

    public void Delete()
    {
        if (_selection.Count == 0) return;
        Apply(() => Doc.Shapes.RemoveAll(IsSelected));
        Select();
    }

    public static List<Shape> Copies(IEnumerable<Shape> shapes, float offset)
    {
        var groups = new Dictionary<string, string>();
        return shapes.Select(s =>
        {
            var c = s.Clone();
            c.Id = Guid.NewGuid().ToString("N");
            c.X += offset; c.Y += offset;
            if (c.GroupId != null)
            {
                if (!groups.ContainsKey(c.GroupId)) groups[c.GroupId] = Guid.NewGuid().ToString("N");
                c.GroupId = groups[c.GroupId];
            }
            return c;
        }).ToList();
    }

    /// <summary>Sets <paramref name="s"/> to <paramref name="original"/> scaled by k about a point.</summary>
    public static void Scale(Shape s, Shape original, SKPoint anchor, float k)
    {
        s.Width = original.Width * k; s.Height = original.Height * k;
        s.X = anchor.X + (original.CenterX - anchor.X) * k - s.Width / 2;
        s.Y = anchor.Y + (original.CenterY - anchor.Y) * k - s.Height / 2;
        s.StrokeWidth = original.StrokeWidth * k;
        s.CornerRadius = original.CornerRadius * k;
    }

    public void Group(bool group)
    {
        var sel = Selected;
        if (sel.Count == 0) return;
        var id = group ? Guid.NewGuid().ToString("N") : null;
        Apply(() => sel.ForEach(s => s.GroupId = id));
        SelectionChanged?.Invoke();
    }

    /// <summary>to: 2 = front, 1 = forward, -1 = backward, -2 = back.</summary>
    public void Reorder(int to)
    {
        var sel = Selected;
        if (sel.Count == 0) return;
        Apply(() =>
        {
            var list = Doc.Shapes;
            if (Math.Abs(to) == 2)
            {
                list.RemoveAll(sel.Contains);
                list.InsertRange(to > 0 ? list.Count : 0, sel);
            }
            else if (to > 0)
                for (int i = list.Count - 2; i >= 0; i--) { if (sel.Contains(list[i]) && !sel.Contains(list[i + 1])) (list[i], list[i + 1]) = (list[i + 1], list[i]); }
            else
                for (int i = 1; i < list.Count; i++) { if (sel.Contains(list[i]) && !sel.Contains(list[i - 1])) (list[i], list[i - 1]) = (list[i - 1], list[i]); }
        });
    }

    /// <summary>Aligns to the canvas for one object (or group), otherwise to the selection.</summary>
    public void Align(string how)
    {
        var sel = Selected;
        if (sel.Count == 0) return;
        var units = sel.GroupBy(s => s.GroupId ?? s.Id).Select(g => (Items: g.ToList(),
            Box: g.Select(Geometry.Bounds).Aggregate((a, b) => { a.Union(b); return a; }))).ToList();
        var target = units.Count == 1 ? SKRect.Create(Doc.Width, Doc.Height)
            : units.Select(u => u.Box).Aggregate((a, b) => { a.Union(b); return a; });
        Apply(() =>
        {
            foreach (var (items, b) in units)
            {
                float dx = how switch { "Left" => target.Left - b.Left, "Centre" => target.MidX - b.MidX, "Right" => target.Right - b.Right, _ => 0 };
                float dy = how switch { "Top" => target.Top - b.Top, "Middle" => target.MidY - b.MidY, "Bottom" => target.Bottom - b.Bottom, _ => 0 };
                items.ForEach(s => { s.X += dx; s.Y += dy; });
            }
        });
    }

    public bool Combine(SKPathOp op)
    {
        var sel = Selected.Where(s => s.Kind is not (ShapeKind.Image or ShapeKind.Svg or ShapeKind.Line)).ToList();
        var result = Geometry.Combine(sel, op);
        if (result == null) return false;
        result.GroupId = null;
        Apply(() =>
        {
            int at = Doc.Shapes.IndexOf(sel[0]);
            Doc.Shapes.Insert(at, result);
            Doc.Shapes.RemoveAll(sel.Contains);
        });
        Select(result);
        return true;
    }

    /// <summary>Resizes the canvas, optionally scaling the artwork to fit the new size.</summary>
    public void SetCanvas(float width, float height, bool scale)
    {
        Apply(() =>
        {
            if (scale)
            {
                float k = Math.Min(width / Doc.Width, height / Doc.Height);
                float ox = (width - Doc.Width * k) / 2, oy = (height - Doc.Height * k) / 2;
                foreach (var s in Doc.Shapes)
                {
                    Scale(s, s.Clone(), SKPoint.Empty, k);
                    s.X += ox; s.Y += oy;
                }
            }
            Doc.Width = width; Doc.Height = height;
        });
    }
}
