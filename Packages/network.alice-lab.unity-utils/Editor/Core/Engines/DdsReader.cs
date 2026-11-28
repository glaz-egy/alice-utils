using System;
using System.IO;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class DdsReader
    {
        private const uint DdsMagic = 0x20534444; // "DDS "

        public readonly struct DdsTexture
        {
            public readonly int Width;
            public readonly int Height;
            public readonly int MipCount;
            public readonly TextureFormat Format;
            public readonly byte[] PixelData;

            public DdsTexture(int width, int height, int mipCount, TextureFormat format, byte[] pixelData)
            {
                Width = width;
                Height = height;
                MipCount = mipCount;
                Format = format;
                PixelData = pixelData;
            }
        }

        public static DdsTexture Read(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            using var stream = new MemoryStream(file);
            using var reader = new BinaryReader(stream);

            if (reader.ReadUInt32() != DdsMagic)
            {
                throw new InvalidDataException("Not a DDS file: " + path);
            }

            reader.ReadUInt32(); // header size
            reader.ReadUInt32(); // flags
            int height = reader.ReadInt32();
            int width = reader.ReadInt32();
            reader.ReadUInt32(); // pitchOrLinearSize
            reader.ReadUInt32(); // depth
            int mipCount = reader.ReadInt32();
            stream.Seek(11 * 4, SeekOrigin.Current); // reserved1[11]

            reader.ReadUInt32(); // pixel format size
            reader.ReadUInt32(); // pixel format flags
            uint fourCc = reader.ReadUInt32();
            reader.ReadUInt32(); // rgbBitCount
            reader.ReadUInt32(); // rBitMask
            reader.ReadUInt32(); // gBitMask
            reader.ReadUInt32(); // bBitMask
            reader.ReadUInt32(); // aBitMask

            reader.ReadUInt32(); // caps
            reader.ReadUInt32(); // caps2
            reader.ReadUInt32(); // caps3
            reader.ReadUInt32(); // caps4
            reader.ReadUInt32(); // reserved2

            TextureFormat format;
            if (fourCc == FourCc("DX10"))
            {
                uint dxgiFormat = reader.ReadUInt32();
                reader.ReadUInt32(); // resourceDimension
                reader.ReadUInt32(); // miscFlag
                reader.ReadUInt32(); // arraySize
                reader.ReadUInt32(); // miscFlags2
                format = MapDxgiFormat(dxgiFormat);
            }
            else if (fourCc == FourCc("DXT1"))
            {
                format = TextureFormat.DXT1;
            }
            else if (fourCc == FourCc("ATI2"))
            {
                format = TextureFormat.BC5;
            }
            else
            {
                throw new NotSupportedException($"Unsupported DDS FourCC in {path}: 0x{fourCc:X8}");
            }

            long dataStart = stream.Position;
            int dataLength = (int)(file.Length - dataStart);
            var pixelData = new byte[dataLength];
            Array.Copy(file, dataStart, pixelData, 0, dataLength);

            return new DdsTexture(width, height, Mathf.Max(1, mipCount), format, pixelData);
        }

        private static uint FourCc(string code) =>
            (uint)(code[0] | (code[1] << 8) | (code[2] << 16) | (code[3] << 24));

        private static TextureFormat MapDxgiFormat(uint dxgiFormat)
        {
            // DXGI_FORMAT_BC7_UNORM = 98, DXGI_FORMAT_BC7_UNORM_SRGB = 99
            if (dxgiFormat == 98 || dxgiFormat == 99)
            {
                return TextureFormat.BC7;
            }

            throw new NotSupportedException($"Unsupported DXGI format: {dxgiFormat}");
        }
    }
}
