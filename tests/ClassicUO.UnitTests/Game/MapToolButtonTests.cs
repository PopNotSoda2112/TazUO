#nullable enable
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.Input;
using ClassicUO.UnitTests.Fixtures;
using Xunit;

namespace ClassicUO.UnitTests.Game;

[Collection(MainThreadCollection.Name)]
public class MapToolButtonTests
{
    // The release never reaches the map, so a press that did would leave it grabbed, with the closed hand as the cursor
    [Fact]
    public void PressingAButtonDoesNotGrabTheMap()
    {
        MainThreadQueue.BubblingInvokeOnMainThread(() =>
        {
            var map = new PressCounter();
            var button = new MapToolButton(24, null!, () => { }) { Parent = map };

            button.OnMouseDown(1, 1, MouseButtonType.Left);
            Assert.Equal(0, map.Presses);

            button.OnMouseDown(1, 1, MouseButtonType.Right);
            Assert.Equal(1, map.Presses);
        });
    }

    private sealed class PressCounter : Control
    {
        public int Presses { get; private set; }

        public override void OnMouseDown(int x, int y, MouseButtonType button) => Presses++;
    }
}
