using System;
using System.IO;
using System.Text;

namespace Game.Save
{
    /// <summary>
    /// Writes and reads the save file so that a crash or a dead battery mid-write never loses progress
    /// (Phase 2 plan, risk "Save bugs"):
    /// <list type="bullet">
    /// <item>the text goes to <c>save.json.tmp</c>, flushed to the disk, then swapped in for <c>save.json</c>; the
    /// previous file is kept as <c>save.json.bak</c>;</item>
    /// <item>the first line is a checksum of the rest, so a cut-off or damaged file is recognised and the backup
    /// is read instead.</item>
    /// </list>
    /// No Unity calls here, so the edit-mode tests can run it on a temporary folder.
    /// </summary>
    public static class SaveFile
    {
        const string Magic = "FOTJ1";

        public static string BackupPath(string path) => path + ".bak";
        static string TempPath(string path) => path + ".tmp";

        public static void Write(string path, string json)
        {
            string tmp = TempPath(path), bak = BackupPath(path);
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var bytes = new UTF8Encoding(false).GetBytes(Magic + " " + Checksum(json) + "\n" + json);
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);   // on the disk before the swap, not only in the OS cache
            }

            if (!File.Exists(path)) { File.Move(tmp, path); return; }
            try
            {
                File.Replace(tmp, path, bak, true);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException || e is UnauthorizedAccessException)
            {
                // without File.Replace: keep the old file as the backup first, so one good copy exists at every moment
                File.Copy(path, bak, true);
                File.Delete(path);
                File.Move(tmp, path);
            }
        }

        public enum Source { None, Main, Backup }

        /// <summary>Reads the newest intact copy: the file, else its backup. Damaged copies are reported in <paramref name="damaged"/>.</summary>
        public static bool TryRead(string path, out string json, out Source source, out string damaged)
        {
            damaged = null;
            if (TryReadOne(path, out json)) { source = Source.Main; return true; }
            if (File.Exists(path)) damaged = path;
            if (TryReadOne(BackupPath(path), out json)) { source = Source.Backup; return true; }
            if (damaged == null && File.Exists(BackupPath(path))) damaged = BackupPath(path);
            source = Source.None;
            return false;
        }

        static bool TryReadOne(string path, out string json)
        {
            json = null;
            try
            {
                if (!File.Exists(path)) return false;
                var text = File.ReadAllText(path, Encoding.UTF8);
                int nl = text.IndexOf('\n');
                if (nl < 0) return false;
                var head = text.Substring(0, nl).Split(' ');
                if (head.Length != 2 || head[0] != Magic) return false;
                var body = text.Substring(nl + 1);
                if (head[1] != Checksum(body)) return false;
                json = body;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static void DeleteAll(string path)
        {
            foreach (var p in new[] { path, BackupPath(path), TempPath(path) })
                if (File.Exists(p)) File.Delete(p);
        }

        /// <summary>FNV-1a 64 over the UTF-8 bytes: catches cut-off and damaged files (not a tamper guard).</summary>
        public static string Checksum(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (var b in Encoding.UTF8.GetBytes(s)) { h ^= b; h *= 1099511628211UL; }
            return h.ToString("x16");
        }
    }
}
