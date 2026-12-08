using Avalonia.Controls;
using Avalonia.Media;
using Markdig;
using Markdig.Extensions.Mathematics;
using NUnit.Framework;
using RaTeX.Avalonia;

namespace LiveMarkdown.Avalonia.Tests;

[TestFixture]
[NonParallelizable]
public class MathRenderingTests
{
    [Test]
    public Task Update_MissingFallbackFont_ShowsSourceAndRecovers() =>
        HeadlessSession.Current.Dispatch(() =>
        {
            // Needs a backend with no font for CJK. This assembly renders through Skia with the system's fonts
            // so metrics match a shipping app, and a system that can fall back to a CJK face (macOS can fall
            // back to a face for any character) never reaches the missing-fallback path, so say so instead.
            Assume.That(
                FontManager.Current.TryMatchCharacter('中', FontStyle.Normal, FontWeight.Normal, FontStretch.Normal, null, null, out _),
                Is.False,
                "This platform resolves a fallback font for CJK, so the missing-fallback path cannot be reached here.");

            var node = new MathBlockNode();
            var presenter = (Panel)node.Control;
            var formula = presenter.Children.OfType<FormulaControl>().Single();
            var text = presenter.Children.OfType<MarkdownTextBlock>().Single();
            var pipeline = new MarkdownPipelineBuilder().UseExtendedMathematics().Build();

            void Update(string source)
            {
                var document = Markdown.Parse("$$\n" + source + "\n$$", pipeline);
                node.Update(new DocumentNode(new MarkdownRenderer()), (MathBlock)document[0],
                    new ObservableStringBuilderChangedEventArgs(0, int.MaxValue, 0, 0), CancellationToken.None);
            }

            Update(@"\text{中文}");
            Assert.That(formula.DisplayList, Is.Null);
            Assert.That(text.IsVisible, Is.True);
            Assert.That(text.Classes.Contains("Error"), Is.True);
            Assert.That(ToolTip.GetTip(text)?.ToString(), Does.Contain("fallback font"));

            Update("x+y");
            Assert.That(formula.IsVisible, Is.True);
            Assert.That(text.Classes.Contains("Error"), Is.False);
            Assert.That(ToolTip.GetTip(text), Is.Null);
            formula.DisplayList = null;
        }, CancellationToken.None);
}