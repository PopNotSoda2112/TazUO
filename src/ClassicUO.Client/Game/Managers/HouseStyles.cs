#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using ClassicUO.Configuration;
using ClassicUO.Game.Data;

namespace ClassicUO.Game.Managers;

/// <summary>
/// Turns the house component tables into the named styles of the house designer. A style has the same place in its list
/// as its entry in the table.
/// </summary>
public static class HouseStyles
{
    private const int DOORS_PER_DIRECTION = 4;

    /// <summary>How many of <see cref="CustomHouseStair.Graphics"/> can be placed on their own</summary>
    private const int SINGLE_STEPS = 6;

    private static readonly string[] _wallWords = ["walls", "standard", "fancy", "medium", "plain"];

    private static readonly (string Wrong, string Right)[] _spellings = [("Laquered", "Lacquered"), ("Elvan", "Elven")];

    /// <summary>The walls, with the windows in a row of their own under the walls they go with</summary>
    /// <param name="walls">The table</param>
    /// <returns>A style for each category</returns>
    public static List<HouseStyle> OfWalls(IReadOnlyList<CustomHouseWallCategory> walls)
    {
        var styles = new List<HouseStyle>();

        foreach (CustomHouseWallCategory category in walls)
        {
            string name = CategoryName(category.Items, true);
            var rows = new List<HousePieceRow>();

            foreach (CustomHouseWall wall in category.Items)
            {
                AddRow(rows, WallLabel(wall.Name, name), wall.Graphics);
                AddRow(rows, TazLang.Get("house_designer_windows"), wall.WindowGraphics.Where((graphic, i) => graphic != wall.Graphics[i]));
            }

            styles.Add(new HouseStyle(name, rows));
        }

        return Number(styles);
    }

    /// <summary>The doors, sorted by the way the wall runs</summary>
    /// <param name="doors">The table</param>
    /// <returns>A style for each door</returns>
    public static List<HouseStyle> OfDoors(IReadOnlyList<CustomHouseDoor> doors) => Number(
        doors.Select(door =>
        {
            var rows = new List<HousePieceRow>();
            AddRow(rows, TazLang.Get("house_designer_doors_east_west"), door.Graphics.Take(DOORS_PER_DIRECTION));
            AddRow(rows, TazLang.Get("house_designer_doors_north_south"), door.Graphics.Skip(DOORS_PER_DIRECTION));

            return new HouseStyle(Tidy(door.Name), rows);
        })
    );

    /// <summary>The floors</summary>
    /// <param name="floors">The table</param>
    /// <returns>A style for each floor</returns>
    public static List<HouseStyle> OfFloors(IReadOnlyList<CustomHouseFloor> floors) => Number(
        floors.Select(floor =>
        {
            var rows = new List<HousePieceRow>();
            AddRow(rows, string.Empty, floor.Graphics);

            return new HouseStyle(Tidy(floor.Name), rows);
        })
    );

    /// <summary>The stairs: whole staircases first, then the single steps</summary>
    /// <param name="stairs">The table</param>
    /// <returns>A style for each material</returns>
    public static List<HouseStyle> OfStairs(IReadOnlyList<CustomHouseStair> stairs) => Number(
        stairs.Select(stair =>
        {
            var rows = new List<HousePieceRow>();
            AddRow(rows, TazLang.Get("house_designer_staircases"), stair.Graphics.Skip(CustomHouseStair.FIRST_STEP), true);
            AddRow(rows, TazLang.Get("house_designer_steps"), stair.Graphics.Take(SINGLE_STEPS));

            return new HouseStyle(Tidy(stair.Name), rows);
        })
    );

    /// <summary>The roofs</summary>
    /// <param name="roofs">The table</param>
    /// <returns>A style for each category</returns>
    public static List<HouseStyle> OfRoofs(IReadOnlyList<CustomHouseRoofCategory> roofs) =>
        OfCategories<CustomHouseRoof, CustomHouseRoofCategory>(roofs, roof => roof.Graphics);

    /// <summary>Arches, fences, teleporters and the rest</summary>
    /// <param name="extras">The table</param>
    /// <returns>A style for each category</returns>
    public static List<HouseStyle> OfExtras(IReadOnlyList<CustomHouseMiscCategory> extras) =>
        OfCategories<CustomHouseMisc, CustomHouseMiscCategory>(extras, extra => extra.Graphics);

    private static List<HouseStyle> OfCategories<T, TCategory>(IReadOnlyList<TCategory> categories, Func<T, ushort[]> graphics)
        where T : CustomHouseObject
        where TCategory : CustomHouseObjectCategory<T>
    {
        var styles = new List<HouseStyle>();

        foreach (TCategory category in categories)
        {
            string name = CategoryName(category.Items, false);
            var rows = new List<HousePieceRow>();

            foreach (T item in category.Items)
                AddRow(rows, RowLabel(item.Name, name), graphics(item));

            styles.Add(new HouseStyle(name, rows));
        }

        return Number(styles);
    }

    private static void AddRow(List<HousePieceRow> rows, string label, IEnumerable<ushort> graphics, bool isStaircase = false)
    {
        HousePiece[] pieces = [.. graphics.Where(graphic => graphic != 0).Select(graphic => new HousePiece(graphic, isStaircase))];

        if (pieces.Length > 0)
            rows.Add(new HousePieceRow(rows.Count > 0 && rows[^1].Label == label ? string.Empty : label, pieces));
    }

    /// <summary>What the names of a category's items start with, or the first name when they have nothing in common</summary>
    private static string CategoryName<T>(List<T> items, bool isWall) where T : CustomHouseObject
    {
        if (items.Count == 0)
            return string.Empty;

        string[] first = Words(items[0].Name);
        int shared = first.Length;

        foreach (T item in items)
        {
            string[] words = Words(item.Name);
            int same = 0;

            while (same < shared && same < words.Length && string.Equals(first[same], words[same], StringComparison.OrdinalIgnoreCase))
                same++;

            shared = same;
        }

        if (shared == 0)
            shared = first.Length;

        while (isWall && shared > 1 && _wallWords.Contains(first[shared - 1], StringComparer.OrdinalIgnoreCase))
            shared--;

        return SentenceCase(string.Join(' ', first.Take(shared)));
    }

    /// <summary>An item's name without the name of its style, which the list shows already</summary>
    private static string RowLabel(string name, string style)
    {
        string tidy = Tidy(name);

        if (!tidy.StartsWith(style, StringComparison.OrdinalIgnoreCase))
            return tidy;

        string rest = tidy[style.Length..].Trim();

        return rest.StartsWith("and ", StringComparison.Ordinal) ? tidy : SentenceCase(rest);
    }

    /// <summary>The same for walls, where the tables call full height "standard" or nothing at all</summary>
    private static string WallLabel(string name, string style)
    {
        const string STANDARD = "Standard ", WALLS = "Walls";

        string label = RowLabel(name, style);

        if (label.StartsWith(STANDARD, StringComparison.Ordinal))
            label = SentenceCase(label[STANDARD.Length..]);

        return label.StartsWith(WALLS, StringComparison.Ordinal) ? TazLang.Get("house_designer_full_walls") + label[WALLS.Length..] : label;
    }

    private static string Tidy(string name) => SentenceCase(string.Join(' ', Words(name)));

    /// <summary>The words of a name from the tables, without its number, notes and misspellings</summary>
    private static string[] Words(string name)
    {
        foreach ((string wrong, string right) in _spellings)
            name = name.Replace(wrong, right, StringComparison.OrdinalIgnoreCase);

        return Regex.Replace(name, @"[\s\\]*\d*[\s\\]*$", string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static string SentenceCase(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..].ToLowerInvariant();

    /// <summary>Numbers the styles that would otherwise have the same name</summary>
    private static List<HouseStyle> Number(IEnumerable<HouseStyle> styles)
    {
        List<HouseStyle> list = [.. styles];

        foreach (IGrouping<string, int> same in Enumerable.Range(0, list.Count).GroupBy(i => list[i].Name).ToList())
        {
            int number = 0;

            if (same.Skip(1).Any())
                foreach (int i in same)
                    list[i] = list[i] with { Name = $"{same.Key} {++number}".Trim() };
        }

        return list;
    }
}
