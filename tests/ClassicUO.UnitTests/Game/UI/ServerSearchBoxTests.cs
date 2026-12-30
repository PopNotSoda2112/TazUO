#nullable enable
using System.Collections.Generic;
using ClassicUO.Game.UI.Controls;
using ClassicUO.UnitTests.Fixtures;
using FluentAssertions;
using SDL3;
using Xunit;

namespace ClassicUO.UnitTests.Game.UI;

[Collection(MainThreadCollection.Name)]
public class ServerSearchBoxTests
{
    private readonly MainThreadFixture _mainThread;

    public ServerSearchBoxTests(MainThreadFixture mainThread) => _mainThread = mainThread;

    private static readonly string[] _lines = ["Something else", "dagger"];

    [Theory]
    [InlineData(SDL.SDL_Keycode.SDLK_RETURN)]
    [InlineData(SDL.SDL_Keycode.SDLK_KP_ENTER)]
    public void Enter_PressesItsButton(SDL.SDL_Keycode key) => _mainThread.Invoke(() =>
    {
        var window = new Window();
        ServerSearchBox entry = Create("searchentry 335 7 145 20 1152 3 1 40 84")!;
        window.Add(entry);

        entry.OnKeyDown(key, SDL.SDL_Keymod.SDL_KMOD_NONE);

        window.Pressed.Should().Equal(84);
        (entry.X, entry.Y, entry.LocalSerial, entry.Text).Should().Be((335, 7, 3u, "dagger"));
    });

    [Fact]
    public void OtherKeys_PressNothing() => _mainThread.Invoke(() =>
    {
        var window = new Window();
        ServerSearchBox entry = Create("searchentry 335 7 145 20 1152 3 1 40 84")!;
        window.Add(entry);

        entry.OnKeyDown(SDL.SDL_Keycode.SDLK_LEFT, SDL.SDL_Keymod.SDL_KMOD_NONE);

        window.Pressed.Should().BeEmpty();
    });

    [Fact]
    public void WithoutAButton_ThereIsNone() => Create("searchentry 335 7 145 20 1152 3 1 40").Should().BeNull();

    private static ServerSearchBox? Create(string layout) => ServerSearchBox.Create(new List<string>(layout.Split(' ')), _lines);

    private sealed class Window : Control
    {
        public List<int> Pressed { get; } = [];

        public override void OnButtonClick(int buttonID) => Pressed.Add(buttonID);
    }
}
