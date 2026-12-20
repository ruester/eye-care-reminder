using System;
using System.Linq;
using System.Text;
using Xunit;

namespace EyeCareReminder.Tests
{
    /// <summary>Same cases as src/linux/tests/test_edid.py.</summary>
    public class EdidTests
    {
        /// <summary>A 128-byte EDID with the given vendor code, product code and serial numbers.</summary>
        private static byte[] MakeEdid(string vendor = "DEL", int product = 0x4123, uint serialNumber = 0, string serialText = null)
        {
            var data = new byte[128];
            new byte[] { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 }.CopyTo(data, 0);
            int code = vendor.Aggregate(0, (sum, letter) => (sum << 5) | (letter - 'A' + 1));
            data[8] = (byte)(code >> 8);
            data[9] = (byte)code;
            data[10] = (byte)product;
            data[11] = (byte)(product >> 8);
            BitConverter.GetBytes(serialNumber).CopyTo(data, 12);
            // Descriptors: the monitor name first, then the serial number (if any).
            Descriptor(0xFC, "DELL U2720Q").CopyTo(data, 54);
            if (serialText != null)
            {
                Descriptor(0xFF, serialText).CopyTo(data, 72);
            }
            return data;
        }

        private static byte[] Descriptor(byte type, string text) =>
            new byte[] { 0, 0, 0, type, 0 }.Concat(Encoding.ASCII.GetBytes((text + "\n").PadRight(13))).ToArray();

        [Fact]
        public void VendorProductAndSerialText() =>
            Assert.Equal("DEL4123-7Y2KX13", Edid.Identify(MakeEdid(serialNumber: 0x12345678, serialText: "7Y2KX13")));

        [Fact]
        public void NumericSerialWithoutSerialText()
        {
            Assert.Equal("DEL4123-12345678", Edid.Identify(MakeEdid(serialNumber: 0x12345678)));
            Assert.Equal("GSM5B7F-0000ABCD", Edid.Identify(MakeEdid("GSM", 0x5B7F, 0xABCD)));
        }

        [Fact]
        public void WithoutSerial()
        {
            Assert.Equal("AOC2402", Edid.Identify(MakeEdid("AOC", 0x2402)));
            Assert.Equal("AOC2402", Edid.Identify(MakeEdid("AOC", 0x2402, 0x01010101)));
            Assert.Equal("AOC2402", Edid.Identify(MakeEdid("AOC", 0x2402, serialText: "")));
        }

        [Fact]
        public void Invalid()
        {
            var valid = MakeEdid();
            Assert.Null(Edid.Identify(null));
            Assert.Null(Edid.Identify(new byte[0]));
            Assert.Null(Edid.Identify(valid.Take(127).ToArray()));
            Assert.Null(Edid.Identify(new byte[128]));
            var badVendor = (byte[])valid.Clone();
            badVendor[8] = badVendor[9] = 0; // vendor letters out of range
            Assert.Null(Edid.Identify(badVendor));
        }

        [Fact]
        public void LongerEdidWithExtensionBlocks() =>
            Assert.Equal("DEL4123-12345678", Edid.Identify(MakeEdid(serialNumber: 0x12345678).Concat(new byte[128]).ToArray()));
    }
}
