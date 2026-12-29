using System.Collections.Generic;
using ClassicUO.IO;

namespace ClassicUO.Network;

internal static class EnhancedOutgoingPackets
{
    public static HashSet<EnhancedPacketType> EnabledPackets = new();

    //Example server side packet handler:
    // private static void TazUOEnhancedPacket(NetState state, SpanReader reader)
    // {
    //     //Register packet elsewhere
    //     //IncomingPackets.Register(new PacketHandler(0xCE, &TazUOEnhancedPacket));
    //
    //     uint ID = reader.ReadUInt16();
    //
    //     Console.WriteLine($"------Got TUO Packet with ID: {ID}");
    //
    //
    //     switch (ID)
    //     {
    //         case 2:
    //             string v = reader.ReadAscii();
    //             Console.WriteLine($"-------TazUO Connected! V{v}");
    //             //state.IsTazUO = true; <-- Can use elsewhere to use different code if it's a TUO client
    //             break;
    //
    //         default:
    //             Console.WriteLine($"Got an unknown packet from TazUO: {ID}(0x{ID:X2})");
    //             break;
    //     }
    // }

    public static void Send_TazUO(this AsyncNetClient socket)
    {
        //Send [0xCE] [2] [VERSION STRING ASCII]
        EnhancedPacketType id = EnhancedPacketType.TazUO_Identifier;

        StackDataWriter f = Extensions.GetWriter(id);
        ref StackDataWriter writer = ref f;

        writer.WriteASCII(CUOEnviroment.Version);

        writer.FinalLength();

        socket.Send(writer.BufferWritten, true);
        writer.Dispose();
    }

    /// <summary>
    /// Asks a Frost and Ember server for creatures' debuffs (<see cref="EnhancedPacketType.CreatureDebuffs"/>). Sent as
    /// an extended command, whose unknown numbers servers skip.
    /// </summary>
    public static void Send_CreatureDebuffsRequest(this AsyncNetClient socket)
    {
        const ushort CREATURE_DEBUFFS_REQUEST = 0xFE01;

        StackDataWriter writer = StartExtendedCommand(CREATURE_DEBUFFS_REQUEST, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>
    /// Asks our server which items would add to the player's transmogrify wardrobe
    /// (<see cref="EnhancedPacketType.TransmogrifyLooks"/>)
    /// </summary>
    /// <param name="socket">The connection</param>
    /// <param name="serials">
    /// At most <see cref="ClassicUO.Game.Managers.TransmogrifyLooks.MAX_ITEMS"/> items, or none to ask whether the server
    /// answers at all
    /// </param>
    public static void Send_TransmogrifyLooksRequest(this AsyncNetClient socket, List<uint> serials)
    {
        const ushort LOOKS_REQUEST = 0xFE02;

        StackDataWriter writer = StartExtendedCommand(LOOKS_REQUEST, 1 + serials.Count * 4);
        writer.WriteUInt8((byte)serials.Count);

        foreach (uint serial in serials)
            writer.WriteUInt32BE(serial);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server to transmogrify an item. It confirms with the player first, or says why it can't.</summary>
    /// <param name="socket">The connection</param>
    /// <param name="serial">The item, or 0 when the cursor is over none</param>
    public static void Send_TransmogrifyItem(this AsyncNetClient socket, uint serial)
    {
        const ushort KEY_REQUEST = 0xFE03;

        StackDataWriter writer = StartExtendedCommand(KEY_REQUEST, 4);
        writer.WriteUInt32BE(serial);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Tells our server how the player wants transmogrify to work</summary>
    /// <param name="socket">The connection</param>
    /// <param name="skipsQuestion">Whether to consume items without asking first</param>
    public static void Send_TransmogrifyOptions(this AsyncNetClient socket, bool skipsQuestion)
    {
        const ushort OPTIONS = 0xFE04;

        StackDataWriter writer = StartExtendedCommand(OPTIONS, 1);
        writer.WriteUInt8(skipsQuestion ? (byte)1 : (byte)0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server for the pieces of the map its world editor changed. Only the development server answers.</summary>
    public static void Send_MapEditsRequest(this AsyncNetClient socket)
    {
        const ushort MAP_EDITS_REQUEST = 0xFE05;

        StackDataWriter writer = StartExtendedCommand(MAP_EDITS_REQUEST, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    private static StackDataWriter StartExtendedCommand(ushort subcommand, int contentLength)
    {
        const byte EXTENDED_COMMAND = 0xBF;
        const int HEADER_LENGTH = 5;

        var writer = new StackDataWriter(HEADER_LENGTH + contentLength);
        writer.WriteUInt8(EXTENDED_COMMAND);
        writer.WriteUInt16BE((ushort)(HEADER_LENGTH + contentLength));
        writer.WriteUInt16BE(subcommand);

        return writer;
    }

    public static void SendEnhancedPacket(this AsyncNetClient socket)
    {
        EnhancedPacketType id = EnhancedPacketType.EnableEnhancedPacket;

        if (!EnabledPackets.Contains(id))
            return;

        StackDataWriter f = Extensions.GetWriter(id);
        ref StackDataWriter writer = ref f;
        writer.FinalLength();
        socket.Send(writer.BufferWritten, true);
        writer.Dispose();
    }
}
