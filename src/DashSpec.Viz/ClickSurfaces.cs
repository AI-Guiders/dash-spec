using DashSpec.Modeling.Core;

namespace DashSpec.Viz;

/// <summary>
/// The surfaces a renderer names when it reports a click (presentation/card-click): the diagram as a whole, or one of
/// its elements by the renderer's word. A reaction written for a surface is matched by the same type.
/// </summary>
public static class ClickSurfaces
{
    /// <summary>A click on the diagram as a whole.</summary>
    public static ClickSurface Diagram => ClickSurface.Diagram;

    /// <summary>A click on an element of the diagram — a renderer's word (<c>cell</c>, <c>row</c>, <c>point</c>…).</summary>
    public static ClickSurface Element(string word) => ClickSurfaceModule.element(word);
}
