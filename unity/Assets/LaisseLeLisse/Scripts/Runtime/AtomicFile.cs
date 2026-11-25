using System.IO;
using System.Text;

namespace LaisseLeLisse
{
    /// <summary>Write a text file so that a crash mid-write never leaves a half-written file behind.</summary>
    public static class AtomicFile
    {
        public static void Write(string path, string text)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, text, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }   // a failed write leaves no temp file behind
                throw;
            }
        }
    }
}
