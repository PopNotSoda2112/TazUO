#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Network;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>What the server marks on the world map, and what the party shows each other</summary>
public partial class WorldMapGump
{
    // A quest is usually at the very spot of a town or dungeon, so its icon goes beside theirs
    private static readonly Vector2 _questOffset = new(MapPlaceIcons.SIZE * 0.6f, MapPlaceIcons.SIZE * -0.6f);

    private int _marksVersion;
    private MapMark[] _listedMarks = [];
    private bool _wasInParty;

    private static Vector2 OffsetOf(MapMark? mark) => mark is { Kind: MapMarkKind.Quest } ? _questOffset : Vector2.Zero;

    private void DrawMarks(UltimaBatcher2D batcher, MapArea area)
    {
        MapFilters hidden = HiddenPlaces;

        foreach (MapMark mark in World.MapMarks.Marks)
        {
            if ((hidden & mark.Filter) != 0 || mark.Map != _map.Index || !TryPlaceIcon(mark.X, mark.Y, area, out Vector2 corner))
                continue;

            corner += OffsetOf(mark);
            batcher.Draw(MapPlaceIcons.Get(mark.Kind), corner, ShaderHueTranslator.GetHueVector(0));
            _hits.Add(new MapHit(corner, null, 0, null, mark));

            // A quest's name would take the place of the town's
            AddName(mark.Name, corner, mark.Kind != MapMarkKind.Quest);
        }
    }

    // The card shows a mark as it was when it was selected, and buttons that depend on the party
    private void UpdateMarks()
    {
        bool isInParty = World.Party.InParty;

        if (_marksVersion == World.MapMarks.Version && _wasInParty == isInParty)
            return;

        _marksVersion = World.MapMarks.Version;
        _wasInParty = isInParty;

        if (_card?.Target is { } target)
        {
            if (target.Mark == null)
                Select(target);
            else
                Select(World.MapMarks.Find(target.Mark) is { } mark ? MapTarget.Of(mark) : null);
        }

        // A list that jumps to its top whenever a boat moves couldn't be read
        bool isSameList = AreSame(_listedMarks, World.MapMarks.Marks);
        _listedMarks = World.MapMarks.Marks;

        if (!isSameList)
            _searchPanel?.Refresh();
    }

    private static bool AreSame(MapMark[] marks, MapMark[] others)
    {
        if (marks.Length != others.Length)
            return false;

        for (int i = 0; i < marks.Length; i++)
            if (!marks[i].IsSameAs(others[i]))
                return false;

        return true;
    }

    private IEnumerable<(string Text, Action OnClick)> PartyButtonsFor(MapTarget target)
    {
        if (target.Mark is { Kind: MapMarkKind.Party } shown)
        {
            yield return (TazLang.Get("map_party_keep"), () => MakeUserMarker(shown.X, shown.Y, shown.Map, shown.Name));
            yield break;
        }

        bool canBeShown = target.Mark != null || target.Marker != null || target.Place is { Kind: not MapPlaceKind.Unknown };

        if (!World.MapMarks.IsSupported || !World.Party.InParty || !canBeShown || target.Name.Length == 0)
            yield break;

        yield return IsShownToParty(target)
            ? (TazLang.Get("map_party_hide"), () => ShowToParty(target, false))
            : (TazLang.Get("map_party_show"), () => ShowToParty(target, true));
    }

    private bool IsShownToParty(MapTarget target) =>
        target.Mark?.IsShown ?? World.MapMarks.IsSpotShown(target.Map, target.X, target.Y);

    // The server answers with new marks, which update the card
    private static void ShowToParty(MapTarget target, bool isShown) => AsyncNetClient.Socket.Send_MapShowToParty(
        isShown,
        target.Mark?.Id ?? 0,
        new Point(target.X, target.Y),
        (byte)target.Map,
        target.Name
    );

    // Otherwise the party keeps seeing a marker that was moved or removed. The server may not have confirmed yet that it
    // is shown, so this asks regardless.
    private void StopShowing(WMapMarker marker)
    {
        if (World.MapMarks.IsSupported && World.Party.InParty)
            ShowToParty(MapTarget.Of(marker), false);
    }
}
