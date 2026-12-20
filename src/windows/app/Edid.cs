using System.Text;

namespace EyeCareReminder
{
    /// <summary>
    /// Monitor identity from its EDID (same rules as the Linux app's edid.py): the PNP vendor
    /// code and the product code ("DEL4123"), followed by "-" and the serial number if the EDID
    /// has one ("DEL4123-7Y2KX13"): the serial number descriptor, else the numeric serial
    /// number. It identifies the monitor itself, whichever port it is plugged into.
    /// </summary>
    internal static class Edid
    {
        public const int Length = 128;
        private static readonly byte[] Header = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 };
        private static readonly int[] Descriptors = { 54, 72, 90, 108 };
        private const byte SerialDescriptor = 0xFF;

        /// <summary>The id of an EDID, or null if it isn't one.</summary>
        public static string Identify(byte[] data)
        {
            if (data == null || data.Length < Length)
            {
                return null;
            }
            for (int i = 0; i < Header.Length; i++)
            {
                if (data[i] != Header[i])
                {
                    return null;
                }
            }
            int vendor = (data[8] << 8) | data[9];
            var id = new StringBuilder();
            foreach (int shift in new[] { 10, 5, 0 })
            {
                int letter = (vendor >> shift) & 0x1F;
                if (letter < 1 || letter > 26)
                {
                    return null;
                }
                id.Append((char)('A' + letter - 1));
            }
            id.Append((data[10] | (data[11] << 8)).ToString("X4"));
            string serial = Serial(data);
            return serial.Length > 0 ? id + "-" + serial : id.ToString();
        }

        private static string Serial(byte[] data)
        {
            foreach (int offset in Descriptors)
            {
                if (data[offset] == 0 && data[offset + 1] == 0 && data[offset + 2] == 0 && data[offset + 3] == SerialDescriptor)
                {
                    var text = new StringBuilder();
                    for (int i = offset + 5; i < offset + 18; i++)
                    {
                        if (data[i] > 0x20 && data[i] < 0x7F)
                        {
                            text.Append((char)data[i]);
                        }
                    }
                    if (text.Length > 0)
                    {
                        return text.ToString();
                    }
                }
            }
            uint number = (uint)(data[12] | (data[13] << 8) | (data[14] << 16) | (data[15] << 24));
            return number == 0 || number == 0x01010101 ? "" : number.ToString("X8");
        }
    }
}
