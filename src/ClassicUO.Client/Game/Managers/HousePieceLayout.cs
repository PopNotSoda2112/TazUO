#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using ClassicUO.Game.Data;
using Microsoft.Xna.Framework;

namespace ClassicUO.Game.Managers;

/// <summary>
/// Where the pieces of a style go in the house designer. Rows go side by side when there is room for more than one, and
/// otherwise below each other.
/// </summary>
/// <param name="Columns">How many rows of pieces go side by side</param>
/// <param name="PerLine">How many pieces go side by side in a row before it wraps</param>
public readonly record struct HousePieceLayout(int Columns, int PerLine)
{
    /// <summary>The width of a piece's box, and the height of a row's label</summary>
    public const int PIECE_WIDTH = 53, LABEL_HEIGHT = 18;

    private const int USUAL_PER_LINE = 8, COLUMN_GAP = 20, LINE_GAP = 4;
    private const int COLUMN_WIDTH = USUAL_PER_LINE * PIECE_WIDTH + COLUMN_GAP;

    /// <summary>The layout for a width</summary>
    /// <param name="rows">How many rows the style has</param>
    /// <param name="width">The room for them</param>
    /// <returns>The layout, which stays the same over a range of widths</returns>
    public static HousePieceLayout For(int rows, int width)
    {
        int columns = Math.Clamp((width + COLUMN_GAP) / COLUMN_WIDTH, 1, Math.Max(1, rows));

        return new HousePieceLayout(columns, columns > 1 ? USUAL_PER_LINE : Math.Max(1, width / PIECE_WIDTH));
    }

    /// <summary>Places the rows</summary>
    /// <param name="rows">The style's rows</param>
    /// <param name="pieceHeight">The height of a piece's box</param>
    /// <returns>For each row, the place of its label and the boxes of its pieces</returns>
    public List<(Point Label, Rectangle[] Pieces)> Place(IReadOnlyList<HousePieceRow> rows, int pieceHeight)
    {
        var places = new List<(Point, Rectangle[])>();
        int perLine = PerLine, y = 0;

        foreach (HousePieceRow[] line in rows.Chunk(Columns))
        {
            int top = y + (line.Any(row => row.Label.Length > 0) ? LABEL_HEIGHT : 0);

            for (int column = 0; column < line.Length; column++)
            {
                int x = column * COLUMN_WIDTH;
                Rectangle[] boxes = [.. line[column].Pieces.Select((_, i) => new Rectangle(x + i % perLine * PIECE_WIDTH, top + i / perLine * pieceHeight, PIECE_WIDTH - 1, pieceHeight))];
                places.Add((new Point(x, y), boxes));
            }

            y = top + line.Max(row => (row.Pieces.Count + perLine - 1) / perLine) * pieceHeight + LINE_GAP;
        }

        return places;
    }
}
