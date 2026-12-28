using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace ScreenshotScrolly
{
    /// <summary>The two shortcuts, kept in a small text file for the current user.</summary>
    static class Shortcuts
    {
        public static Keys Shot = Keys.Control | Keys.Shift | Keys.D1;
        public static Keys Scroll = Keys.Control | Keys.Shift | Keys.D2;

        static readonly string file = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScreenshotScrolly", "shortcuts.txt");

        public static void Load()
        {
            int a, b;
            try
            {
                string[] lines = File.Exists(file) ? File.ReadAllLines(file) : new string[0];
                if (lines.Length < 2 || !int.TryParse(lines[0], out a) || !int.TryParse(lines[1], out b)) return;
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            if (!Allowed((Keys)a) || !Allowed((Keys)b) || a == b) return;
            Shot = (Keys)a;
            Scroll = (Keys)b;
        }

        public static void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllLines(file, new[] { ((int)Shot).ToString(), ((int)Scroll).ToString() });
        }

        // A plain letter as a shortcut would block normal typing, so it needs Ctrl or Alt.
        public static bool Allowed(Keys k)
        {
            Keys key = k & Keys.KeyCode;
            if (key == Keys.None || key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu
                || key == Keys.LWin || key == Keys.RWin || key == Keys.Escape) return false;
            return (k & (Keys.Control | Keys.Alt)) != 0 || (key >= Keys.F1 && key <= Keys.F24) || key == Keys.PrintScreen;
        }

        public static string Name(Keys k)
        {
            Keys key = k & Keys.KeyCode;
            string text = key >= Keys.D0 && key <= Keys.D9 ? ((char)key).ToString()
                        : key == Keys.PrintScreen ? "PrintScreen"
                        : new KeysConverter().ConvertToString(key);
            return ((k & Keys.Control) != 0 ? "Ctrl+" : "") + ((k & Keys.Shift) != 0 ? "Shift+" : "")
                 + ((k & Keys.Alt) != 0 ? "Alt+" : "") + text;
        }
    }

    /// <summary>Click a box, press the new keys, press Save.</summary>
    sealed class ShortcutsForm : Form
    {
        readonly TextBox shot, scroll;
        readonly Label message;
        readonly Func<Keys, Keys, bool> apply;

        public ShortcutsForm(Func<Keys, Keys, bool> applyKeys)
        {
            apply = applyKeys;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(400, 190);
            Text = "Screenshot Scrolly shortcuts";
            Icon = Program.AppIcon;
            Font = new Font("Segoe UI", 9.75f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            KeyPreview = true;

            Controls.Add(new Label { Text = "Click a box, then press the new keys.", Bounds = new Rectangle(16, 14, 368, 22) });
            Controls.Add(new Label { Text = "Screenshot", Bounds = new Rectangle(16, 48, 150, 22) });
            Controls.Add(new Label { Text = "Scrolling screenshot", Bounds = new Rectangle(16, 82, 150, 22) });
            shot = Box(45, Shortcuts.Shot);
            scroll = Box(79, Shortcuts.Scroll);
            message = new Label { ForeColor = Color.FromArgb(200, 0, 0), Bounds = new Rectangle(16, 112, 368, 22) };
            Controls.Add(message);

            var save = new Button { Text = "Save", Bounds = new Rectangle(196, 146, 90, 30) };
            var cancel = new Button { Text = "Cancel", Bounds = new Rectangle(294, 146, 90, 30), DialogResult = DialogResult.Cancel };
            save.Click += (s, e) => TrySave();
            Controls.Add(save);
            Controls.Add(cancel);
            CancelButton = cancel;
            ResumeLayout(false);
        }

        TextBox Box(int y, Keys value)
        {
            var box = new TextBox
            {
                ReadOnly = true, BackColor = Color.White, TextAlign = HorizontalAlignment.Center,
                Bounds = new Rectangle(176, y, 208, 26), Text = Shortcuts.Name(value), Tag = value
            };
            box.Enter += (s, e) => box.BackColor = Color.FromArgb(255, 235, 235);
            box.Leave += (s, e) => box.BackColor = Color.White;
            Controls.Add(box);
            return box;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            var box = ActiveControl as TextBox;
            if (box == null || keys == Keys.Escape || (keys & Keys.KeyCode) == Keys.Tab) return base.ProcessCmdKey(ref msg, keys);
            SetKey(box, keys);
            return true;
        }

        // Windows reports PrintScreen only when the key is released.
        protected override void OnKeyUp(KeyEventArgs e)
        {
            var box = ActiveControl as TextBox;
            if (box != null && e.KeyCode == Keys.PrintScreen) SetKey(box, e.KeyData);
            base.OnKeyUp(e);
        }

        void SetKey(TextBox box, Keys keys)
        {
            Keys key = keys & Keys.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu) return; // still pressing
            if (!Shortcuts.Allowed(keys)) { message.Text = "Use Ctrl or Alt with a key, or F1 - F12."; return; }
            box.Tag = keys;
            box.Text = Shortcuts.Name(keys);
            message.Text = "";
        }

        void TrySave()
        {
            Keys a = (Keys)shot.Tag, b = (Keys)scroll.Tag;
            if (a == b) message.Text = "The two shortcuts must be different.";
            else if (!apply(a, b)) message.Text = "Another program already uses one of these. Try other keys.";
            else DialogResult = DialogResult.OK;
        }
    }
}
