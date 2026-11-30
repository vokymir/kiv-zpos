using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;

namespace Core.IO
{
    public static class PngExporter
    {
        /// <summary>
        /// Normalizes a 2D scalar grid to [0, 255] and writes it as an 8-bit grayscale PNG.
        /// Indexed as map[x][y].
        /// </summary>
        public static void SaveGrayscale(double[][] map, string path)
        {
            if (map.Length == 0 || map[0].Length == 0)
                throw new ArgumentException("Map dimensions must be non-zero.", nameof(map));

            int width = map.Length;
            int height = map[0].Length;

            double max = 0.0;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                    max = Math.Max(max, map[x][y]);
            }

            byte[] raw = new byte[height * (width + 1)];
            for (int y = 0; y < height; y++)
            {
                int rowOffset = y * (width + 1);
                raw[rowOffset] = 0; // PNG filter type: None

                for (int x = 0; x < width; x++)
                {
                    int v = max > 0.0 ? (int)(255.0 * map[x][y] / max) : 0;
                    raw[rowOffset + 1 + x] = (byte)Math.Clamp(v, 0, 255);
                }
            }

            byte[] compressed;
            using (var compressedStream = new MemoryStream())
            {
                using (var zlib = new ZLibStream(compressedStream, CompressionLevel.Optimal, leaveOpen: true))
                    zlib.Write(raw, 0, raw.Length);
                compressed = compressedStream.ToArray();
            }

            using var fs = File.Create(path);
            fs.Write([137, 80, 78, 71, 13, 10, 26, 10]);

            byte[] ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
            ihdr[8] = 8; // 8-bit depth
            ihdr[9] = 0; // Grayscale

            WriteChunk(fs, "IHDR"u8, ihdr);
            WriteChunk(fs, "IDAT"u8, compressed);
            WriteChunk(fs, "IEND"u8, []);
        }

        private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            Span<byte> lenBytes = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
            stream.Write(lenBytes);
            stream.Write(type);
            stream.Write(data);

            uint crc = 0xFFFFFFFFu;
            crc = UpdateCrc32(crc, type);
            crc = UpdateCrc32(crc, data);
            crc ^= 0xFFFFFFFFu;

            Span<byte> crcBytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
            stream.Write(crcBytes);
        }

        private static uint UpdateCrc32(uint crc, ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int b = 0; b < 8; b++)
                    crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return crc;
        }
    }
}