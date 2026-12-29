// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ClassicUO.IO
{
    /// <summary>
    /// Data held in memory that is read like a file. It never changes, so any thread may use
    /// <see cref="ReadAt{T}(long)"/> and <see cref="ReadAt(long, Span{byte})"/>. Reading past the end gives zeros.
    /// </summary>
    public sealed class MemoryFileReader : FileReader
    {
        private readonly byte[] _data;

        public MemoryFileReader(byte[] data) : base(null)
        {
            _data = data;
            Reader = new BinaryReader(new MemoryStream(data, false));
        }

        public override string FilePath => null;
        public override long Length => _data.Length;
        public override BinaryReader Reader { get; }

        public override T ReadAt<T>(long offset)
        {
            T value = default;
            ReadAt(offset, MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref value, 1)));

            return value;
        }

        public override void ReadAt(long offset, Span<byte> buffer)
        {
            buffer.Clear();

            if (offset < 0 || offset >= _data.Length)
                return;

            int length = (int)Math.Min(buffer.Length, _data.Length - offset);
            _data.AsSpan((int)offset, length).CopyTo(buffer);
        }
    }
}
