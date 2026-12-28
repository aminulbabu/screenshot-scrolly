using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace ScreenshotScrolly
{
    /// <summary>Shows the capture. Dragging draws a red arrow; changes are saved and copied automatically.</summary>
    sealed class EditorForm : Form
    {
        struct Arrow { public PointF From, To; public float Size; }

        const string Help = "Screenshot Scrolly  -  drag to draw an arrow  |  Ctrl+Z: undo  |  Esc: save and close";

        readonly Bitmap image;
        readonly string path;
        readonly List<Arrow> arrows = new List<Arrow>();
        readonly float dpiScale;
        float zoom = 1;
        bool drawing, dirty;
        Arrow current;

        public EditorForm(Bitmap capture, string file)
        {
            image = capture;
            path = file;
            using (Graphics g = CreateGraphics()) dpiScale = g.DpiX / 96f;

            Text = Help;
            Icon = Program.AppIcon;
            BackColor = Color.FromArgb(45, 45, 48);
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            ResizeRedraw = true;
            KeyPreview = true;
            AutoScroll = true;
            Cursor = Cursors.Cross;

            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Size frame = Size - ClientSize;
            int w = Math.Min(work.Width, Math.Max((int)(620 * dpiScale), image.Width + SystemInformation.VerticalScrollBarWidth + frame.Width));
            int h = Math.Min(work.Height, Math.Max((int)(300 * dpiScale), image.Height + frame.Height));
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(work.X + (work.Width - w) / 2, work.Y + (work.Height - h) / 2, w, h);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            TopMost = true;
            Activate();
            Native.SetForegroundWindow(Handle);
            TopMost = false;
        }

        // Normal captures fit the window completely; very tall ones fit the width and scroll.
        protected override void OnLayout(LayoutEventArgs e)
        {
            if (image != null && Width > 0 && Height > 0)
            {
                Size full = new Size(ClientSize.Width + (VScroll ? SystemInformation.VerticalScrollBarWidth : 0), ClientSize.Height);
                float fit = Math.Min(1f, Math.Min((float)full.Width / image.Width, (float)full.Height / image.Height));
                bool tall = fit < 0.6f && image.Height > image.Width;
                zoom = tall ? Math.Min(1f, (float)(full.Width - SystemInformation.VerticalScrollBarWidth) / image.Width) : fit;
                zoom = Math.Max(zoom, 0.05f);
                AutoScrollMinSize = tall ? new Size(1, (int)(image.Height * zoom)) : Size.Empty;
            }
            base.OnLayout(e);
        }

        PointF Origin()
        {
            float w = image.Width * zoom, h = image.Height * zoom;
            return new PointF(Math.Max(0, (int)(ClientSize.Width - w) / 2),
                              Math.Max(0, (int)(ClientSize.Height - h) / 2) + AutoScrollPosition.Y);
        }

        PointF ToImage(Point p)
        {
            PointF o = Origin();
            return new PointF((p.X - o.X) / zoom, (p.Y - o.Y) / zoom);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            drawing = true;
            current = new Arrow { From = ToImage(e.Location), To = ToImage(e.Location), Size = 5 * dpiScale / zoom };
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!drawing) return;
            current.To = ToImage(e.Location);
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!drawing || e.Button != MouseButtons.Left) return;
            drawing = false;
            if (Length(current) * zoom >= 10)
            {
                arrows.Add(current);
                dirty = true;
            }
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.Control && e.KeyCode == Keys.C) { dirty = true; Commit(); }
            else if (e.Control && e.KeyCode == Keys.Z && arrows.Count > 0)
            {
                arrows.RemoveAt(arrows.Count - 1);
                dirty = true;
                Invalidate();
            }
        }

        // Leaving the window (for example to paste somewhere) keeps the file and the clipboard up to date.
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            Commit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Commit();
            base.OnFormClosing(e);
        }

        void Commit()
        {
            if (!dirty) return;
            dirty = false;
            using (Bitmap result = image.Clone(new Rectangle(Point.Empty, image.Size), PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(result))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    foreach (Arrow a in arrows) Draw(g, a);
                }
                Output.SaveAndCopy(result, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            PointF o = Origin();
            g.TranslateTransform(o.X, o.Y);
            g.ScaleTransform(zoom, zoom);

            // Only the visible rows are drawn, so very tall captures stay fast.
            int top = Math.Max(0, (int)(-o.Y / zoom) - 2);
            int rows = Math.Min(image.Height - top, (int)(ClientSize.Height / zoom) + 4);
            if (rows > 0)
            {
                g.InterpolationMode = zoom == 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                var part = new Rectangle(0, top, image.Width, rows);
                g.DrawImage(image, part, part, GraphicsUnit.Pixel);
            }

            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Arrow a in arrows) Draw(g, a);
            if (drawing) Draw(g, current);
        }

        static float Length(Arrow a)
        {
            float x = a.To.X - a.From.X, y = a.To.Y - a.From.Y;
            return (float)Math.Sqrt(x * x + y * y);
        }

        static void Draw(Graphics g, Arrow a)
        {
            float len = Length(a);
            if (len < 1) return;
            float s = a.Size, head = Math.Min(s * 5, len * 0.6f), wing = head * 0.5f, half = Math.Min(s / 2, wing / 2);
            float ux = (a.To.X - a.From.X) / len, uy = (a.To.Y - a.From.Y) / len;
            Func<float, float, PointF> at = (along, side) =>
                new PointF(a.From.X + ux * along - uy * side, a.From.Y + uy * along + ux * side);

            PointF[] shape =
            {
                at(0, half), at(len - head, half), at(len - head, wing), at(len, 0),
                at(len - head, -wing), at(len - head, -half), at(0, -half)
            };
            // The thin white edge keeps the arrow clear on dark and red backgrounds.
            using (var edge = new Pen(Color.White, s * 0.6f) { LineJoin = LineJoin.Round }) g.DrawPolygon(edge, shape);
            using (var red = new SolidBrush(Color.FromArgb(230, 0, 0))) g.FillPolygon(red, shape);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) image.Dispose();
            base.Dispose(disposing);
        }
    }
}
