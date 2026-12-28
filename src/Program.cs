using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Screenshot Scrolly")]
[assembly: AssemblyProduct("Screenshot Scrolly")]
[assembly: AssemblyDescription("Simple screenshot and scrolling screenshot tool")]
[assembly: AssemblyCopyright("Copyright (c) 2026 aminulbabu. MIT License.")]
[assembly: AssemblyVersion("0.1.0.0")] // 0.01 -> 0.1, 0.02 -> 0.2, 0.10 -> 0.10
[assembly: AssemblyInformationalVersion(ScreenshotScrolly.Program.Version)]

namespace ScreenshotScrolly
{
    static class Program
    {
        public const string Version = "0.01"; // goes up by 0.01 with every update
        public static Icon AppIcon;
        static NotifyIcon tray;

        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "ScreenshotScrolly.SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show("Screenshot Scrolly is already running. Look for the red arrow icon near the clock.", "Screenshot Scrolly");
                    return;
                }
                Native.EnableDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                AppIcon = MakeIcon();

                using (var capture = new CaptureWindow())
                using (tray = new NotifyIcon { Icon = AppIcon, Text = "Screenshot Scrolly " + Version, Visible = true })
                {
                    var menu = new ContextMenuStrip();
                    menu.Items.Add("Screenshot Scrolly " + Version).Enabled = false;
                    menu.Items.Add(new ToolStripSeparator());
                    ToolStripItem shot = menu.Items.Add("", null, (s, e) => capture.Start(false, true));
                    ToolStripItem scroll = menu.Items.Add("", null, (s, e) => capture.Start(true, true));
                    menu.Items.Add("Change shortcuts...", null, (s, e) => capture.ChangeKeys());
                    menu.Items.Add("Open folder", null, (s, e) =>
                    {
                        Directory.CreateDirectory(Output.Folder);
                        Process.Start("explorer.exe", "\"" + Output.Folder + "\"");
                    });
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add("Exit", null, (s, e) => Application.Exit());
                    menu.Opening += (s, e) =>
                    {
                        shot.Text = "Screenshot  (" + Shortcuts.Name(Shortcuts.Shot) + ")";
                        scroll.Text = "Scrolling screenshot  (" + Shortcuts.Name(Shortcuts.Scroll) + ")";
                    };
                    tray.ContextMenuStrip = menu;
                    tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) capture.Start(false, true); };

                    Shortcuts.Load();
                    string a = Shortcuts.Name(Shortcuts.Shot), b = Shortcuts.Name(Shortcuts.Scroll);
                    Notify(capture.RegisterKeys(Shortcuts.Shot, Shortcuts.Scroll)
                        ? "Ready.  " + a + ": screenshot.  " + b + ": scrolling screenshot."
                        : "Another program already uses " + a + " or " + b + ". Right-click this icon to change the shortcuts.");
                    Application.Run();
                    tray.Visible = false;
                }
            }
        }

        public static void Notify(string message)
        {
            tray.ShowBalloonTip(4000, "Screenshot Scrolly", message, ToolTipIcon.None);
        }

        static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                using (var red = new SolidBrush(Color.FromArgb(230, 0, 0)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.FillEllipse(red, 0, 0, 31, 31);
                    g.FillPolygon(Brushes.White, new[]
                    {
                        new Point(24, 7), new Point(22, 20), new Point(18, 16), new Point(10, 24),
                        new Point(7, 21), new Point(15, 13), new Point(11, 9)
                    });
                }
                IntPtr handle = bmp.GetHicon();
                using (Icon shared = Icon.FromHandle(handle))
                {
                    var own = (Icon)shared.Clone();
                    // The clone keeps using the handle on some systems, so it lives as long as the program.
                    return own;
                }
            }
        }
    }

    /// <summary>Hidden window that owns the hotkeys and runs the captures.</summary>
    sealed class CaptureWindow : NativeWindow, IDisposable
    {
        const int KeyShot = 1, KeyScroll = 2, KeyStop = 3;
        const int MaxHeight = 40000;

        bool busy, stop;

        public CaptureWindow() { CreateHandle(new CreateParams()); }

        public bool RegisterKeys(Keys shot, Keys scroll)
        {
            bool a = Register(KeyShot, shot), b = Register(KeyScroll, scroll);
            return a && b;
        }

        bool Register(int id, Keys k)
        {
            uint mods = Native.MOD_NOREPEAT;
            if ((k & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
            if ((k & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
            if ((k & Keys.Alt) != 0) mods |= Native.MOD_ALT;
            return Native.RegisterHotKey(Handle, id, mods, (uint)(k & Keys.KeyCode));
        }

        void UnregisterKeys()
        {
            Native.UnregisterHotKey(Handle, KeyShot);
            Native.UnregisterHotKey(Handle, KeyScroll);
        }

        public void ChangeKeys()
        {
            if (busy) return;
            busy = true;
            UnregisterKeys(); // so the current shortcuts can be typed into the boxes
            try
            {
                using (var form = new ShortcutsForm(TryKeys))
                {
                    if (form.ShowDialog() != DialogResult.OK) { RegisterKeys(Shortcuts.Shot, Shortcuts.Scroll); return; }
                }
                Shortcuts.Save();
                Program.Notify("Saved.  " + Shortcuts.Name(Shortcuts.Shot) + ": screenshot.  "
                    + Shortcuts.Name(Shortcuts.Scroll) + ": scrolling screenshot.");
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException)) throw;
                Program.Notify("The new shortcuts work now, but could not be saved for next time.");
            }
            finally { busy = false; }
        }

        bool TryKeys(Keys shot, Keys scroll)
        {
            if (!RegisterKeys(shot, scroll)) { UnregisterKeys(); return false; }
            Shortcuts.Shot = shot;
            Shortcuts.Scroll = scroll;
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == KeyStop) stop = true;
                else Start(id == KeyScroll, false);
            }
            base.WndProc(ref m);
        }

        public async void Start(bool scrolling, bool fromTray)
        {
            if (busy) return;
            busy = true;
            try
            {
                if (fromTray) await Task.Delay(300); // let the tray menu disappear first
                Bitmap picture = scrolling ? await Scroll() : Shot();
                if (picture != null)
                {
                    string file = Output.NewFile();
                    Output.SaveAndCopy(picture, file);
                    var editor = new EditorForm(picture, file);
                    editor.FormClosed += (s, e) => { editor.Dispose(); GC.Collect(); };
                    editor.Show();
                }
            }
            catch (Exception ex) { Program.Notify("Capture failed: " + ex.Message); }
            finally { busy = false; }
        }

        static Bitmap Grab(Rectangle r)
        {
            var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            return bmp;
        }

        static Bitmap Shot()
        {
            Rectangle all = SystemInformation.VirtualScreen;
            using (Bitmap screen = Grab(all))
            using (var select = new SelectForm(screen, all, "Drag to select an area.  Click for the full screen.  Esc: cancel"))
            {
                if (select.ShowDialog() != DialogResult.OK) return null;
                Rectangle r = select.Selection;
                if (r.Width == 0) r = Screen.FromPoint(r.Location).Bounds;
                r.Intersect(all);
                r.Offset(-all.X, -all.Y);
                return screen.Clone(r, PixelFormat.Format24bppRgb);
            }
        }

        async Task<Bitmap> Scroll()
        {
            Rectangle all = SystemInformation.VirtualScreen, area;
            using (Bitmap screen = Grab(all))
            using (var select = new SelectForm(screen, all, "Click on the page, or drag over the part that scrolls.  Esc: cancel"))
            {
                if (select.ShowDialog() != DialogResult.OK) return null;
                area = select.Selection;
            }
            await Task.Delay(250); // wait until the page is visible again
            if (area.Width == 0)
            {
                Point p = area.Location;
                area = Native.WindowAt(p);
                area.Intersect(Screen.FromPoint(p).WorkingArea);
                area.Width -= SystemInformation.VerticalScrollBarWidth; // leave the scrollbar out of the picture
            }
            if (area.Width < 100 || area.Height < 200)
            {
                Program.Notify("Please select a larger area for a scrolling screenshot.");
                return null;
            }

            stop = false;
            Point oldCursor = Cursor.Position;
            Native.RegisterHotKey(Handle, KeyStop, 0, (uint)Keys.Escape);
            try
            {
                using (Form label = ShowLabel(area))
                using (var stitcher = new Stitcher())
                {
                    bool lost = await ScrollLoop(stitcher, area);
                    if (lost) Program.Notify("The page changed too much while scrolling, so the picture may be incomplete.");
                    return stitcher.Finish();
                }
            }
            finally
            {
                Native.UnregisterHotKey(Handle, KeyStop);
                Cursor.Position = oldCursor;
            }
        }

        // Returns true when it had to give up before the end of the page.
        async Task<bool> ScrollLoop(Stitcher stitcher, Rectangle area)
        {
            stitcher.Add(new Frame(Grab(area)), 0);
            int notches = 1, perNotch = 0, failures = 0;
            while (!stop && stitcher.TotalHeight < MaxHeight)
            {
                for (int i = 0; i < 60 && Native.ModifierDown(); i++) await Task.Delay(30);
                // Above the middle: new rows are taken from below, so hover effects stay out of the picture.
                Cursor.Position = new Point(area.X + area.Width / 2, area.Y + area.Height / 3);
                Native.WheelDown(notches);

                StitchResult result = stitcher.Add(await Settled(area), notches * perNotch);
                if (result != StitchResult.Moved)
                {
                    await Task.Delay(600); // slow page or content still loading
                    result = stitcher.Add(await Settled(area), notches * perNotch);
                }
                if (result == StitchResult.Lost) return true;
                if (result == StitchResult.Still)
                {
                    if (++failures == 2) return false; // end of the page
                    continue;
                }
                failures = 0;
                perNotch = Math.Max(perNotch, stitcher.LastShift / notches);
                notches = Math.Max(1, Math.Min(Math.Min(6, notches * 2), area.Height * 45 / 100 / Math.Max(1, perNotch)));
            }
            return false;
        }

        // Smooth scrolling takes a moment: wait until two captures in a row are equal.
        async Task<Frame> Settled(Rectangle area)
        {
            await Task.Delay(120);
            var a = new Frame(Grab(area));
            for (int i = 0; i < 12 && !stop; i++)
            {
                await Task.Delay(50);
                var b = new Frame(Grab(area));
                bool same = a.SameAs(b);
                a.Dispose();
                a = b;
                if (same) break;
            }
            return a;
        }

        sealed class LabelForm : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams p = base.CreateParams;
                    p.ExStyle |= 0x08000000 | 0x80 | 0x8; // no activate, tool window, topmost
                    return p;
                }
            }
        }

        static Form ShowLabel(Rectangle area)
        {
            var text = new Label
            {
                Text = "Capturing...  Press Esc to stop",
                AutoSize = true,
                Padding = new Padding(10, 6, 10, 6),
                Font = new Font("Segoe UI", 11),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(200, 0, 0)
            };
            var form = new LabelForm
            {
                FormBorderStyle = FormBorderStyle.None,
                AutoScaleMode = AutoScaleMode.None,
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false
            };
            form.Controls.Add(text);
            bool hidden = Native.HideFromCapture(form.Handle);
            form.ClientSize = text.PreferredSize;

            Rectangle work = Screen.FromRectangle(area).WorkingArea;
            int x = Math.Max(work.X, Math.Min(area.X, work.Right - form.Width));
            int y = area.Y - form.Height - 4 >= work.Y ? area.Y - form.Height - 4
                  : area.Bottom + 4 + form.Height <= work.Bottom ? area.Bottom + 4
                  : work.Y;
            form.Location = new Point(x, y);

            // Inside the captured area the label is only allowed when Windows can keep it out of the picture.
            if (hidden || !form.Bounds.IntersectsWith(area)) form.Show();
            return form;
        }

        public void Dispose() { DestroyHandle(); }
    }
}
