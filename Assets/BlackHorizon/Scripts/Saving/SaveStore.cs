using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace BlackHorizon.Saving
{
    public enum LoadResult
    {
        Loaded,
        /// <summary>The main file was damaged and the previous version was used.</summary>
        Recovered,
        Missing,
        Damaged,
    }

    /// <summary>
    /// Stores text documents so that a crash, a dead battery or a full disk can never destroy the last good
    /// one. A new version is written next to the old one, flushed, then swapped in; the old one stays as a
    /// backup. A checksum on the first line detects damage. What the text means is the caller's business.
    /// </summary>
    public sealed class SaveStore
    {
        private const string Header = "BHSAVE1 ";

        private readonly string _folder;

        public SaveStore(string folder)
        {
            _folder = folder;
        }

        public string PathOf(string name) => Path.Combine(_folder, name + ".sav");

        public void Save(string name, string text)
        {
            Directory.CreateDirectory(_folder);
            string path = PathOf(name), fresh = path + ".new", backup = path + ".bak";
            byte[] body = Encoding.UTF8.GetBytes(text);
            byte[] head = Encoding.ASCII.GetBytes(Header + Checksum(body, 0).ToString("x8", CultureInfo.InvariantCulture) + "\n");
            using (var stream = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(head, 0, head.Length);
                stream.Write(body, 0, body.Length);
                // Down to the storage itself, not only to the operating system's cache.
                stream.Flush(flushToDisk: true);
            }

            if (!File.Exists(path))
            {
                File.Move(fresh, path);
                return;
            }

            // Only a readable file may become the backup.
            if (TryRead(path, out _))
            {
                File.Replace(fresh, path, backup);
            }
            else
            {
                File.Delete(path);
                File.Move(fresh, path);
            }
        }

        public LoadResult Load(string name, out string text)
        {
            string path = PathOf(name);
            if (TryRead(path, out text))
            {
                return LoadResult.Loaded;
            }

            // An interrupted swap can leave the new file without its final name.
            if (TryRead(path + ".new", out text) || TryRead(path + ".bak", out text))
            {
                return LoadResult.Recovered;
            }

            text = null;
            return File.Exists(path) || File.Exists(path + ".bak") ? LoadResult.Damaged : LoadResult.Missing;
        }

        private static bool TryRead(string path, out string text)
        {
            text = null;
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                byte[] data = File.ReadAllBytes(path);
                int start = Header.Length + 9;
                if (data.Length < start || Encoding.ASCII.GetString(data, 0, Header.Length) != Header)
                {
                    return false;
                }

                string stored = Encoding.ASCII.GetString(data, Header.Length, 8);
                if (stored != Checksum(data, start).ToString("x8", CultureInfo.InvariantCulture))
                {
                    return false;
                }

                text = Encoding.UTF8.GetString(data, start, data.Length - start);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        // FNV-1a. Detects damage; it is not meant to stop anyone from editing their own save.
        private static uint Checksum(byte[] data, int from)
        {
            uint h = 2166136261;
            for (int i = from; i < data.Length; i++)
            {
                h = unchecked((h ^ data[i]) * 16777619);
            }

            return h;
        }
    }
}
