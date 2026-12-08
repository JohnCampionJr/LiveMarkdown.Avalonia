using Avalonia;
using Avalonia.Media;

namespace LiveMarkdown.Avalonia;

/// <summary>
/// An icon a host asks <see cref="MermaidPresenter"/> to draw on the left of a flowchart or state-diagram node's
/// label, through <see cref="MermaidPresenter.NodeIcons"/>.
/// </summary>
/// <param name="Geometry">The icon's shape, filled with <paramref name="Brush"/>.</param>
/// <param name="Brush">The fill; null uses the presenter's <see cref="MermaidPresenter.Foreground"/>.</param>
/// <param name="ViewBox">The area of <paramref name="Geometry"/> that maps onto the drawn icon square, as an icon
/// set's view box does. Null uses the geometry's own bounds, which crops the icon's built-in margin.</param>
public sealed record MermaidNodeIcon(Geometry Geometry, IBrush? Brush = null, Rect? ViewBox = null);
