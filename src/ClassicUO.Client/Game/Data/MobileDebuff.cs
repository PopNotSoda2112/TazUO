#nullable enable
using System;
using System.Collections.Generic;
using ClassicUO.IO;

namespace ClassicUO.Game.Data
{
    /// <summary>A harmful effect on a creature, as the Frost and Ember server reports it</summary>
    /// <param name="Graphic">The gump picture to draw</param>
    /// <param name="Ends">The <see cref="Now"/> it ends at, or 0 when it has no set time</param>
    /// <param name="Text">What it is called and does, or empty when the server doesn't say</param>
    public readonly record struct MobileDebuff(ushort Graphic, long Ends, string Text = "")
    {
        /// <summary>The clock the ends are on. Not <see cref="Time.Ticks"/>, which falls behind when the client stalls.</summary>
        public static long Now => Environment.TickCount64;

        /// <summary>Whether it is still running</summary>
        /// <param name="now">The current <see cref="Now"/></param>
        /// <returns>True until its end; always true without a set time.</returns>
        public bool IsActive(long now) => Ends == 0 || Ends > now;

        /// <summary>The countdown to draw</summary>
        /// <param name="now">The current <see cref="Now"/></param>
        /// <returns>Seconds rounded up ("8"), minutes from 100 seconds ("2m"), or empty without a set time.</returns>
        public string TimeLeft(long now)
        {
            if (Ends == 0)
                return string.Empty;

            long seconds = (Ends - now + 999) / 1000;

            return seconds < 100 ? seconds.ToString() : $"{(seconds + 59) / 60}m";
        }

        /// <summary>
        /// Reads the server's list of one creature's effects: a count, then for each a buff icon ID, a gump graphic
        /// used when that ID is 0, and the milliseconds left (0 for no set time). A text for each may follow, in the same order.
        /// </summary>
        /// <param name="reader">The packet, after the creature's serial</param>
        /// <param name="now">The current <see cref="Now"/></param>
        /// <param name="buffGraphics">Buff pictures by position, the first being buff icon 1001</param>
        /// <returns>The effects that have a picture, or null when there are none.</returns>
        public static MobileDebuff[]? ReadList(ref StackDataReader reader, long now, ushort[] buffGraphics)
        {
            const int FIRST_BUFF_ICON = 0x3E9;

            int count = reader.ReadUInt8();
            var listed = new List<MobileDebuff>(count);

            for (int i = 0; i < count && reader.Remaining >= 8; i++)
            {
                int index = reader.ReadUInt16BE() - FIRST_BUFF_ICON;
                ushort graphic = reader.ReadUInt16BE();
                uint left = reader.ReadUInt32BE();

                if (index >= 0)
                    graphic = index < buffGraphics.Length ? buffGraphics[index] : (ushort)0;

                listed.Add(new MobileDebuff(graphic, left == 0 ? 0 : now + left));
            }

            for (int i = 0; i < listed.Count && reader.Remaining >= 2; i++)
            {
                int length = reader.ReadUInt16BE();

                if (length > reader.Remaining)
                    break;

                if (length > 0)
                    listed[i] = listed[i] with { Text = reader.ReadUTF8(length) };
            }

            listed.RemoveAll(debuff => debuff.Graphic == 0);

            return listed.Count == 0 ? null : listed.ToArray();
        }
    }
}
