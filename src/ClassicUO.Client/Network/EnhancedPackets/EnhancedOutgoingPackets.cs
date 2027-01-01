using System;
using System.Collections.Generic;
using ClassicUO.Game.Managers.MapEditing;
using ClassicUO.IO;
using Microsoft.Xna.Framework;

namespace ClassicUO.Network;

internal static class EnhancedOutgoingPackets
{
    public static HashSet<EnhancedPacketType> EnabledPackets = new();

    private const ushort MAP_EDIT = 0xFE06;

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

        const byte HAS_EDITOR_WINDOW = 1;

        StackDataWriter writer = StartExtendedCommand(MAP_EDITS_REQUEST, 1);
        writer.WriteUInt8(HAS_EDITOR_WINDOW);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Tells our server that this client can show scrolling lists in server gumps ("scrollarea")</summary>
    public static void Send_ScrollingListsSupport(this AsyncNetClient socket)
    {
        const ushort SCROLLING_LISTS = 0xFE07;

        StackDataWriter writer = StartExtendedCommand(SCROLLING_LISTS, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Tells our server that this client can show search boxes in server gumps ("searchentry")</summary>
    public static void Send_SearchEntriesSupport(this AsyncNetClient socket)
    {
        const ushort SEARCH_ENTRIES = 0xFE08;

        StackDataWriter writer = StartExtendedCommand(SEARCH_ENTRIES, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>
    /// Tells our server that this client can keep a gump open between clicks ("waitforanswer"), keep a list's place in
    /// "scrollarea", fit pictures in a box ("itempicture", "picturefill"), and let the player resize a gump ("resizable")
    /// </summary>
    public static void Send_SteadyGumpsSupport(this AsyncNetClient socket)
    {
        const ushort STEADY_GUMPS = 0xFE0B;

        StackDataWriter writer = StartExtendedCommand(STEADY_GUMPS, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>
    /// Asks our server for the places the character has discovered (<see cref="EnhancedPacketType.MapPlaces"/>). It keeps
    /// telling this client about new ones.
    /// </summary>
    /// <param name="socket">The connection</param>
    public static void Send_MapPlacesRequest(this AsyncNetClient socket)
    {
        const ushort MAP_PLACES_REQUEST = 0xFE09;

        StackDataWriter writer = StartExtendedCommand(MAP_PLACES_REQUEST, 0);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server to show the party something on their world maps, or to stop showing it</summary>
    /// <param name="socket">The connection</param>
    /// <param name="isShown">Whether to show it</param>
    /// <param name="markId">The number of one of the server's own marks, whose place and name it knows, or 0 for a spot</param>
    /// <param name="spot">Where the spot is</param>
    /// <param name="map">The number of its map</param>
    /// <param name="name">What to call it; only the first 60 characters are sent</param>
    public static void Send_MapShowToParty(
        this AsyncNetClient socket,
        bool isShown,
        int markId,
        Point spot,
        byte map,
        string name
    )
    {
        const ushort MAP_SHOW_TO_PARTY = 0xFE0A;
        const int FIXED_LENGTH = 1 + 4 + 1 + 2 + 2 + 1;
        const int MAX_NAME = 60;

        if (name.Length > MAX_NAME)
            name = name[..MAX_NAME];

        StackDataWriter writer = StartExtendedCommand(MAP_SHOW_TO_PARTY, FIXED_LENGTH + name.Length * 2);
        writer.WriteBool(isShown);
        writer.WriteInt32BE(markId);
        writer.WriteUInt8(map);
        writer.WriteUInt16BE((ushort)spot.X);
        writer.WriteUInt16BE((ushort)spot.Y);
        writer.WriteUInt8((byte)name.Length);
        writer.WriteUnicodeBE(name, name.Length);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server's world editor to change the map. It makes every change or none.</summary>
    /// <param name="socket">The connection</param>
    /// <param name="map">The map's number</param>
    /// <param name="group">Requests in a row with the same number are undone together</param>
    /// <param name="changes">At least one change, and at most 2048</param>
    public static void Send_MapEdit(this AsyncNetClient socket, byte map, int group, IReadOnlyList<MapStaticChange> changes)
    {
        const int FIXED_LENGTH = 1 + 1 + 4 + 2;

        int length = FIXED_LENGTH;

        foreach (MapStaticChange change in changes)
            length += change.PacketLength;

        StackDataWriter writer = StartExtendedCommand(MAP_EDIT, length);
        writer.WriteUInt8((byte)MapEditCommand.Change);
        writer.WriteUInt8(map);
        writer.WriteInt32BE(group);
        writer.WriteUInt16BE((ushort)changes.Count);

        foreach (MapStaticChange change in changes)
            change.Write(ref writer);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server's world editor to change the ground. It makes every change or none.</summary>
    /// <param name="socket">The connection</param>
    /// <param name="map">The map's number</param>
    /// <param name="group">Requests in a row with the same number are undone together</param>
    /// <param name="movesObjects">Whether what stands there goes up and down with it</param>
    /// <param name="changes">At least one change, and at most 2048</param>
    public static void Send_MapLandEdit(this AsyncNetClient socket, byte map, int group, bool movesObjects, ReadOnlySpan<MapLandChange> changes)
    {
        const int FIXED_LENGTH = 1 + 1 + 4 + 1 + 2;

        StackDataWriter writer = StartExtendedCommand(MAP_EDIT, FIXED_LENGTH + changes.Length * MapLandChange.PACKET_LENGTH);
        writer.WriteUInt8((byte)MapEditCommand.ChangeLand);
        writer.WriteUInt8(map);
        writer.WriteInt32BE(group);
        writer.WriteBool(movesObjects);
        writer.WriteUInt16BE((ushort)changes.Length);

        foreach (MapLandChange change in changes)
            change.Write(ref writer);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>
    /// Asks our server's world editor to change objects and ground together, in as many parts as it takes. It makes every change
    /// of all the parts or none, once it has the last.
    /// </summary>
    /// <param name="socket">The connection</param>
    /// <param name="map">The map's number</param>
    /// <param name="group">The same number for every part, and another than the last area had</param>
    /// <param name="isLast">Whether this is the last part</param>
    /// <param name="objects">Changes to objects, with the ground at most 2048</param>
    /// <param name="ground">Changes to the ground</param>
    public static void Send_MapAreaEdit(
        this AsyncNetClient socket,
        byte map,
        int group,
        bool isLast,
        ReadOnlySpan<MapStaticChange> objects,
        ReadOnlySpan<MapLandChange> ground
    )
    {
        const int FIXED_LENGTH = 1 + 1 + 4 + 1 + 2 + 2;

        int length = FIXED_LENGTH + ground.Length * MapLandChange.PACKET_LENGTH;

        foreach (MapStaticChange change in objects)
            length += change.PacketLength;

        StackDataWriter writer = StartExtendedCommand(MAP_EDIT, length);
        writer.WriteUInt8((byte)MapEditCommand.ChangeArea);
        writer.WriteUInt8(map);
        writer.WriteInt32BE(group);
        writer.WriteBool(isLast);
        writer.WriteUInt16BE((ushort)objects.Length);
        writer.WriteUInt16BE((ushort)ground.Length);

        foreach (MapStaticChange change in objects)
            change.Write(ref writer);

        foreach (MapLandChange change in ground)
            change.Write(ref writer);

        socket.Send(writer.BufferWritten);
        writer.Dispose();
    }

    /// <summary>Asks our server's world editor for something that needs no details</summary>
    /// <param name="socket">The connection</param>
    /// <param name="command">Undo, redo or save</param>
    public static void Send_MapEditCommand(this AsyncNetClient socket, MapEditCommand command)
    {
        StackDataWriter writer = StartExtendedCommand(MAP_EDIT, 1);
        writer.WriteUInt8((byte)command);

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
