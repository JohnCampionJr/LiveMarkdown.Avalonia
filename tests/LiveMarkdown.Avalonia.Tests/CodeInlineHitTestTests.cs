using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using NUnit.Framework;

namespace LiveMarkdown.Avalonia.Tests;

/// <summary>
/// <c>CodeInlineAt</c> / <c>CodeInlineRects</c> — the fork's answer to "a chip is a Run now, so how does a host
/// make it clickable?". Both are pure functions of the block's text layout, so they are exercised against a
/// laid-out block rather than through synthesized input.
/// </summary>
[TestFixture]
[NonParallelizable]
public class CodeInlineHitTestTests
{
    private HeadlessUnitTestSession session = null!;

    [OneTimeSetUp]
    public void StartSession() => session = HeadlessSession.Current;

    [OneTimeTearDown]
    public void StopSession()
    {
        // Shared for the whole assembly — see HeadlessSession. Deliberately not disposed.
    }

    [Test]
    public async Task TwoChipsWithTheSameTextAreDrawnInTheirOwnPlaces()
    {
        // Chips are shaped once per (text, typography) and the shaped form is reused, because what
        // changes between measures is only where a chip SITS. Two chips reading the same thing share
        // that form, so this is the test that its position did not come along with it.
        var result = await session.Dispatch(
            () =>
            {
                var first = new CodeInline { Text = "same", Background = Brushes.Gainsboro };
                var second = new CodeInline { Text = "same", Background = Brushes.Gainsboro };
                var block = new MarkdownTextBlock { FontSize = 16, FontFamily = FontFamily.Default };
                block.Inlines!.Add(new Run("start "));
                block.Inlines!.Add(first);
                block.Inlines!.Add(new Run(" middle "));
                block.Inlines!.Add(second);
                block.Inlines!.Add(new Run(" end"));

                var window = new Window { Width = 600, Height = 300, Content = block };
                try
                {
                    window.Show();

                    var firstRects = block.GetCodeInlineRects(first);
                    var secondRects = block.GetCodeInlineRects(second);
                    return (
                        First: firstRects.Count > 0 ? firstRects[0] : default,
                        Second: secondRects.Count > 0 ? secondRects[0] : default,
                        FirstHit: block.GetCodeInlineAt(firstRects[0].Center) == first,
                        SecondHit: block.GetCodeInlineAt(secondRects[0].Center) == second);
                }
                finally
                {
                    window.Close();
                }
            },
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.First.Width, Is.GreaterThan(0), "the first chip was laid out");
            Assert.That(result.Second.Width, Is.GreaterThan(0), "and so was the second");
            Assert.That(result.Second.X, Is.GreaterThan(result.First.X), "the second sits after the first, not on top of it");
            Assert.That(result.First.Width, Is.EqualTo(result.Second.Width).Within(0.01), "same text, same width");
            Assert.That(result.FirstHit, Is.True, "a point on the first chip finds the first");
            Assert.That(result.SecondHit, Is.True, "and a point on the second finds the second");
        });
    }

    // A host's hover cue (an underline on the chip or link under the pointer) is a property change on an
    // inline, and Avalonia drops the block's text layout the moment one happens. The next hit test can arrive
    // before layout runs again -- the same pointer event's bubble pass, or the renderer and the block each
    // testing one press -- and has to find the same thing, or the hover clears the cue it has just set.

    private static (MarkdownTextBlock Block, Window Window) Laidout(Inline inline)
    {
        var block = new MarkdownTextBlock { Background = Brushes.Transparent, FontSize = 16 };
        block.Inlines!.Add(new Run("lead in "));
        block.Inlines!.Add(inline);
        block.Inlines!.Add(new Run(" gap "));
        var window = new Window { Width = 600, Height = 200, Content = block };
        window.Show();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return (block, window);
    }

    [Test]
    public Task A_Chip_Is_Found_Between_A_Property_Change_And_The_Next_Layout() => session.Dispatch(() =>
    {
        foreach (var styled in new[] { false, true })
        {
            var chip = styled
                ? new CodeInline { Text = "https://example.com", Background = Brushes.Gainsboro, Padding = new Thickness(4, 0), CornerRadius = new CornerRadius(4) }
                : new CodeInline { Text = "https://example.com" };
            var (block, window) = Laidout(chip);
            try
            {
                var at = block.GetCodeInlineRects(chip)[0].Center;

                // On, off and on again: a cue is set and cleared as the pointer comes and goes.
                foreach (var decorations in new[] { TextDecorations.Underline, null, TextDecorations.Underline })
                {
                    chip.TextDecorations = decorations;
                    Assert.That(block.GetCodeInlineRects(chip), Is.Not.Empty, $"styled={styled}: rects before layout runs again");
                    Assert.That(block.GetCodeInlineAt(at), Is.SameAs(chip), $"styled={styled}: the point still finds the chip before layout");

                    window.UpdateLayout();
                    Dispatcher.UIThread.RunJobs();
                    Assert.That(block.GetCodeInlineAt(block.GetCodeInlineRects(chip)[0].Center), Is.SameAs(chip), $"styled={styled}: and after it");
                }
            }
            finally
            {
                window.Close();
            }
        }
    }, CancellationToken.None);

    [Test]
    public Task A_Link_Is_Found_Between_A_Property_Change_And_The_Next_Layout() => session.Dispatch(() =>
    {
        var link = new Link { HRef = new Uri("https://example.com") };
        link.Inlines.Add(new Run("a linked note"));
        var (block, window) = Laidout(link);
        try
        {
            var at = block.GetInlineGeometry(link)!.Rects[0].Center;
            foreach (var decorations in new[] { TextDecorations.Underline, null, TextDecorations.Underline })
            {
                link.TextDecorations = decorations;
                Assert.That(block.GetLinkAt(at), Is.SameAs(link), "the point still finds the link before layout runs again");
                Assert.That(block.GetInlineAt(at), Is.Not.Null, "and the inline under it");
                Assert.That(block.GetInlineGeometry(link)?.Rects, Is.Not.Null.And.Not.Empty, "and the link has geometry");

                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.That(block.GetLinkAt(at), Is.SameAs(link), "and after it");
            }
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Test]
    public Task A_Hover_Cue_Survives_The_Move_That_Set_It() => session.Dispatch(() =>
    {
        // The host's shape exactly: one handler on tunnel AND bubble, so a move runs it twice, and the first
        // run's underline drops the layout the second run hit-tests against.
        var chip = new CodeInline { Text = "https://example.com" };
        var (block, window) = Laidout(chip);
        try
        {
            CodeInline? hovered = null;
            block.AddHandler(InputElement.PointerMovedEvent, (_, e) =>
            {
                var hit = block.GetCodeInlineAt(e.GetPosition(block));
                if (ReferenceEquals(hit, hovered)) return;
                if (hovered is not null) hovered.TextDecorations = null;
                hovered = hit;
                if (hit is not null) hit.TextDecorations = TextDecorations.Underline;
            }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);

            var at = block.TranslatePoint(block.GetCodeInlineRects(chip)[0].Center, window)!.Value;
            window.MouseMove(at);
            Assert.That(chip.TextDecorations, Is.Not.Null.And.Not.Empty, "the chip under the pointer keeps its cue through the move");
            window.UpdateLayout();
            window.MouseMove(new Point(at.X + 1, at.Y));
            Assert.That(chip.TextDecorations, Is.Not.Null.And.Not.Empty, "and through the next move along it");
        }
        finally
        {
            window.Close();
        }
    }, CancellationToken.None);

    [Test]
    public Task Before_Its_First_Layout_A_Block_Builds_No_Layout_To_Hit_Test() => session.Dispatch(() =>
    {
        var chip = new CodeInline { Text = "chip" };
        var block = new MarkdownTextBlock();
        block.Inlines!.Add(chip);
        Assert.That(block.GetCodeInlineRects(chip), Is.Empty);
        Assert.That(block.GetCodeInlineAt(new Point(5, 5)), Is.Null);
        Assert.That(block.IsMeasureValid, Is.False, "nothing was measured to answer");
    }, CancellationToken.None);

    /// <summary>A laid-out block: "before " + `chip` + " after".</summary>
    private static (MarkdownTextBlock Block, CodeInline Chip, Window Window) Build(
        string before = "before ", string chipText = "chip", string after = " after", double width = 600)
    {
        var chip = new CodeInline { Text = chipText, Background = Brushes.Gainsboro };
        var block = new MarkdownTextBlock { FontSize = 16, FontFamily = FontFamily.Default };
        block.Inlines!.Add(new Run(before));
        block.Inlines!.Add(chip);
        block.Inlines!.Add(new Run(after));

        var window = new Window { Width = width, Height = 300, Content = block };
        window.Show();   // headless Show() runs the initial layout pass, which is what builds TextLayout
        return (block, chip, window);
    }

    /// <summary>The centre of the chip's own painted rect — the point a user would actually be over.</summary>
    private static Point CentreOf(MarkdownTextBlock block, CodeInline chip)
    {
        var rects = block.GetCodeInlineRects(chip);
        Assert.That(rects, Is.Not.Empty, "the chip must have been laid out for this test to mean anything");
        return rects[0].Center;
    }

    [Test]
    public void A_Point_On_The_Chip_Finds_It() => session.Dispatch(() =>
    {
        var (block, chip, _) = Build();

        Assert.That(block.GetCodeInlineAt(CentreOf(block, chip)), Is.SameAs(chip));
    }, CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void A_Point_On_The_PROSE_Finds_Nothing() => session.Dispatch(() =>
    {
        var (block, chip, _) = Build();
        var chipRect = block.GetCodeInlineRects(chip)[0];

        // Just left of the chip is the leading "before " run.
        var inProse = new Point(Math.Max(1, chipRect.X - 6), chipRect.Center.Y);

        Assert.That(block.GetCodeInlineAt(inProse), Is.Null,
            "prose beside a chip must not report the chip, or the whole line becomes clickable");
    }, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>
    /// The reason <c>CodeInlineAt</c> insists the hit is INSIDE the text: Avalonia snaps a point past the end of
    /// a line back onto the last character, so a line ENDING in a chip would otherwise claim the entire empty
    /// remainder of that line.
    /// </summary>
    [Test]
    public void Empty_Space_Past_A_Trailing_Chip_Finds_Nothing() => session.Dispatch(() =>
    {
        var (block, chip, _) = Build(before: "x ", chipText: "tail", after: "");
        var chipRect = block.GetCodeInlineRects(chip)[0];

        var pastTheEnd = new Point(chipRect.Right + 200, chipRect.Center.Y);

        Assert.That(block.GetCodeInlineAt(pastTheEnd), Is.Null);
    }, CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void A_Point_Below_The_Text_Finds_Nothing() => session.Dispatch(() =>
    {
        var (block, chip, _) = Build();

        Assert.That(block.GetCodeInlineAt(new Point(CentreOf(block, chip).X, 250)), Is.Null);
    }, CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void The_Right_Chip_Is_Found_When_There_Are_Several() => session.Dispatch(() =>
    {
        var first = new CodeInline { Text = "alpha" };
        var second = new CodeInline { Text = "omega" };
        var block = new MarkdownTextBlock { FontSize = 16, FontFamily = FontFamily.Default };
        block.Inlines!.Add(new Run("a "));
        block.Inlines!.Add(first);
        block.Inlines!.Add(new Run(" b "));
        block.Inlines!.Add(second);
        var window = new Window { Width = 600, Height = 300, Content = block };
        window.Show();   // headless Show() runs the initial layout pass, which is what builds TextLayout

        Assert.That(block.GetCodeInlineAt(block.GetCodeInlineRects(first)[0].Center), Is.SameAs(first));
        Assert.That(block.GetCodeInlineAt(block.GetCodeInlineRects(second)[0].Center), Is.SameAs(second));
    }, CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void Rects_Follow_The_Chip_Along_The_Line() => session.Dispatch(() =>
    {
        var (shortBlock, shortChip, _) = Build(before: "a ");
        var (longBlock, longChip, _) = Build(before: "a much much longer preamble than that one ");

        var near = shortBlock.GetCodeInlineRects(shortChip)[0];
        var far = longBlock.GetCodeInlineRects(longChip)[0];

        Assert.That(far.X, Is.GreaterThan(near.X),
            "the rect must track where the chip actually sits — a caller positions an affordance off it");
        Assert.That(near.Width, Is.GreaterThan(0));
        Assert.That(near.Height, Is.GreaterThan(0));
    }, CancellationToken.None).GetAwaiter().GetResult();

    [Test]
    public void A_Chip_From_Another_Block_Has_No_Rects() => session.Dispatch(() =>
    {
        var (block, _, _) = Build();
        var stranger = new CodeInline { Text = "elsewhere" };

        Assert.That(block.GetCodeInlineRects(stranger), Is.Empty);
    }, CancellationToken.None).GetAwaiter().GetResult();

    /// <summary>A chip that wraps reports one rect per line, so a caller can attach to the last fragment rather
    /// than to a union that would span the gutter between lines.</summary>
    [Test]
    public void A_Wrapped_Chip_Reports_A_Rect_Per_Line() => session.Dispatch(() =>
    {
        var (block, chip, _) = Build(
            before: "prefix ",
            chipText: "a-very-long-chip-that-has-to-wrap-because-the-block-is-narrow",
            after: " suffix",
            width: 120);

        var rects = block.GetCodeInlineRects(chip);

        Assert.That(rects, Is.Not.Empty);
        if (rects.Count > 1)
        {
            Assert.That(rects[^1].Y, Is.GreaterThan(rects[0].Y), "later fragments sit on later lines");
        }
    }, CancellationToken.None).GetAwaiter().GetResult();
}
