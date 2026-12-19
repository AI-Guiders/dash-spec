using System.Globalization;

namespace DashSpec.Execution.Runtime;

/// <summary>
/// The viewer's fixed frame for a diagram (dash/presentation/slot-fill-and-fixed-frame): width and height in cells.
/// A side that is not set stays as the diagram has it. What does not fit the frame scrolls.
/// </summary>
public readonly record struct VizFrame(int? Columns, int? Rows)
{
    /// <summary>A positive number is a side of the frame; missing or zero leaves that side free. No side set: no frame.</summary>
    public static VizFrame? From(string? width, string? height)
    {
        var w = Cells(width);
        var h = Cells(height);
        return w is null && h is null ? null : new VizFrame(w, h);
    }

    private static int? Cells(string? raw) =>
        int.TryParse(raw?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;

    public static string Style(VizFrame frame, int cellPx) =>
        (frame.Columns is { } w ? $"width:{w * cellPx}px;max-width:100%;" : string.Empty)
        + (frame.Rows is { } h ? $"height:{h * cellPx}px;" : string.Empty)
        + "overflow:auto;";
}
