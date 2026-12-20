using System.Globalization;

namespace SpireSelect;

internal static class TextFit
{
    // The common case needs a single measurement. Pass the font separately so drawing does not allocate a closure.
    public static (string Text, int Size) Line<T>(string text, float width, int size, T font, Func<T, string, int, float> measure)
    {
        if (!(width > 0) || size <= 0 || string.IsNullOrWhiteSpace(text)) return ("", 0);
        if (measure(font, text, size) <= width) return (text, size);

        int low = Math.Min(11, size), high = size - 1;
        if (low <= high && measure(font, text, low) <= width)
        {
            while (low < high)
            {
                int mid = low + (high - low + 1) / 2;
                if (measure(font, text, mid) <= width) low = mid;
                else high = mid - 1;
            }
            return (text, low);
        }

        // Only abbreviate after exhausting the available sizes. Keep emoji and combining marks intact.
        const string ellipsis = "…";
        if (measure(font, ellipsis, low) > width) return ("", 0);
        int[] offsets = StringInfo.ParseCombiningCharacters(text);
        int start = 0, end = offsets.Length - 1;
        string best = ellipsis;
        while (start < end)
        {
            int mid = start + (end - start + 1) / 2;
            string candidate = string.Concat(text.AsSpan(0, offsets[mid]), ellipsis);
            if (measure(font, candidate, low) <= width) { best = candidate; start = mid; }
            else end = mid - 1;
        }
        return (best, low);
    }
}
