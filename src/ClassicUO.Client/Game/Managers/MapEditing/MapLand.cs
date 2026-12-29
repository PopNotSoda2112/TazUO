#nullable enable
using ClassicUO.IO;

namespace ClassicUO.Game.Managers.MapEditing;

/// <summary>A tile of the ground, as the map files hold it</summary>
public readonly record struct LandCell(ushort Graphic, sbyte Z);

/// <summary>A tile of the ground as it should be</summary>
public readonly record struct MapLandChange(ushort X, ushort Y, LandCell Cell)
{
    /// <summary>How many bytes <see cref="Write"/> takes</summary>
    public const int PACKET_LENGTH = 7;

    /// <summary>Writes it as the server's world editor reads it</summary>
    /// <param name="writer">Where to write it</param>
    public void Write(ref StackDataWriter writer)
    {
        writer.WriteUInt16BE(X);
        writer.WriteUInt16BE(Y);
        writer.WriteInt8(Cell.Z);
        writer.WriteUInt16BE(Cell.Graphic);
    }
}
