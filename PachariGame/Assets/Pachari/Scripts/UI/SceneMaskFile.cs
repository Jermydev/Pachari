using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Unity.Collections;
using UnityEngine;

namespace Pachari.UI
{
    /// <summary>
    /// What a living picture needs besides the picture, in one small packed file (Resources/Pachari/Scenes/....bytes): the mask, and behind it
    /// the picture of what is behind the pieces. As textures of the build they would lie there unpacked, 127 MB for all of them.
    /// Unpacking takes a few hundredths of a second, so it is done beside the game, on another thread, into memory the game's own rubbish
    /// collection never sees. SceneMaskPainter writes the files.
    /// </summary>
    public sealed class SceneMaskFile : IDisposable
    {
        public const string Ending = ".bytes";
        private const int Channels = 4;
        private static readonly byte[] Mark = { (byte)'P', (byte)'S', (byte)'M', 1 };

        /// <summary>How a row of one colour is written down: as it is, as the difference to the pixel on its left, or to the one in the row before.</summary>
        private enum Row : byte { Plain, Left, Before }

        /// <summary>What the file was painted from (SceneMaskPainter.Stamp).</summary>
        public string Stamp { get; private set; }
        public Vector2Int MaskSize { get; private set; }
        /// <summary>Zero for a picture without pieces.</summary>
        public Vector2Int BehindSize { get; private set; }
        /// <summary>Red, green, blue and alpha of each pixel, row by row from the bottom, as Unity counts them.</summary>
        public NativeArray<byte> Mask => mask;
        public NativeArray<byte> Behind => behind;
        private NativeArray<byte> mask, behind;

        private SceneMaskFile() { }

        /// <summary>Works on any thread. The one who gets it has to dispose it.</summary>
        public static SceneMaskFile Unpack(byte[] packed)
        {
            var file = new SceneMaskFile();
            try
            {
                using var reader = new BinaryReader(new MemoryStream(packed, false), Encoding.UTF8);
                foreach (byte sign in Mark) if (reader.ReadByte() != sign) throw new InvalidDataException("not a scene mask, or one of another version");
                file.Stamp = reader.ReadString();
                file.MaskSize = new Vector2Int(reader.ReadUInt16(), reader.ReadUInt16());
                file.BehindSize = new Vector2Int(reader.ReadUInt16(), reader.ReadUInt16());
                file.mask = Unpack(reader, file.MaskSize);
                if (file.BehindSize.x > 0) file.behind = Unpack(reader, file.BehindSize);
                return file;
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        private static NativeArray<byte> Unpack(BinaryReader reader, Vector2Int size)
        {
            var pixels = new NativeArray<byte>(size.x * size.y * Channels, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            try
            {
                byte[] row = new byte[size.x], before = new byte[size.x];
                for (int channel = 0; channel < Channels; channel++)
                {
                    var how = (Row)reader.ReadByte();
                    int length = reader.ReadInt32();
                    long next = reader.BaseStream.Position + length;
                    using (var colour = new DeflateStream(reader.BaseStream, CompressionMode.Decompress, true))
                    {
                        Array.Clear(before, 0, before.Length);
                        for (int y = 0; y < size.y; y++)
                        {
                            for (int got = 0; got < row.Length;)
                            {
                                int more = colour.Read(row, got, row.Length - got);
                                if (more <= 0) throw new EndOfStreamException("the scene mask ends too early");
                                got += more;
                            }
                            if (how == Row.Left) for (int x = 1; x < row.Length; x++) row[x] += row[x - 1];
                            else if (how == Row.Before) for (int x = 0; x < row.Length; x++) row[x] += before[x];
                            var into = pixels.AsSpan().Slice(y * size.x * Channels, size.x * Channels);
                            for (int x = 0, at = channel; x < row.Length; x++, at += Channels) into[at] = row[x];
                            (row, before) = (before, row);
                        }
                    }
                    reader.BaseStream.Position = next;
                }
                return pixels;
            }
            catch
            {
                pixels.Dispose();
                throw;
            }
        }

        /// <summary>The file for a mask and what is behind (null without pieces). Rows from the bottom. The same pictures always give the same file.</summary>
        public static byte[] Pack(string stamp, Color32[] mask, int maskWidth, Color32[] behind, int behindWidth)
        {
            var file = new MemoryStream();
            using var writer = new BinaryWriter(file, Encoding.UTF8);
            writer.Write(Mark);
            writer.Write(stamp);
            writer.Write((ushort)maskWidth);
            writer.Write((ushort)(mask.Length / maskWidth));
            writer.Write((ushort)(behind == null ? 0 : behindWidth));
            writer.Write((ushort)(behind == null ? 0 : behind.Length / behindWidth));
            Pack(writer, mask, maskWidth);
            if (behind != null) Pack(writer, behind, behindWidth);
            writer.Flush();
            return file.ToArray();
        }

        private static void Pack(BinaryWriter writer, Color32[] pixels, int width)
        {
            for (int channel = 0; channel < Channels; channel++)
            {
                byte[] best = null;
                var how = Row.Plain;
                foreach (var way in new[] { Row.Plain, Row.Left, Row.Before })
                {
                    var plain = new byte[pixels.Length];
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        int from = way == Row.Left && i % width > 0 ? i - 1 : way == Row.Before && i >= width ? i - width : -1;
                        plain[i] = (byte)(pixels[i][channel] - (from < 0 ? 0 : pixels[from][channel]));
                    }
                    var small = new MemoryStream();
                    using (var deflate = new DeflateStream(small, System.IO.Compression.CompressionLevel.Optimal, true)) deflate.Write(plain, 0, plain.Length);
                    if (best != null && small.Length >= best.Length) continue;
                    (best, how) = (small.ToArray(), way);
                }
                writer.Write((byte)how);
                writer.Write(best.Length);
                writer.Write(best);
            }
        }

        public void Dispose()
        {
            if (mask.IsCreated) mask.Dispose();
            if (behind.IsCreated) behind.Dispose();
        }
    }
}
