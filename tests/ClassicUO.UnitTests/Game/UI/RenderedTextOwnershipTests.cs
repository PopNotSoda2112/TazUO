#nullable enable
using ClassicUO.Game;
using ClassicUO.Game.UI.Controls;
using ClassicUO.UnitTests.Fixtures;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

/// <summary>
/// A released text must never affect text that another control created later
/// </summary>
[Collection(MainThreadCollection.Name)]
public class RenderedTextOwnershipTests
{
    private readonly MainThreadFixture _mainThread;

    public RenderedTextOwnershipTests(MainThreadFixture mainThread) => _mainThread = mainThread;

    [Fact]
    public void Destroying_a_text_twice_leaves_newer_text_alone()
    {
        var released = RenderedText.Create("Old window");
        released.Destroy();

        var journal = RenderedText.Create("Journal");
        released.Destroy();

        Assert.False(journal.IsDestroyed);
        Assert.Equal("Journal", journal.Text);
    }

    [Fact]
    public void Disposing_a_label_twice_leaves_newer_text_alone() => _mainThread.Invoke(() =>
    {
        var closed = new Label("Old window", true, 0);
        closed.Dispose();
        Assert.True(closed.IsDisposed);

        var journal = RenderedText.Create("Journal");
        closed.Dispose();

        Assert.False(journal.IsDestroyed);
    });

    [Fact]
    public void Two_texts_never_share_an_object_after_a_double_destroy()
    {
        var released = RenderedText.Create("Old window");
        released.Destroy();
        var journal = RenderedText.Create("Journal");
        released.Destroy();

        var chat = RenderedText.Create("Chat");

        Assert.NotSame(journal, chat);
        Assert.Equal("Journal", journal.Text);
    }
}
