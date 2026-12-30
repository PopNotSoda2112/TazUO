#nullable enable
using System;
using System.Collections.Generic;

namespace ClassicUO.Game.UI.Gumps;

/// <summary>Finds what the player knows on the world map by name</summary>
internal static class MapSearch
{
    private const int NO_MATCH = -1;

    /// <summary>Finds names that contain the text</summary>
    /// <param name="text">What to look for, in any casing</param>
    /// <param name="targets">Where to look</param>
    /// <param name="limit">The most to return</param>
    /// <returns>Names that start with the text first, then names with a word that does, each group by name.</returns>
    public static List<MapTarget> Find(string text, IEnumerable<MapTarget> targets, int limit)
    {
        List<(int Rank, MapTarget Target)> found = [];
        text = text.Trim();

        foreach (MapTarget target in targets)
            if (RankOf(target.Name, text) is var rank and not NO_MATCH)
                found.Add((rank, target));

        found.Sort(static (one, other) => one.Rank != other.Rank
            ? one.Rank.CompareTo(other.Rank)
            : string.Compare(one.Target.Name, other.Target.Name, StringComparison.CurrentCultureIgnoreCase));

        return found.GetRange(0, Math.Min(limit, found.Count)).ConvertAll(static match => match.Target);
    }

    private static int RankOf(string name, string text)
    {
        int at = name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase);

        if (at <= 0)
            return at;

        for (; at > 0; at = name.IndexOf(text, at + 1, StringComparison.CurrentCultureIgnoreCase))
            if (!char.IsLetterOrDigit(name[at - 1]))
                return 1;

        return 2;
    }
}
