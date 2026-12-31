#nullable enable
using System;
using ClassicUO.Game;
using ClassicUO.Game.Data;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Game.UI.Gumps;

namespace ClassicUO.LegionScripting.Steps;

/// <summary>Looks things up in the game being played. For the main thread only.</summary>
/// <param name="world">The world the player is in</param>
public sealed class GameStepWorld(World world) : IStepWorld
{
    private const int SAME_ROW = 14;
    private const int LONGEST_TEXT = 60;

    /// <inheritdoc />
    public StepSpot Player => world.Player == null ? default : new StepSpot(world.Player.X, world.Player.Y, world.Player.Z);

    /// <inheritdoc />
    public StepThing? Find(uint serial)
    {
        if (world.Player != null && serial == world.Player.Serial)
            return new StepThing { Name = world.Player.Name ?? string.Empty, IsPlayer = true, IsCarried = true };

        // An item on the cursor has left the world already
        ItemHold held = Client.Game.UO.GameCursor.ItemHold;

        if (held.Enabled && held.Serial == serial)
        {
            Item? item = world.Items.Get(serial);

            return new StepThing
            {
                Name = item?.GetNormalizedName(false) ?? held.ItemData.Name ?? string.Empty,
                Graphic = held.Graphic,
                Hue = held.Hue,
                IsCarried = IsMine(held.Container),
                IsContainer = held.ItemData.IsContainer,
                IsStackable = held.IsStackable,
                IsWhole = held.Amount >= held.TotalAmount
            };
        }

        if (world.Items.Get(serial) is { } found)
        {
            return new StepThing
            {
                Name = found.GetNormalizedName(false) ?? string.Empty,
                Graphic = found.IsCorpse ? (ushort)0 : found.Graphic,
                Hue = found.Hue,
                IsBackpack = found.Container == world.Player?.Serial && found.Layer == Layer.Backpack,
                IsCarried = IsMine(found.Container),
                IsContainer = found.ItemData.IsContainer || found.IsCorpse,
                Container = found.OnGround ? 0 : found.Container,
                IsStackable = found.ItemData.IsStackable
            };
        }

        return world.Mobiles.Get(serial) is { } mobile ? new StepThing { Name = mobile.Name ?? string.Empty } : null;
    }

    /// <inheritdoc />
    public string ButtonText(uint window, int button)
    {
        if (button == 0 || UIManager.GetGumpServer(window) is not { } gump)
            return string.Empty;

        foreach (IGui control in gump.Children)
        {
            if (control is Button { ButtonAction: ButtonAction.Activate } pressed && pressed.ButtonID == button)
                return NearestText(gump, pressed);
        }

        return string.Empty;
    }

    /// <inheritdoc />
    public string MenuText(uint serial, int entry)
    {
        if (UIManager.PopupMenu is not { IsDisposed: false, Data: { } menu } || menu.Serial != serial)
            return string.Empty;

        foreach (PopupMenuItem item in menu.Items)
        {
            if (item.Index == entry)
                return Client.Game.UO.FileManager.Clilocs.GetString(item.Cliloc) ?? string.Empty;
        }

        return string.Empty;
    }

    private bool IsMine(uint container)
    {
        while (SerialHelper.IsItem(container))
        {
            if (world.Items.Get(container) is not { } parent)
                return false;

            container = parent.Container;
        }

        return world.Player != null && container == world.Player.Serial;
    }

    // A server window has no link between a button and its words: they are the text on the same row, usually to the right
    private static string NearestText(Gump gump, Button button)
    {
        string nearest = string.Empty;
        int shortest = int.MaxValue;
        int middle = button.Y + button.Height / 2;

        foreach (IGui control in gump.Children)
        {
            if (control.Page != 0 && control.Page != button.Page || Plain(control) is not { Length: > 0 } text)
                continue;

            // Tall texts start on the row, so their top counts rather than their middle
            int height = Math.Min(control.Height, button.Height + SAME_ROW);

            if (Math.Abs(control.Y + height / 2 - middle) > SAME_ROW)
                continue;

            int distance = control.X >= button.X ? control.X - button.X : 2 * (button.X - control.X);

            if (distance < shortest)
            {
                shortest = distance;
                nearest = text;
            }
        }

        return nearest;
    }

    private static string Plain(IGui control)
    {
        string? text = control switch
        {
            Label label => label.Text,
            HtmlControl html => html.Text,
            CroppedText cropped => cropped.Text,
            _ => null
        };

        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        text = StepText.WithoutTags(text);

        return text.Length > LONGEST_TEXT ? text[..LONGEST_TEXT].TrimEnd() + "..." : text;
    }
}
