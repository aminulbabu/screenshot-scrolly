using System; using System.Drawing; using System.Drawing.Imaging; using System.IO;
namespace ScreenshotScrolly {
  // Joins the frames in a folder (000.png, 001.png ...) and checks every step against the real scroll positions in y.txt.
  static class WebStitch {
    static int Main(string[] args) {
      string dir = args[0];
      int[] y = Array.ConvertAll(File.ReadAllLines(Path.Combine(dir, "y.txt")), int.Parse);
      int bad = 0;
      using (var st = new Stitcher()) {
        for (int i = 0; i < y.Length; i++) {
          Bitmap image;
          using (var png = new Bitmap(Path.Combine(dir, i.ToString("000") + ".png")))
            image = png.Clone(new Rectangle(Point.Empty, png.Size), PixelFormat.Format24bppRgb);
          StitchResult r = st.Add(new Frame(image), i < 2 ? 0 : y[1] - y[0]);
          if (i == 0) continue;
          int real = y[i] - y[i - 1], got = r == StitchResult.Moved ? st.LastShift : 0;
          if (r == StitchResult.Lost || Math.Abs(got - real) > 1) {
            bad++; Console.WriteLine("  step " + i + ": " + r + ", moved " + got + " instead of " + real);
          }
        }
        using (Bitmap result = st.Finish()) result.Save(Path.Combine(dir, "joined.png"), ImageFormat.Png);
      }
      return bad;
    }
  }
}
