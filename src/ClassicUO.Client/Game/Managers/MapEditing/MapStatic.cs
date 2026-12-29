// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.IO;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>Something standing on the map, with the values the map files hold rather than those the client shows</summary>
public readonly record struct MapStatic(ushort X, ushort Y, sbyte Z, ushort Graphic, ushort Hue)
{
    /// <summary>How many bytes <see cref="Write"/> takes</summary>
    public const int PACKET_LENGTH = 9;

    /// <summary>Writes it as the server's world editor reads it</summary>
    /// <param name="writer">Where to write it</param>
    public void Write(ref StackDataWriter writer)
    {
        writer.WriteUInt16BE(X);
        writer.WriteUInt16BE(Y);
        writer.WriteInt8(Z);
        writer.WriteUInt16BE(Graphic);
        writer.WriteUInt16BE(Hue);
    }
}

/// <summary>
/// One change to the map: something placed (no <paramref name="From"/>), taken away (no <paramref name="To"/>), or both when
/// it is moved, raised, recoloured or replaced
/// </summary>
public readonly record struct MapStaticChange(MapStatic? From, MapStatic? To)
{
    /// <summary>How many bytes <see cref="Write"/> takes</summary>
    public int PacketLength => 1 + (From.HasValue ? MapStatic.PACKET_LENGTH : 0) + (To.HasValue ? MapStatic.PACKET_LENGTH : 0);

    /// <summary>Writes it as the server's world editor reads it</summary>
    /// <param name="writer">Where to write it</param>
    public void Write(ref StackDataWriter writer)
    {
        writer.WriteUInt8((byte)((From.HasValue ? 1 : 0) | (To.HasValue ? 2 : 0)));
        From?.Write(ref writer);
        To?.Write(ref writer);
    }
}

/// <summary>What the world editor asks of the server. The numbers are part of the protocol.</summary>
public enum MapEditCommand : byte
{
    Change = 0,
    Undo = 1,
    Redo = 2,
    Save = 3,
    ChangeLand = 4,
    ChangeArea = 5
}
