using System;
using System.IO;
using UnityEngine;

namespace network.alicelab.unityutils.editor
{
    internal static class AstcFileReader
    {
        public readonly struct AstcTexture
        {
            public readonly int Width;
            public readonly int Height;
            public readonly int BlockX;
            public readonly int BlockY;
            public readonly byte[] PixelData;

            public AstcTexture(int width, int height, int blockX, int blockY, byte[] pixelData)
            {
                Width = width;
                Height = height;
                BlockX = blockX;
                BlockY = blockY;
                PixelData = pixelData;
            }
        }

        public static AstcTexture Read(string path)
        {
            byte[] file = File.ReadAllBytes(path);
            if (file.Length < 16 || file[0] != 0x13 || file[1] != 0xAB || file[2] != 0xA1 || file[3] != 0x5C)
            {
                throw new InvalidDataException("Not a valid .astc file: " + path);
            }

            int blockX = file[4];
            int blockY = file[5];
            int width = file[7] | (file[8] << 8) | (file[9] << 16);
            int height = file[10] | (file[11] << 8) | (file[12] << 16);

            var pixelData = new byte[file.Length - 16];
            Array.Copy(file, 16, pixelData, 0, pixelData.Length);

            return new AstcTexture(width, height, blockX, blockY, pixelData);
        }

        public static TextureFormat MapToUnityFormat(int blockX, int blockY)
        {
            if (blockX == 4 && blockY == 4) return TextureFormat.ASTC_4x4;
            if (blockX == 6 && blockY == 6) return TextureFormat.ASTC_6x6;
            if (blockX == 8 && blockY == 8) return TextureFormat.ASTC_8x8;

            throw new NotSupportedException($"Unsupported ASTC block size {blockX}x{blockY}");
        }
    }
}
