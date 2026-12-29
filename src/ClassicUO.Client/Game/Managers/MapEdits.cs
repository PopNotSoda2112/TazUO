// SPDX-License-Identifier: BSD-2-Clause

using System;
using ClassicUO.Assets;
using ClassicUO.Game.UI.Gumps;
using ClassicUO.IO;

namespace ClassicUO.Game.Managers;

/// <summary>Shows the pieces of the map that our server's world editor changes</summary>
public static class MapEdits
{
    /// <summary>Reads one changed 8x8 block and redraws it</summary>
    public static void Read(World world, ref StackDataReader p)
    {
        MapLoader maps = Client.Game.UO.FileManager.Maps;

        if (!TryParse(ref p, out int map, out int block, out ReadOnlySpan<byte> land, out ReadOnlySpan<byte> statics)
            || map >= maps.BlockData.Length)
            return;

        IndexMap[] index = maps.BlockData[map];

        if (index != null && (uint)block >= (uint)index.Length)
            return;

        MapBlock before = index != null ? index[block].MapFile.ReadAt<MapBlock>((long)index[block].MapAddress) : default;

        if (!maps.Overrides.Set(index, map, block, land, statics) || index == null || world.Map == null || world.Map.Index != map)
            return;

        MapBlock after = index[block].MapFile.ReadAt<MapBlock>((long)index[block].MapAddress);
        Redraw(world, block, !SameLand(before, after));
        UIManager.GetGump<MiniMapGump>()?.RequestUpdateContents();
    }

    /// <summary>Goes back to the map files' own blocks, for the next server</summary>
    public static void Clear()
    {
        MapLoader maps = Client.Game?.UO?.FileManager?.Maps;
        maps?.Overrides.Clear(maps.BlockData);
    }

    internal static bool TryParse(ref StackDataReader p, out int map, out int block, out ReadOnlySpan<byte> land, out ReadOnlySpan<byte> statics)
    {
        const int FIXED_LENGTH = 1 + 4 + MapBlockOverrides.LAND_LENGTH + 2;

        map = block = 0;
        land = statics = default;

        if (p.Remaining < FIXED_LENGTH)
            return false;

        map = p.ReadUInt8();
        block = p.ReadInt32BE();
        land = p.Buffer.Slice(p.Position, MapBlockOverrides.LAND_LENGTH);
        p.Skip(MapBlockOverrides.LAND_LENGTH);
        int length = p.ReadUInt16BE() * MapBlockOverrides.STATIC_LENGTH;

        if (p.Remaining < length)
            return false;

        statics = p.Buffer.Slice(p.Position, length);
        p.Skip(length);

        return true;
    }

    // The ground of the blocks around it slopes to meet its edge, so they are redrawn when its land changed
    private static void Redraw(World world, int block, bool landChanged)
    {
        if (!landChanged)
        {
            ReloadIfShown(world, block);

            return;
        }

        int height = Client.Game.UO.FileManager.Maps.MapBlocksSize[world.Map.Index, 1];
        int blockX = block / height, blockY = block % height;

        for (int x = blockX - 1; x <= blockX + 1; x++)
        {
            for (int y = blockY - 1; y <= blockY + 1; y++)
            {
                if (x >= 0 && y >= 0 && y < height)
                    ReloadIfShown(world, x * height + y);
            }
        }
    }

    private static void ReloadIfShown(World world, int block)
    {
        world.Map.FinishLoading(block);

        if (world.Map.GetChunk(block) is { IsDestroyed: false })
            UltimaLive.ReloadChunk(world, block);
    }

    private static bool SameLand(MapBlock a, MapBlock b)
    {
        for (int i = 0; i < 64; i++)
        {
            if (a.Cells[i].TileID != b.Cells[i].TileID || a.Cells[i].Z != b.Cells[i].Z)
                return false;
        }

        return true;
    }
}
