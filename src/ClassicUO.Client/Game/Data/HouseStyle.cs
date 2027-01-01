#nullable enable

using System.Collections.Generic;

namespace ClassicUO.Game.Data;

/// <summary>A piece the house designer can place</summary>
/// <param name="Graphic">Its item art</param>
/// <param name="IsStaircase">Places a whole staircase up to the next floor instead of a single step</param>
public readonly record struct HousePiece(ushort Graphic, bool IsStaircase = false)
{
    private const int STAIRCASE_PIECES = 10;

    /// <summary>How many pieces it adds to the design, each of which is paid for</summary>
    public int Count => IsStaircase ? STAIRCASE_PIECES : 1;
}

/// <summary>Pieces that are shown together</summary>
/// <param name="Label">The heading, or empty for none</param>
/// <param name="Pieces">The pieces, never none</param>
public sealed record HousePieceRow(string Label, IReadOnlyList<HousePiece> Pieces);

/// <summary>A material or kind, as listed in the house designer</summary>
/// <param name="Name">The name to show</param>
/// <param name="Rows">Its pieces</param>
public sealed record HouseStyle(string Name, IReadOnlyList<HousePieceRow> Rows);
