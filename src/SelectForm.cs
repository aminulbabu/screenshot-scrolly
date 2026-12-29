using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ScreenshotScrolly
{
    /// <summary>Shows the frozen screen and lets the user drag an area. Closes with OK or Cancel.</summary>
    sealed class SelectForm : Form
    {
        readonly Bitmap screen, dimmed;
        readonly string hint;
        readonly Point origin;
        Point start;
        bool dragging;
        Rectangle area; // client coordinates

        /// <summary>Selected area in screen pixels; empty size means a click without dragging.</summary>
        public Rectangle Selection { get { return new Rectangle(area.X + origin.X, area.Y + origin.Y, area.Width, area.Height); } }

        public SelectForm(Bitmap screenshot, Rectangle bounds, string hintText)
        {
            screen = screenshot;
            hint = hintText;
            origin = bounds.Location;
            dimmed = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dimmed))
            using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            {
                g.DrawImage(screen, new Rectangle(Point.Empty, screen.Size));
                g.FillRectangle(shade, 0, 0, screen.Width, screen.Height);
            }

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
            if (e.Button != MouseButtons.Left) return;
            start = e.Location;
            area = new Rectangle(start, Size.Empty);
            dragging = true;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging) return;
            Rectangle old = area;
            area = Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y),
                                      Math.Max(start.X, e.X), Math.Max(start.Y, e.Y));
            Invalidate(Rectangle.Inflate(Rectangle.Union(old, area), 3, 3));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false;
            if (area.Width < 8 || area.Height < 8) area = new Rectangle(start, Size.Empty);
            DialogResult = DialogResult.OK;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.DrawImage(dimmed, e.ClipRectangle, e.ClipRectangle, GraphicsUnit.Pixel);
            if (area.Width > 0 && area.Height > 0)
            {
                e.Graphics.DrawImage(screen, area, area, GraphicsUnit.Pixel);
                using (var pen = new Pen(Color.Red, 2)) e.Graphics.DrawRectangle(pen, area);
            }
            if (dragging) return;

            using (var font = new Font("Segoe UI", 16))
            {
                SizeF s = e.Graphics.MeasureString(hint, font);
                foreach (Screen monitor in Screen.AllScreens)
                {
                    Rectangle r = monitor.Bounds;
                    var box = new RectangleF(r.X - origin.X + (r.Width - s.Width) / 2 - 18, r.Y - origin.Y + 40, s.Width + 36, s.Height + 20);
                    e.Graphics.FillRectangle(Brushes.Black, box);
                    e.Graphics.DrawString(hint, font, Brushes.White, box.X + 18, box.Y + 10);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) dimmed.Dispose();
            base.Dispose(disposing);
        }
    }
}
