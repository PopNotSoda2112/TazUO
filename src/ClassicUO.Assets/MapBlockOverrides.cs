// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using ClassicUO.IO;

namespace ClassicUO.Assets
{
    /// <summary>
    /// 8x8 pieces of a map that our server's world editor changed. They stand in for the map files' own until the client
    /// logs out: the files on disk are never touched here.
    /// </summary>
    public sealed class MapBlockOverrides
    {
        public const int LAND_LENGTH = 192;
        public const int STATIC_LENGTH = 7;
        public const int MAX_STATICS = 1024;

        // Not at 0, which some readers take for "nothing here"
        private const int HEADER_LENGTH = 4;
        private const int MAP_ADDRESS = 4;
        private const int STATICS_ADDRESS = MAP_ADDRESS + HEADER_LENGTH + LAND_LENGTH;

        private readonly Dictionary<(int map, int block), Entry> _entries = new();
        private volatile int _changes;

        /// <summary>Goes up with every changed block, so that a background thread can tell whether one arrived</summary>
        public int Changes => _changes;

        /// <summary>Whether a map has changed blocks. Any thread may ask.</summary>
        public bool Any(int map)
        {
            lock (_entries)
            {
                foreach ((int map, int block) key in _entries.Keys)
                {
                    if (key.map == map)
                        return true;
                }
            }

            return false;
        }

        /// <summary>Keeps a changed block, and shows it when its map's index is loaded</summary>
        /// <param name="index">The map's index, or null while the map isn't loaded</param>
        /// <param name="map">The map's number</param>
        /// <param name="block">The block's number in the map</param>
        /// <param name="land">Its 64 land tiles, as the map file holds them</param>
        /// <param name="statics">Its statics, as the statics file holds them</param>
        /// <returns>Whether the data made sense</returns>
        public bool Set(IndexMap[] index, int map, int block, ReadOnlySpan<byte> land, ReadOnlySpan<byte> statics)
        {
            if (map < 0 || block < 0 || index != null && block >= index.Length || land.Length != LAND_LENGTH
                || statics.Length % STATIC_LENGTH != 0 || statics.Length > MAX_STATICS * STATIC_LENGTH)
                return false;

            byte[] data = new byte[STATICS_ADDRESS + statics.Length];
            land.CopyTo(data.AsSpan(MAP_ADDRESS + HEADER_LENGTH));
            statics.CopyTo(data.AsSpan(STATICS_ADDRESS));

            _entries.TryGetValue((map, block), out Entry entry);
            entry.Data = new MemoryFileReader(data);
            entry.StaticCount = (uint)(statics.Length / STATIC_LENGTH);

            if (index != null)
                entry.Original ??= index[block];

            // Noted before it shows, so that whoever reads it also sees that there was a change
            lock (_entries)
                _entries[(map, block)] = entry;

            _changes++;

            if (index != null)
                Show(ref index[block], entry);

            return true;
        }

        /// <summary>Puts a map's changed blocks into its index, which was just read from the files</summary>
        public void OnIndexLoaded(IndexMap[] index, int map)
        {
            foreach ((int map, int block) key in new List<(int map, int block)>(_entries.Keys))
            {
                if (key.map != map || key.block >= index.Length)
                    continue;

                Entry entry = _entries[key];
                entry.Original = index[key.block];
                Show(ref index[key.block], entry);

                lock (_entries)
                    _entries[key] = entry;
            }
        }

        /// <summary>Goes back to the files' own blocks</summary>
        public void Clear(IndexMap[][] indices)
        {
            foreach (((int map, int block), Entry entry) in _entries)
            {
                if (entry.Original != null && indices != null && map < indices.Length && indices[map] != null)
                    indices[map][block] = entry.Original.Value;
            }

            lock (_entries)
                _entries.Clear();
        }

        private static void Show(ref IndexMap index, in Entry entry)
        {
            index.MapFile = entry.Data;
            index.StaticFile = entry.Data;
            index.MapAddress = index.OriginalMapAddress = MAP_ADDRESS;
            index.StaticAddress = index.OriginalStaticAddress = STATICS_ADDRESS;
            index.StaticCount = index.OriginalStaticCount = entry.StaticCount;
        }

        private struct Entry
        {
            public MemoryFileReader Data;
            public uint StaticCount;
            public IndexMap? Original;
        }
    }
}
