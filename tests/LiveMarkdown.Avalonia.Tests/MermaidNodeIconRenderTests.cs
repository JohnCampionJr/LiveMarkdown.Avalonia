using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

/// <summary>
/// <see cref="MermaidPresenter.NodeIcons"/> as drawn: rendered through Skia on the shared headless session, which a
/// <see cref="Geometry"/> and a render target both need.
/// </summary>
[TestFixture]
public class MermaidNodeIconRenderTests
{
    private static Task OnSession(Action body) => HeadlessSession.Current.Dispatch(body, CancellationToken.None);

    // A filled square in pure red: easy to find in a rendered frame, and nothing else in a diagram is that color.
    private static MermaidNodeIcon RedSquare() => new(Geometry.Parse("M0,0 L10,0 L10,10 L0,10 Z"), Brushes.Red, new Rect(0, 0, 10, 10));

    [Test]
    public Task NodeIcons_DrawsTheIconOnTheLeftOfItsOwnBox() => OnSession(() =>
    {
        var icon = RedSquare();
        var presenter = new MermaidPresenter
        {
            Text = "graph LR\n    a[First] --> b[Second]",
            NodeIcons = id => id == "a" ? icon : null,
            NodeFill = Brushes.White,
            Foreground = Brushes.Black,
            NodeLabelFontSize = 14,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top,
        };
        // Rendered from inside a shown window, as the other raster tests do: a control that was never attached
        // to a visual tree is not drawn into a RenderTargetBitmap.
        var window = new global::Avalonia.Controls.Window { Width = 800, Height = 400, Content = presenter };
        window.Show();
        try
        {
            window.UpdateLayout();
            var size = new PixelSize((int)Math.Ceiling(presenter.Bounds.Width), (int)Math.Ceiling(presenter.Bounds.Height));
            using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96));
            bitmap.Render(presenter);
            var pixels = new byte[size.Width * size.Height * 4];
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { bitmap.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), pixels.Length, size.Width * 4); }
            finally { handle.Free(); }

            // Every strongly red pixel, as (x, y), and how many are dark (the labels' black text). Red's byte comes
            // first or third depending on the target's pixel format (RGBA here on macOS, BGRA elsewhere).
            var r = bitmap.Format == PixelFormats.Rgba8888 ? 0 : 2;
            var red = new List<(int X, int Y)>();
            var dark = 0;
            for (var y = 0; y < size.Height; y++)
            for (var x = 0; x < size.Width; x++)
            {
                var i = (y * size.Width + x) * 4;
                if (pixels[i + r] > 200 && pixels[i + 1] < 60 && pixels[i + 2 - r] < 60) red.Add((x, y));
                else if (pixels[i + 3] > 200 && pixels[i] < 60 && pixels[i + 1] < 60 && pixels[i + 2] < 60) dark++;
            }

            var a = presenter.NodeBounds("a")!.Value;
            Assert.Multiple(() =>
            {
                Assert.That(presenter.PreparedGraph!.Nodes.Single(n => n.Node.Id == "a").HasIconRoom, Is.True, "laid out with icon room");
                Assert.That(dark, Is.GreaterThan(50), "the labels were drawn at all");
                Assert.That(red.Count, Is.GreaterThan(100), "a ~15px square of icon");
                Assert.That(red.All(p => p.X >= a.Left && p.X < a.Left + a.Width / 2 && p.Y >= a.Top && p.Y < a.Bottom), Is.True,
                    "all of it in the left half of its own box, none on the other node");
            });
        }
        finally
        {
            window.Close();
        }
    });
}
