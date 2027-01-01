using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace RancherKit.Core
{
    public enum Status { Catalogued, Disabled, Invalid, Duplicate }

    public sealed class Package
    {
        internal string Folder { get; set; }
        internal XmlElement Resources { get; set; }
        public bool HasResources => Resources != null;
        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string RussianName { get; internal set; }
        public string Version { get; internal set; }
        public bool Isolated { get; internal set; }
        public bool Campaign { get; internal set; }
        public Status State { get; internal set; }
        public string Label(bool russian) => russian && RussianName != "" ? RussianName : Name;
    }

    // Metadata only. Reading a manifest never loads assemblies or executes scripts.
    public static class Catalog
    {
        public static IReadOnlyList<Package> Discover(string directory)
        {
            if (!Directory.Exists(directory)) return Array.Empty<Package>();
            var result = new List<Package>();
            foreach (string folder in Directory.GetDirectories(directory).OrderBy(x => x, StringComparer.Ordinal))
            {
                try
                {
                    if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) continue;
                    var path = Path.Combine(folder, "package.xml");
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw new FormatException();
                    var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                        XmlResolver = null, MaxCharactersInDocument = 65536 };
                    var doc = new XmlDocument { XmlResolver = null };
                    using (var reader = XmlReader.Create(path, settings)) doc.Load(reader);
                    var root = doc.DocumentElement;
                    string Attr(string key) => root.GetAttribute(key).Trim();
                    var id = Attr("id");
                    var kind = Attr("kind");
                    var enabled = Attr("enabled");
                    if (root.Name != "package" || Attr("schema") != "1" ||
                        id.EndsWith(".", StringComparison.Ordinal) || !Regex.IsMatch(id, @"^[a-z0-9][a-z0-9._-]{0,63}$") ||
                        (kind != "mod" && kind != "campaign") ||
                        (enabled != "" && enabled != "true" && enabled != "false") ||
                        Attr("name").Length == 0 || Attr("name").Length > 80 || Attr("ru").Length > 80 ||
                        !Version.TryParse(Attr("version"), out var version)) throw new FormatException();
                    result.Add(new Package { Folder = folder, Resources = root["resources"], Id = id, Name = Attr("name"), RussianName = Attr("ru"),
                        Version = version.ToString(), Campaign = kind == "campaign",
                        Isolated = kind == "campaign" && Attr("profile") == "isolated",
                        State = enabled == "false" ? Status.Disabled : Status.Catalogued });
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                           ex is XmlException || ex is FormatException)
                {
                    result.Add(new Package { Name = Path.GetFileName(folder), RussianName = "", State = Status.Invalid });
                }
            }
            foreach (var group in result.Where(p => p.Id != null).GroupBy(p => p.Id).Where(g => g.Count() > 1))
                foreach (var item in group) item.State = Status.Duplicate;
            return result.AsReadOnly();
        }
    }
}
