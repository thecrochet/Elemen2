using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace Elemento.Cinematics
{
    // The baked pictures of one video (or image) shot: small colour grids, packed in pieces of about one second.
    // Only the piece being played is unpacked, so a long film uses little memory.
    //
    // FILE: "CVF1", columns, rows, fps, number of frames, frames per piece, colour bits, then where each piece starts, then the pieces.
    public class CodeVisualFrames
    {
        public int Columns { get; private set; }
        public int Rows { get; private set; }
        public int Count { get; private set; }
        public float Fps { get; private set; }
        public float Seconds => Fps > 0f ? Count / Fps : 0f;

        private const int Header = 32;

        private byte[] _file;
        private int _perPiece;
        private int _bitsR, _bitsG, _bitsB;
        private int[] _starts;
        private byte[] _piece;       // the unpacked piece
        private int _pieceIndex = -1;
        private readonly byte[] _wide = new byte[256 * 3];   // small number -> 0..255, for each colour

        // returns null when the file is not a Code-Visual frames file
        public static CodeVisualFrames Open(byte[] file)
        {
            if (file == null || file.Length < Header || file[0] != 'C' || file[1] != 'V' || file[2] != 'F' || file[3] != '1') return null;

            var f = new CodeVisualFrames
            {
                _file = file,
                Columns = BitConverter.ToInt32(file, 4),
                Rows = BitConverter.ToInt32(file, 8),
                Fps = BitConverter.ToSingle(file, 12),
                Count = BitConverter.ToInt32(file, 16),
                _perPiece = BitConverter.ToInt32(file, 20),
                _bitsR = file[24], _bitsG = file[25], _bitsB = file[26]
            };
            if (f.Count < 1 || f._perPiece < 1 || f.Columns < 1 || f.Rows < 1) return null;

            int pieces = (f.Count + f._perPiece - 1) / f._perPiece;
            if (file.Length < Header + (pieces + 1) * 4) return null;
            f._starts = new int[pieces + 1];
            for (int i = 0; i <= pieces; i++) f._starts[i] = BitConverter.ToInt32(file, Header + i * 4);
            if (f._starts[pieces] > file.Length) return null;

            f._piece = new byte[f._perPiece * f.Columns * f.Rows * 3];
            f.FillWide(0, f._bitsR);
            f.FillWide(256, f._bitsG);
            f.FillWide(512, f._bitsB);
            return f;
        }

        private void FillWide(int offset, int bits)
        {
            int max = (1 << bits) - 1;
            for (int i = 0; i < 256; i++) _wide[offset + i] = (byte)(Math.Min(i, max) * 255 / max);
        }

        // writes one frame as RGBA (4 bytes per pixel, first row = top)
        public void Read(int frame, byte[] rgba)
        {
            frame = Math.Max(0, Math.Min(Count - 1, frame));
            int piece = frame / _perPiece;
            if (piece != _pieceIndex) Unpack(piece);

            int cells = Columns * Rows;
            int at = (frame - piece * _perPiece) * cells * 3;
            for (int i = 0, o = 0; i < cells; i++, o += 4)
            {
                rgba[o] = _wide[_piece[at + i]];
                rgba[o + 1] = _wide[256 + _piece[at + cells + i]];
                rgba[o + 2] = _wide[512 + _piece[at + cells * 2 + i]];
                rgba[o + 3] = 255;
            }
        }

        private void Unpack(int piece)
        {
            int frames = Math.Min(_perPiece, Count - piece * _perPiece);
            int size = Columns * Rows * 3;
            int total = frames * size;

            using (var packed = new MemoryStream(_file, _starts[piece], _starts[piece + 1] - _starts[piece], false))
            using (var stream = new DeflateStream(packed, CompressionMode.Decompress))
            {
                int read = 0;
                while (read < total)
                {
                    int n = stream.Read(_piece, read, total - read);
                    if (n <= 0) break;
                    read += n;
                }
            }

            // each frame was saved as "what changed since the one before"
            for (int i = size; i < total; i++) _piece[i] = (byte)(_piece[i] + _piece[i - size]);
            _pieceIndex = piece;
        }

        // ------------------------------------------------------------------
        // WRITE (used by the bake in the Editor)
        // ------------------------------------------------------------------
        // frames: RGB, 3 bytes per pixel, first row = top. light = fewer colour steps, smaller file.
        public static byte[] Pack(List<byte[]> frames, int columns, int rows, float fps, bool light)
        {
            int[] bits = light ? new[] { 4, 5, 4 } : new[] { 5, 6, 5 };
            int cells = columns * rows;
            int perPiece = Math.Max(1, (int)Math.Round(fps * 1f));
            int pieces = (frames.Count + perPiece - 1) / perPiece;
            var starts = new int[pieces + 1];
            var body = new MemoryStream();
            int first = Header + (pieces + 1) * 4;

            var now = new byte[cells * 3];
            var before = new byte[cells * 3];
            var delta = new byte[cells * 3];

            for (int p = 0; p < pieces; p++)
            {
                starts[p] = first + (int)body.Length;
                using (var stream = new DeflateStream(body, CompressionLevel.Optimal, true))
                {
                    for (int k = p * perPiece; k < Math.Min(frames.Count, (p + 1) * perPiece); k++)
                    {
                        byte[] rgb = frames[k];
                        for (int ch = 0; ch < 3; ch++)
                        {
                            int max = (1 << bits[ch]) - 1;
                            float keep = 0.8f * 256f / (max + 1);
                            for (int i = 0; i < cells; i++)
                            {
                                int value = rgb[i * 3 + ch];
                                int at = ch * cells + i;
                                int q = (value * max + 127) / 255;
                                // tiny changes are video noise: keep the old value, the file gets much smaller
                                if (k > 0 && Math.Abs(value - before[at] * 255f / max) < keep) q = before[at];
                                now[at] = (byte)q;
                                delta[at] = k == p * perPiece ? (byte)q : (byte)(q - before[at]);
                            }
                        }
                        stream.Write(delta, 0, delta.Length);
                        byte[] swap = before; before = now; now = swap;
                    }
                }
            }
            starts[pieces] = first + (int)body.Length;

            var file = new MemoryStream();
            var w = new BinaryWriter(file);
            w.Write((byte)'C'); w.Write((byte)'V'); w.Write((byte)'F'); w.Write((byte)'1');
            w.Write(columns); w.Write(rows); w.Write(fps); w.Write(frames.Count); w.Write(perPiece);
            w.Write((byte)bits[0]); w.Write((byte)bits[1]); w.Write((byte)bits[2]); w.Write((byte)0);
            w.Write(0);
            foreach (int s in starts) w.Write(s);
            body.WriteTo(file);
            w.Flush();
            return file.ToArray();
        }

        // Shrinks one picture to the grid. 'pixels' = RGB, 3 bytes per pixel, first row = top.
        // Same idea as the HTML: 2 x 2 points in each cell, then the brightest (maxPool) or the average.
        public static byte[] Shrink(byte[] pixels, int width, int height, int columns, int rows, bool maxPool)
        {
            var grid = new byte[columns * rows * 3];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                float best = -1f, sumR = 0f, sumG = 0f, sumB = 0f;
                int o = (r * columns + c) * 3;
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    int x0 = (c * 2 + dx) * width / (columns * 2), x1 = Math.Max(x0 + 1, (c * 2 + dx + 1) * width / (columns * 2));
                    int y0 = (r * 2 + dy) * height / (rows * 2), y1 = Math.Max(y0 + 1, (r * 2 + dy + 1) * height / (rows * 2));
                    int red = 0, green = 0, blue = 0, n = 0;
                    for (int y = y0; y < y1 && y < height; y++)
                    for (int x = x0; x < x1 && x < width; x++)
                    {
                        int i = (y * width + x) * 3;
                        red += pixels[i]; green += pixels[i + 1]; blue += pixels[i + 2]; n++;
                    }
                    if (n == 0) continue;
                    float fr = red / (float)n, fg = green / (float)n, fb = blue / (float)n;
                    sumR += fr; sumG += fg; sumB += fb;
                    float lum = 0.299f * fr + 0.587f * fg + 0.114f * fb;
                    if (lum <= best) continue;
                    best = lum;
                    grid[o] = (byte)(fr + 0.5f); grid[o + 1] = (byte)(fg + 0.5f); grid[o + 2] = (byte)(fb + 0.5f);
                }
                if (maxPool) continue;
                grid[o] = (byte)(sumR / 4f + 0.5f); grid[o + 1] = (byte)(sumG / 4f + 0.5f); grid[o + 2] = (byte)(sumB / 4f + 0.5f);
            }
            return grid;
        }
    }
}
