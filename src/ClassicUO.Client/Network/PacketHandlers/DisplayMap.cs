using ClassicUO.Game;
using ClassicUO.Game.GameObjects;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.IO;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ClassicUO.Network.PacketHandlers;

internal static class DisplayMap
{
    private static uint _landSerial;
    private static Rectangle _land;

    /// <summary>Reads which land a map shows, so its corners don't give away another; comes just before the map</summary>
    public static void ReadLand(ref StackDataReader p)
    {
        _landSerial = p.ReadUInt32BE();
        int left = p.ReadUInt16BE();
        int top = p.ReadUInt16BE();
        int right = p.ReadUInt16BE();
        int bottom = p.ReadUInt16BE();
        _land = new Rectangle(left, top, right - left, bottom - top);
    }

    public static void Receive(World world, ref StackDataReader p)
    {
        uint serial = p.ReadUInt32BE();
        ushort gumpid = p.ReadUInt16BE();
        ushort startX = p.ReadUInt16BE();
        ushort startY = p.ReadUInt16BE();
        ushort endX = p.ReadUInt16BE();
        ushort endY = p.ReadUInt16BE();
        ushort width = p.ReadUInt16BE();
        ushort height = p.ReadUInt16BE();

        var gump = new MapGump(world, serial, gumpid, width, height);
        int? mapFacet = null;

        if (p[0] == 0xF5 || Client.Game.UO.Version >= Utility.ClientVersion.CV_308Z)
        {
            ushort facet = 0;

            if (p[0] == 0xF5)
                facet = p.ReadUInt16BE();

            mapFacet = facet;

            gump.MapInfos(startX, startY, endX, endY, facet);
        }
        else
        {
            gump.MapInfos(startX, startY, endX, endY);
        }

        Rectangle? land = _landSerial == serial && _land is { Width: > 0, Height: > 0 } ? _land : null;
        _landSerial = 0;

        Texture2D texture = gump.View.IsTurned
            ? PaperMapPicture.Load(gump.View, mapFacet, new Rectangle(startX, startY, endX - startX, endY - startY), land)
            : Client.Game.UO.MultiMaps.GetMap(mapFacet, width, height, startX, startY, endX, endY).Texture;

        if (texture != null)
            gump.SetMapTexture(texture);

        UIManager.Add(gump);

        Item it = world.Items.Get(serial);

        if (it != null)
            it.Opened = true;
    }
}
