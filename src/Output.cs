using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenshotScrolly
{
    static class Output
    {
        public static readonly string Folder =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

        public static string NewFile()
        {
            Directory.CreateDirectory(Folder);
            string name = Path.Combine(Folder, "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
            string file = name + ".png";
            for (int i = 2; File.Exists(file); i++) file = name + " (" + i + ").png";
            return file;
        }

        public static void SaveAndCopy(Bitmap picture, string file)
        {
            try { picture.Save(file, ImageFormat.Png); }
            catch (Exception ex)
            {
                if (!(ex is ExternalException || ex is IOException || ex is UnauthorizedAccessException)) throw;
                Program.Notify("Could not save the picture to " + file);
            }

            try { Clipboard.SetDataObject(new DataObject(DataFormats.Bitmap, picture), true, 10, 100); }
            catch (ExternalException) { Program.Notify("Could not copy the picture. The file is in the Screenshots folder."); }
        }
    }
}
