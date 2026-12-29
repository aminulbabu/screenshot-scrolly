// Tests the scrolling loop with drawn pages, without the real mouse or screen. The exit code is the number of failures.
// Build: mcs -r:System.Drawing.dll -out:LoopTest.exe test/LoopTest.cs src/Stitcher.cs src/ScrollLoop.cs
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Threading.Tasks;

namespace ScreenshotScrolly
{
    /// <summary>A pretend window that shows a part of a drawn page and reacts to the wheel.</summary>
    sealed class FakePage : IDisposable
    {
        const int Width = 800;

        public readonly Bitmap Page;
        public int Height = 700, Step = 100, Limit = 40000;
        public bool Header, Menu;
        public int Footer;                           // height of a footer that stays in place
        public int FirstNotch;                       // size of the very first notch, 0 = same as the others
        public int SmallStep = -1;                   // this step moves only 20 px per notch
        public int AwayFrom = -1, AwaySteps;         // the mouse is outside during these steps
        public int JumpStep = -1, Jump;              // this step moves much further than asked
        public int StopStep = -1;                    // Esc is pressed during this step

        public int Steps, Largest;
        public string Warning;
        public Bitmap Picture;
        int position;

        public FakePage(int pageHeight, bool mostlyWhite, int seed)
        {
            var random = new Random(seed);
            Page = new Bitmap(Width, pageHeight, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(Page))
            using (var font = new Font(FontFamily.GenericSansSerif, 11))
            {
                g.Clear(Color.White);
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                for (int y = 10, n = 0; y < pageHeight - 20; y += 24, n++)
                {
                    if (mostlyWhite && n % 4 == 3) continue; // space between paragraphs
                    string text = "Line " + n + " " + random.Next(1000000);
                    if (!mostlyWhite) text += " some more words " + random.Next(1000000) + " and the end " + random.Next(1000000);
                    g.DrawString(text, font, Brushes.Black, 120, y);
                    if (mostlyWhite || n % 15 != 3) continue;
                    using (var brush = new SolidBrush(Color.FromArgb(random.Next(256), random.Next(256), random.Next(256))))
                        g.FillRectangle(brush, 560, y, 150, 90);
                }
            }
        }

        bool Away { get { return Steps > AwayFrom && Steps <= AwayFrom + AwaySteps && AwayFrom >= 0; } }

        Task Wheel(int notches)
        {
            Steps++;
            if (Steps > 1000) throw new Exception("the loop does not end");
            if (Away) return Task.FromResult(0); // another window got the wheel
            int move = notches * (Steps == SmallStep ? 20 : Step);
            if (Steps == 1 && FirstNotch > 0) move = FirstNotch;
            if (position + move <= Page.Height - Height) Largest = Math.Max(Largest, move);
            if (Steps == JumpStep) move += Jump;
            position = Math.Min(Page.Height - Height, position + move);
            return Task.FromResult(0);
        }

        Frame View()
        {
            Bitmap view = Page.Clone(new Rectangle(0, position, Width, Height), PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(view))
            using (var font = new Font(FontFamily.GenericSansSerif, 11))
            {
                if (Menu)
                {
                    g.FillRectangle(Brushes.Gainsboro, 0, 0, 110, Height);
                    for (int y = 5; y < Height; y += 30) g.DrawString("menu " + y, font, Brushes.Black, 5, y);
                }
                if (Header) g.FillRectangle(Brushes.Navy, 0, 0, Width, 60);
                if (Footer > 0)
                {
                    g.FillRectangle(Brushes.DarkGreen, 0, Height - Footer, Width, Footer);
                    g.DrawString("FOOTER", font, Brushes.White, 200, Height - Footer + 10);
                }
            }
            return new Frame(view);
        }

        public FakePage Run()
        {
            using (var stitcher = new Stitcher())
            {
                stitcher.Add(View(), 0);
                var loop = new ScrollLoop(Wheel, () => Task.FromResult(View()), () => Away, () => Steps == StopStep);
                loop.MaxHeight = Limit;
                loop.RetryPause = 1;
                Warning = loop.Run(stitcher, Height).GetAwaiter().GetResult();
                Picture = stitcher.Finish();
            }
            return this;
        }

        /// <summary>True when the picture is the page from the top down to the height of the picture.</summary>
        public bool RowsAreRight()
        {
            if (Picture.Height > Page.Height) return false;
            for (int y = Header ? 60 : 0; y < Picture.Height - Footer; y++)
                for (int x = Menu ? 111 : 0; x < Width; x += 3)
                    if (Picture.GetPixel(x, y) != Page.GetPixel(x, y)) return false;
            return true;
        }

        public bool Complete { get { return Picture.Height == Page.Height && RowsAreRight(); } }

        public void Dispose() { Page.Dispose(); if (Picture != null) Picture.Dispose(); }
    }

    static class LoopTest
    {
        static int failures;

        static void Check(string name, FakePage page, Func<FakePage, bool> good)
        {
            using (page)
            {
                string error = "";
                bool ok = false;
                try { ok = good(page.Run()); }
                catch (Exception ex) { error = " error=" + ex.Message; }
                if (!ok)
                {
                    failures++;
                    System.IO.Directory.CreateDirectory("test-results");
                    if (page.Picture != null) page.Picture.Save("test-results/loop_" + name.Replace(' ', '_') + ".png");
                }
                Console.WriteLine((ok ? "PASS " : "FAIL ") + name + "  height=" + (page.Picture == null ? 0 : page.Picture.Height)
                    + " of " + page.Page.Height + " steps=" + page.Steps + " warning=" + (page.Warning ?? "none") + error);
            }
        }

        static bool Has(string warning, string words) { return warning != null && warning.Contains(words); }

        static int Main()
        {
            Check("normal page", new FakePage(5000, false, 1),
                p => p.Complete && p.Warning == null && p.Largest <= 315);
            Check("sticky header", new FakePage(5000, false, 2) { Header = true },
                p => p.Complete && p.Warning == null);
            Check("mostly white page", new FakePage(5000, true, 3),
                p => p.Complete && p.Warning == null);
            Check("first notch twice as large", new FakePage(8000, false, 4) { Height = 900, Step = 125, FirstNotch = 250 },
                p => p.Complete && p.Warning == null && p.Steps <= 30);
            Check("one small step", new FakePage(5000, false, 5) { SmallStep = 6 },
                p => p.Complete && p.Warning == null && p.Largest <= 315);
            Check("page over the limit", new FakePage(5000, false, 6) { Limit = 3000 },
                p => p.RowsAreRight() && p.Picture.Height >= 3000 && p.Picture.Height < 5000 && Has(p.Warning, "very long"));
            Check("Esc", new FakePage(5000, false, 7) { StopStep = 5 },
                p => p.RowsAreRight() && p.Steps == 5 && p.Warning == null);
            Check("mouse away for two steps", new FakePage(5000, false, 8) { AwayFrom = 5, AwaySteps = 2 },
                p => p.Complete && Has(p.Warning, "mouse"));
            Check("mouse never comes back", new FakePage(5000, false, 9) { AwayFrom = 5, AwaySteps = 100000 },
                p => p.RowsAreRight() && Has(p.Warning, "mouse"));
            foreach (bool header in new[] { false, true })
                foreach (int jump in new[] { 800, 1100, 1500, 2300 })
                    Check("jump of " + jump + (header ? " with header" : ""), new FakePage(6000, true, jump) { Header = header, JumpStep = 5, Jump = jump },
                        p => p.RowsAreRight() && Has(p.Warning, "incomplete"));
            // Here a few white rows match by accident, which must not count as a normal step.
            Check("accidental match", new FakePage(7000, true, 8) { JumpStep = 10, Jump = 1364 },
                p => p.RowsAreRight() && Has(p.Warning, "incomplete"));
            Check("too little overlap in a small area", new FakePage(4000, true, 325) { Header = true, Height = 200, Step = 125 },
                p => p.RowsAreRight() && Has(p.Warning, "incomplete"));
            Check("small area with header", new FakePage(4000, false, 450) { Header = true, Height = 300, Step = 150 },
                p => p.Complete && p.Warning == null);
            Check("very small area", new FakePage(4000, false, 350) { Height = 200, Step = 150 },
                p => p.Complete && p.Warning == null);
            Check("small area with footer", new FakePage(4000, false, 10) { Header = true, Footer = 50, Height = 300, Step = 100 },
                p => p.Complete && p.Warning == null);
            Check("small area with side menu", new FakePage(4000, false, 12) { Header = true, Menu = true, Height = 300, Step = 150 },
                p => p.Complete && p.Warning == null);
            Check("nearly nothing visible", new FakePage(3000, true, 402) { Menu = true, Footer = 50, Height = 200, Step = 125 },
                p => p.RowsAreRight() && (p.Complete || p.Warning != null));
            // Header and footer cover some rows in every frame, so they can never be captured.
            Check("rows that are never visible", new FakePage(4000, false, 11) { Header = true, Footer = 100, Height = 300, Step = 150 },
                p => Has(p.Warning, "incomplete"));
            Console.WriteLine("failures " + failures);
            return failures;
        }
    }
}
