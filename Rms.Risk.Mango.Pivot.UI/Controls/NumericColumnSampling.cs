using Rms.Risk.Mango.Pivot.Core;

namespace Rms.Risk.Mango.Pivot.UI.Controls;

internal static class NumericColumnSampling
{
    public static bool IsNumeric(IPivotedData source, int column)
    {
        var found = false;
        for (var row = 0; row < Math.Min(200, source.Count); row++)
        {
            var value = source.Get(column, row);
            if (value == null)
                continue;
            if (!MinMaxCache.IsNumeric(value))
                return false;
            found = true;
        }
        return found;
    }

    public static bool IsNumeric(IPivotedData source, string column) =>
        source.GetColumnPositions().TryGetValue(column, out var position) && IsNumeric(source, position);
}
