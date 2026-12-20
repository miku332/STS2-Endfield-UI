using System.Text.RegularExpressions;
using Godot;

namespace SpireSelect.Maps;

internal static class MapHistoryLayout
{
    // Read the displayed snapshot, including a legitimate zero balance. Blitz omits the gold field.
    public static (string Hp, string Max, string Gold) Stats(string text)
    {
        var match = Regex.Match(text.Trim(), @"^(-?\d+)\s*/\s*(\d+)\s*(?:生命|HP)(?:\s+([\d,]+)\s*(?:金币|Gold))?$");
        return (match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value);
    }

    public static (string Kind, string Name) Room(string text)
    {
        int split = text.IndexOfAny([':', '：']);
        return split > 0 && split < text.Length - 1
            ? (text[..split].Trim(), text[(split + 1)..].Trim()) : ("", text);
    }

    public static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Keep all non-combat choices in source order. In a combat summary put turns before damage and healing.
    public static string[] Actions(string text)
    {
        var rows = Lines(text);
        int turn = Array.FindIndex(rows, row => Regex.IsMatch(row, @"^\d+\s*(回合|Turns?)$"));
        if (turn > 0) return [rows[turn], .. rows[..turn], .. rows[(turn + 1)..]];
        return rows;
    }

    public static Rect2 Place(Rect2 node, Vector2 viewport, Vector2 panel, bool blitz)
    {
        const float gap = 14;
        float top = blitz ? Math.Max(12, node.End.Y + 16) : 12;
        float left = node.Position.X - gap, right = viewport.X - node.End.X - gap;
        bool onLeft = left >= panel.X + 12 && node.GetCenter().X <= viewport.X / 2 ||
            right < panel.X + 12 && left > right;
        float width = blitz ? viewport.X - 24 : Math.Max(left, right) - 12;
        float scale = Math.Min(1, Math.Min(width / panel.X, (viewport.Y - top - 12) / panel.Y));
        if (scale <= 0) throw new InvalidOperationException("Map history has no available space");
        var size = panel * scale;
        float x = blitz ? node.GetCenter().X - size.X / 2 : onLeft ? left - size.X : node.End.X + gap;
        float y = blitz ? top : node.GetCenter().Y - Math.Max(size.Y / 2, size.Y - 98);
        // At an exact fit, multiplying the scale back can leave the upper bound a fraction below the inset.
        return new(new Vector2(Mathf.Clamp(x, 12, Math.Max(12, viewport.X - size.X - 12)),
            Mathf.Clamp(y, top, Math.Max(top, viewport.Y - size.Y - 12))), size);
    }
}
