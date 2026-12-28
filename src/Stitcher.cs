using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ScreenshotScrolly
{
    enum StitchResult { First, Moved, Still, Lost }

    /// <summary>One captured picture plus a hash for every (row, column block).</summary>
    sealed class Frame : IDisposable
    {
        public const int Cols = 24;
        const int IgnoredRight = 24; // a scrollbar usually lives here, so it never takes part in matching

        public readonly Bitmap Image;
        public readonly int Height;
        public readonly uint[] Hash; // [row * Cols + col]; lowest bit is 1 when the block is one flat colour

        public Frame(Bitmap image)
        {
            Image = image;
            Height = image.Height;
            Hash = new uint[Height * Cols];

            BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            int usable = image.Width > IgnoredRight * 4 ? image.Width - IgnoredRight : image.Width;
            byte[] row = new byte[image.Width * 3];
            try
            {
                for (int y = 0; y < Height; y++)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                    for (int c = 0; c < Cols; c++)
                    {
                        int from = usable * c / Cols * 3, to = usable * (c + 1) / Cols * 3;
                        uint h = 2166136261;
                        bool flat = true;
                        for (int i = from; i < to; i++)
                        {
                            h = (h ^ row[i]) * 16777619;
                            if (i >= from + 3 && row[i] != row[i - 3]) flat = false;
                        }
                        Hash[y * Cols + c] = flat ? h | 1u : h & ~1u;
                    }
                }
            }
            finally { image.UnlockBits(data); }
        }

        public bool SameAs(Frame other)
        {
            for (int i = 0; i < Hash.Length; i++)
                if (Hash[i] != other.Hash[i]) return false;
            return true;
        }

        public void Dispose() { Image.Dispose(); }
    }

    /// <summary>Joins overlapping frames of a scrolling area into one tall picture.</summary>
    sealed class Stitcher : IDisposable
    {
        const int Cols = Frame.Cols;

        readonly List<Bitmap> strips = new List<Bitmap>();
        Frame last;
        int position; // canvas row where the top of the last frame sits
        int end;      // canvas rows already filled

        public int LastShift { get; private set; }
        public int TotalHeight { get { return last == null ? 0 : position + last.Height; } }

        /// <summary>Takes ownership of the frame. expected is the likely shift in pixels, or 0.</summary>
        public StitchResult Add(Frame next, int expected)
        {
            if (last == null) { last = next; return StitchResult.First; }

            int shift = FindShift(last, next, expected);
            if (shift <= 0)
            {
                next.Dispose();
                return shift == 0 ? StitchResult.Still : StitchResult.Lost;
            }

            int bottom = next.Height - FixedBottom(last, next, shift);
            if (strips.Count == 0) Fill(last, bottom);
            position += shift;
            Fill(next, bottom);
            last.Dispose();
            last = next;
            LastShift = shift;
            return StitchResult.Moved;
        }

        public Bitmap Finish()
        {
            Fill(last, last.Height);
            var result = new Bitmap(last.Image.Width, end, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                int y = 0;
                foreach (Bitmap s in strips)
                {
                    g.DrawImage(s, new Rectangle(0, y, s.Width, s.Height), 0, 0, s.Width, s.Height, GraphicsUnit.Pixel);
                    y += s.Height;
                }
            }
            return result;
        }

        // Copies the frame rows that are not on the canvas yet, down to frame row "bottom".
        void Fill(Frame f, int bottom)
        {
            int top = end - position;
            if (bottom <= top) return;
            strips.Add(f.Image.Clone(new Rectangle(0, top, f.Image.Width, bottom - top), PixelFormat.Format24bppRgb));
            end = position + bottom;
        }

        // Returns the shift in pixels, 0 when nothing scrolled, -1 when the frames cannot be matched.
        static int FindShift(Frame a, Frame b, int expected)
        {
            int h = a.Height;
            var rows = new List<int>();    // blocks of b that differ from a at the same place;
            var cols = new List<int>();    // fixed headers and side menus drop out here
            int changed = 0, total = 0;
            for (int y = 0; y < h; y++)
                for (int c = 0; c < Cols; c++)
                {
                    int i = y * Cols + c, w = Weight(b.Hash[i]);
                    total += w;
                    if (a.Hash[i] == b.Hash[i]) continue;
                    changed += w;
                    rows.Add(y);
                    cols.Add(c);
                }
            if (changed == 0) return 0;

            int best = 0, bestScore = 0;
            int max = h * 9 / 10;
            bool accident = false;
            for (int d = 1; d <= max; d++)
            {
                int hit, seen;
                Compare(a, b, rows, cols, d, out hit, out seen);
                int score = hit * 2 - seen;
                if (score < 20) continue;
                // A real match has much more in common; a few equal rows can also meet by accident after a jump.
                if (hit * 8 < changed || score * 25 < changed) { accident = true; continue; }
                if (d == expected && hit >= 40 && hit * 10 >= seen * 9) return d; // settles repeating content
                if (score > bestScore) { bestScore = score; best = d; }
            }
            if (best > 0) return best;
            return !accident && changed * 5 < total ? 0 : -1; // small change = only an animation moved
        }

        static void Compare(Frame a, Frame b, List<int> rows, List<int> cols, int d, out int hit, out int seen)
        {
            hit = 0; seen = 0;
            int limit = a.Height - d;
            for (int k = 0; k < rows.Count && rows[k] < limit; k++)
            {
                uint v = b.Hash[rows[k] * Cols + cols[k]];
                int w = Weight(v);
                seen += w;
                if (a.Hash[(rows[k] + d) * Cols + cols[k]] == v) hit += w;
            }
        }

        static int Weight(uint hash) { return (hash & 1) == 1 ? 1 : 4; }

        // Height of the bottom part that stays in place (sticky footer, chat bubble), so it is only drawn once.
        static int FixedBottom(Frame a, Frame b, int shift)
        {
            int h = a.Height, limit = h * 65 / 100;
            int top = h;
            while (top > limit && RowSame(a, b, top - 1)) top--;
            if (!HasFixedDetail(a, b, limit, shift) && !HasFixedDetail(a, b, limit - 1, shift)) // otherwise it is a side menu
                for (int y = limit + 1; y < top; y++)
                    if (HasFixedDetail(a, b, y, shift)) { top = y; break; }
            while (top > limit && RowSame(a, b, top - 1)) top--;
            return h - top;
        }

        static bool RowSame(Frame a, Frame b, int y)
        {
            for (int c = 0; c < Cols; c++)
                if (a.Hash[y * Cols + c] != b.Hash[y * Cols + c]) return false;
            return true;
        }

        static bool HasFixedDetail(Frame a, Frame b, int y, int shift)
        {
            for (int c = 0; c < Cols; c++)
            {
                uint v = b.Hash[y * Cols + c];
                if (Weight(v) == 1 || a.Hash[y * Cols + c] != v) continue;
                // A vertical line looks the same at every row, so it does not count as fixed.
                if (y - shift >= 0 && b.Hash[(y - shift) * Cols + c] == v) continue;
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            foreach (Bitmap s in strips) s.Dispose();
            if (last != null) last.Dispose();
        }
    }
}
