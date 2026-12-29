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

        Outline outline;

        public Outline Outline { get { return outline ?? (outline = new Outline(Image)); } }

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

        public const int EdgeMargin = IgnoredRight;
    }

    /// <summary>
    /// Finds the shift from the outlines of text and pictures only, so changes of the background do not matter:
    /// a background that stays in place behind the content, or a row that changes its colour under the mouse.
    /// </summary>
    sealed class Outline
    {
        const int Contrast = 14, MinEdges = 300, MinRows = 150, MinStatic = 6;

        readonly ulong[] bits; // one bit per pixel: the brightness changes sharply here
        readonly int words, height;

        public Outline(Bitmap image)
        {
            height = image.Height;
            int width = image.Width - (image.Width > Frame.EdgeMargin * 4 ? Frame.EdgeMargin : 0);
            words = (width + 63) / 64;
            bits = new ulong[height * words];
            BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            byte[] row = new byte[image.Width * 3];
            try
            {
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                    int before = row[0] + 2 * row[1] + row[2];
                    for (int x = 1; x < width; x++)
                    {
                        int light = row[x * 3] + 2 * row[x * 3 + 1] + row[x * 3 + 2];
                        if (Math.Abs(light - before) > Contrast * 4) bits[y * words + x / 64] |= 1UL << (x % 64);
                        before = light;
                    }
                }
            }
            finally { image.UnlockBits(data); }
        }

        /// <summary>Returns the shift in pixels, or 0 when there is no clear one.</summary>
        public static int FindShift(Outline a, Outline b)
        {
            int h = a.height, words = a.words, max = h * 7 / 10;
            int top = 0; // height of a sticky header: it covers content, so nothing can be compared there
            while (top < h / 2 && RowSame(a, b, top)) top++;
            if (h - top < MinRows * 2) return 0; // a small area shows too few lines to be sure
            // What did not move (side menu, vertical lines) cannot tell the shift.
            var from = new ulong[a.bits.Length];
            var to = new ulong[a.bits.Length];
            var fromRow = new int[h + 1]; // edges above every row
            var toRow = new int[h + 1];
            for (int y = 0; y < h; y++)
            {
                int m = 0, n = 0;
                for (int i = y * words; y >= top && i < (y + 1) * words; i++)
                {
                    if (a.bits[i] == b.bits[i]) continue;
                    m += Count(from[i] = a.bits[i]);
                    n += Count(to[i] = b.bits[i]);
                }
                fromRow[y + 1] = fromRow[y] + m;
                toRow[y + 1] = toRow[y] + n;
            }

            int all = 0;
            foreach (ulong v in b.bits) all += Count(v);
            if (toRow[h] * 3 < all) return 0; // most of it stays in place: only an animation moved

            int best = 0;
            double bestScore = 0;
            var scores = new double[h];
            max = Math.Min(max, h - top - MinRows); // a few equal text lines are not enough
            for (int d = 1; d <= max; d++)
            {
                int seen = fromRow[h] - fromRow[Math.Min(h, top + d)] + toRow[h - d];
                if (seen < MinEdges * 2 || seen * 4 < fromRow[h] + toRow[h]) continue; // too little to compare
                int hit = 0;
                for (int i = 0, k = d * words; k < from.Length; i++, k++)
                    if (to[i] != 0) hit += Count(from[k] & to[i]);
                scores[d] = 2.0 * hit / seen;
                if (scores[d] > bestScore) { bestScore = scores[d]; best = d; }
            }
            if (bestScore < 0.5) return 0;
            for (int d = 1; d <= max; d++) // repeating content fits at more than one place
                if (Math.Abs(d - best) > 2 && scores[d] > bestScore * 0.85 && 1 - scores[d] < (1 - bestScore) * 2 + 0.01) return 0;
            return best;
        }

        /// <summary>Height of a part at the bottom that stays in place, such as a sticky footer or a chat bubble.</summary>
        public static int FixedBottom(Outline a, Outline b, int shift)
        {
            int h = a.height, limit = h * 65 / 100;
            if (HasFixed(a, b, limit - 40, limit, shift, MinStatic)) return 0; // a side menu reaches further up
            for (int y = limit; y < h; y++)
                if (HasFixed(a, b, y, y + 1, shift, MinStatic))
                {
                    while (y > limit && HasFixed(a, b, y - 1, y, shift, 1)) y--; // up to the top of its border
                    return h - y;
                }
            return 0;
        }

        static bool RowSame(Outline a, Outline b, int y)
        {
            for (int i = y * a.words; i < (y + 1) * a.words; i++)
                if (a.bits[i] != b.bits[i]) return false;
            return true;
        }

        static bool HasFixed(Outline a, Outline b, int from, int to, int shift, int edges)
        {
            for (int y = Math.Max(from, shift); y < to; y++)
                for (int c = 0; c < a.words; c++)
                {
                    ulong v = b.bits[y * a.words + c];
                    // A vertical line looks the same at every row, so it does not count as fixed.
                    if (a.bits[y * a.words + c] == v && b.bits[(y - shift) * a.words + c] != v && Count(v) >= edges) return true;
                }
            return false;
        }

        static int Count(ulong v)
        {
            if (v == 0) return 0;
            v -= (v >> 1) & 0x5555555555555555UL;
            v = (v & 0x3333333333333333UL) + ((v >> 2) & 0x3333333333333333UL);
            return (int)((((v + (v >> 4)) & 0x0F0F0F0F0F0F0F0FUL) * 0x0101010101010101UL) >> 56);
        }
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
            int moved = last.SameAs(next) ? 0 : Outline.FindShift(last.Outline, next.Outline);
            if (shift > 0 && moved > 0) shift = moved; // in a list with similar rows the blocks can fit better at a wrong place
            if (shift <= 0)
            {
                if (moved > 0 && Join(next, moved, next.Height - Outline.FixedBottom(last.Outline, next.Outline, moved))) return StitchResult.Moved;
                next.Dispose();
                return shift == 0 ? StitchResult.Still : StitchResult.Lost;
            }

            int hidden = FixedTop(last, next, shift);
            int bottom = next.Height - FixedBottom(last, next, shift, hidden);
            // Rows of the last frame above "gone" are not visible in the next one: scrolled out or under a sticky header.
            int gone = shift + hidden, filled = strips.Count == 0 ? bottom : end - position;
            if (filled < gone)
            {
                if (bottom < gone && !OnlyScrolled(last, next, gone, shift)) { next.Dispose(); return StitchResult.Lost; }
                Fill(last, gone);
            }
            else if (strips.Count == 0) Fill(last, bottom);
            Append(next, shift, bottom);
            return StitchResult.Moved;
        }

        // For a shift found by outline. The rows above "bottom" are complete in both frames.
        bool Join(Frame next, int shift, int bottom)
        {
            if (strips.Count == 0) Fill(last, bottom);
            if (end - position < shift) return false;
            Blend(next, end - position - shift);
            Append(next, shift, bottom);
            return true;
        }

        // Fades the last rows of the canvas into the next frame, so the background has no hard line at every step.
        void Blend(Frame next, int bottom)
        {
            Bitmap strip = strips[strips.Count - 1];
            int rows = Math.Min(Math.Min(200, strip.Height), bottom - next.Height / 5); // the top of the frame may hold a header
            if (rows < 2) return;
            var part = new Rectangle(0, 0, strip.Width, rows);
            part.Y = strip.Height - rows;
            BitmapData to = strip.LockBits(part, ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
            part.Y = bottom - rows;
            BitmapData from = next.Image.LockBits(part, ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            byte[] x = new byte[strip.Width * 3], y = new byte[x.Length];
            for (int i = 0; i < rows; i++)
            {
                var target = new IntPtr(to.Scan0.ToInt64() + (long)i * to.Stride);
                Marshal.Copy(target, x, 0, x.Length);
                Marshal.Copy(new IntPtr(from.Scan0.ToInt64() + (long)i * from.Stride), y, 0, y.Length);
                for (int k = 0; k < x.Length; k++) x[k] = (byte)((x[k] * (rows - i) + y[k] * i) / rows);
                Marshal.Copy(x, 0, target, x.Length);
            }
            strip.UnlockBits(to);
            next.Image.UnlockBits(from);
        }

        void Append(Frame next, int shift, int bottom)
        {
            position += shift;
            Fill(next, bottom);
            last.Dispose();
            last = next;
            LastShift = shift;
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
            int footer = h; // rows from here on stay in place, so scrolled rows cannot be found there
            while (footer > 0 && RowSame(a, b, footer - 1)) footer--;
            bool accident = false;
            for (int d = 1; d <= max; d++)
            {
                int hit, seen;
                Compare(a, b, rows, cols, d, footer, out hit, out seen);
                int score = hit * 2 - seen;
                if (score < 20) continue;
                // In a real match nearly everything is equal. After a jump about half can be equal by accident.
                // With little to compare, as in a small area, a few equal text lines are enough for that, so be stricter.
                if (hit * 8 < changed || hit * 10 < seen * (seen < 1200 ? 9 : 6)) { accident = true; continue; }
                if (d == expected && hit >= 40 && hit * 10 >= seen * 9) return d; // settles repeating content
                if (score > bestScore) { bestScore = score; best = d; }
            }
            if (best > 0) return best;
            return !accident && changed * 5 < total ? 0 : -1; // small change = only an animation moved
        }

        static void Compare(Frame a, Frame b, List<int> rows, List<int> cols, int d, int footer, out int hit, out int seen)
        {
            hit = 0; seen = 0;
            int limit = footer - d;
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
        static int FixedBottom(Frame a, Frame b, int shift, int hidden)
        {
            int h = a.Height, limit = h * 65 / 100;
            int top = h;
            while (top > limit && RowSame(a, b, top - 1)) top--;
            if (!HasFixedDetail(a, b, limit, shift) && !HasFixedDetail(a, b, limit - 1, shift)) // otherwise it is a side menu
                for (int y = Math.Max(limit + 1, shift + hidden); y < top; y++) // above this nothing can be compared
                    if (HasFixedDetail(a, b, y, shift)) { top = y; break; }
            while (top > limit && RowSame(a, b, top - 1)) top--;
            return h - top;
        }

        // Height of the top part that stays in place (sticky header).
        static int FixedTop(Frame a, Frame b, int shift)
        {
            bool[] menu = MenuColumns(a, b);
            int top = 0;
            for (int y = 0; y < a.Height - shift && RowSame(a, b, y); y++)
                if (!RowScrolled(a, b, y + shift, shift, menu)) top = y + 1;
            return top;
        }

        // True when the rows of a from "from" down are found again in b, so no footer covers them.
        static bool OnlyScrolled(Frame a, Frame b, int from, int shift)
        {
            bool[] menu = MenuColumns(a, b);
            for (int y = from; y < a.Height; y++)
            {
                if (!RowScrolled(a, b, y, shift, menu)) return false;
                for (int c = 0; c < Cols; c++)
                    if (!menu[c] && Weight(a.Hash[y * Cols + c]) > 1 && a.Hash[y * Cols + c] != b.Hash[y * Cols + c]) return true;
            }
            return from < a.Height;
        }

        static bool RowScrolled(Frame a, Frame b, int y, int shift, bool[] menu)
        {
            for (int c = 0; c < Cols; c++)
                if (!menu[c] && a.Hash[y * Cols + c] != b.Hash[(y - shift) * Cols + c]) return false;
            return true;
        }

        // Columns of a side menu: they have details in the middle of the area, and nothing moves there.
        static bool[] MenuColumns(Frame a, Frame b)
        {
            var menu = new bool[Cols];
            for (int c = 0; c < Cols; c++)
            {
                bool same = true;
                for (int y = a.Height / 3; y < a.Height * 65 / 100 && same; y++)
                {
                    uint v = b.Hash[y * Cols + c];
                    same = a.Hash[y * Cols + c] == v;
                    if (Weight(v) > 1) menu[c] = true;
                }
                menu[c] &= same;
            }
            return menu;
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
