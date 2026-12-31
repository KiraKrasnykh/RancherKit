using System;
using System.IO;
using System.Linq;
using System.Text;

namespace RancherKit.Core
{
    // One immutable selection per process. Choosing another profile only affects the next start.
    public sealed class ProfileStore
    {
        private readonly string root, packages, marker;
        public ProfileStore(string root, string packages)
        {
            this.root = Path.GetFullPath(root);
            this.packages = packages;
            marker = Path.Combine(this.root, "active.txt");
        }

        public Package Resolve(string id)
        {
            if (id == "") return null;
            var match = Catalog.Discover(packages).SingleOrDefault(p =>
                p.Id == id && p.Isolated && p.Campaign && p.State == Status.Catalogued);
            if (match == null) throw new InvalidDataException("Campaign unavailable or not unique");
            return match;
        }

        public Package Read()
        {
            if (!File.Exists(marker)) return null;
            var file = new FileInfo(marker);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 128)
                throw new InvalidDataException("Unexpected profile marker");
            var value = File.ReadAllText(marker);
            if (value == "-") return null;
            if (string.IsNullOrEmpty(value)) throw new InvalidDataException("Empty profile marker");
            return Resolve(value);
        }

        private static string EnsureDirectory(string path)
        {
            var dir = Directory.CreateDirectory(path);
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked profile directories are unsupported");
            return dir.FullName;
        }

        public string Prepare(Package package)
        {
            if (package == null || !package.Isolated || !package.Campaign || package.State != Status.Catalogued)
                throw new InvalidDataException("Invalid profile package");
            // Prefix avoids Windows device names. IDs cannot end with a dot.
            return EnsureDirectory(Path.Combine(EnsureDirectory(root), "profile-" + package.Id));
        }

        public void Select(string id)
        {
            var next = Resolve(id);
            if (next != null) Prepare(next);
            else EnsureDirectory(root);
            string temp = marker + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] data = Encoding.UTF8.GetBytes(next?.Id ?? "-");
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                if (File.Exists(marker)) File.Replace(temp, marker, null);
                else File.Move(temp, marker);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
