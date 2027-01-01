using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace RancherKit.Core
{
    public sealed class Placement
    {
        public readonly string Key;
        public readonly float X, Y, Z, Angle;
        public Placement(string key, float x, float y, float z, float angle)
        {
            if (key == null || !Regex.IsMatch(key, @"\A[a-z0-9][a-z0-9._-]{0,63}/[a-z][a-z0-9_-]{0,47}\z"))
                throw new InvalidDataException("Object ID");
            foreach (var value in new[] { x, y, z, angle })
                if (float.IsNaN(value) || Math.Abs(value) > 100000) throw new InvalidDataException("Position");
            Key = key; X = x; Y = y; Z = z; Angle = angle;
        }
    }

    // The disk commit precedes the UI commit. A failed edit never changes history.
    public sealed class Layout
    {
        public const int Limit = 128;
        private const int History = 40;
        private readonly string path;
        private readonly List<Placement[]> snapshots = new List<Placement[]>();
        private int index;
        public IReadOnlyList<Placement> Items => Array.AsReadOnly(snapshots[index]);
        public int Count => snapshots[index].Length;

        public static string FileName(string saveName, int region)
        {
            if (string.IsNullOrWhiteSpace(saveName)) throw new ArgumentException("Missing save name");
            string code = BitConverter.ToString(Encoding.UTF8.GetBytes(saveName)).Replace("-", "");
            return "map-" + code + "-" + region.ToString(CultureInfo.InvariantCulture) + ".xml";
        }

        public Layout(string path)
        {
            this.path = Path.GetFullPath(path);
            var items = new List<Placement>();
            if (File.Exists(this.path))
            {
                var xml = new XmlDocument { XmlResolver = null };
                using (var reader = XmlReader.Create(this.path, new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 131072 }))
                    xml.Load(reader);
                var root = xml.DocumentElement;
                if (root.Name != "layout" || root.GetAttribute("schema") != "1")
                    throw new InvalidDataException("Unsupported layout");
                foreach (XmlNode child in root.ChildNodes)
                {
                    if (child.NodeType == XmlNodeType.Comment) continue;
                    if (!(child is XmlElement e) || e.Name != "item" || items.Count >= Limit || e.HasChildNodes)
                        throw new InvalidDataException("Invalid placement");
                    float Read(string name) => XmlConvert.ToSingle(e.GetAttribute(name));
                    items.Add(new Placement(e.GetAttribute("key"), Read("x"), Read("y"), Read("z"), Read("angle")));
                }
            }
            snapshots.Add(items.ToArray());
        }

        public void Add(Placement value) => Edit(-1, value ?? throw new ArgumentNullException(nameof(value)));
        public void Edit(int slot, Placement value)
        {
            var next = snapshots[index].ToList();
            if (slot == -1 && value != null) next.Add(value);
            else if (value == null) next.RemoveAt(slot);
            else next[slot] = value;
            if (next.Count > Limit) throw new InvalidOperationException("Layout limit");
            Write(next);
            snapshots.RemoveRange(index + 1, snapshots.Count - index - 1);
            snapshots.Add(next.ToArray());
            if (snapshots.Count > History + 1) snapshots.RemoveAt(0);
            index = snapshots.Count - 1;
        }

        public bool CanUndo => index > 0;
        public bool CanRedo => index + 1 < snapshots.Count;
        public bool Undo() => Step(-1);
        public bool Redo() => Step(1);
        private bool Step(int delta)
        {
            int target = index + delta;
            if (target < 0 || target >= snapshots.Count) return false;
            Write(snapshots[target]);
            index = target;
            return true;
        }

        private void Write(IEnumerable<Placement> items)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var w = XmlWriter.Create(temp, new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) }))
                {
                    w.WriteStartElement("layout");
                    w.WriteAttributeString("schema", "1");
                    foreach (var p in items)
                    {
                        w.WriteStartElement("item");
                        w.WriteAttributeString("key", p.Key);
                        w.WriteAttributeString("x", XmlConvert.ToString(p.X));
                        w.WriteAttributeString("y", XmlConvert.ToString(p.Y));
                        w.WriteAttributeString("z", XmlConvert.ToString(p.Z));
                        w.WriteAttributeString("angle", XmlConvert.ToString(p.Angle));
                        w.WriteEndElement();
                    }
                    w.WriteEndElement();
                }
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
