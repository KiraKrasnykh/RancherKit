using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;

namespace RancherKit.Core
{
    // Plans are package-local. No Unity references or executable asset types.
    public sealed partial class ResourcePlan
    {
        public sealed class Surface
        {
            public string Color { get; internal set; }
            public string Texture { get; internal set; }
        }

        public sealed class Prefab
        {
            public string Emitter { get; internal set; }
            public string Shape { get; internal set; }
            public string Material { get; internal set; }
            public float Size { get; internal set; }
            public bool GroundGlow { get; internal set; }
            public string LightColor { get; internal set; }
            public float Range { get; internal set; }
            public float Intensity { get; internal set; }
            public float Height { get; internal set; }
        }

        public Dictionary<string, byte[]> Textures { get; } = new Dictionary<string, byte[]>();
        public Dictionary<string, Surface> Materials { get; } = new Dictionary<string, Surface>();
        public Dictionary<string, Prefab> Prefabs { get; } = new Dictionary<string, Prefab>();
        public Dictionary<string, string> Attachments { get; } = new Dictionary<string, string>();

        private static string Color(string value)
        {
            if (!Regex.IsMatch(value, @"\A#[0-9a-fA-F]{6}\z")) throw new FormatException("Expected #RRGGBB");
            return value;
        }

        private static float Number(XmlElement node, string key, float min, float max, float fallback)
        {
            if (!node.HasAttribute(key)) return fallback;
            if (!float.TryParse(node.GetAttribute(key), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                || float.IsNaN(n) || n < min || n > max) throw new FormatException("Invalid " + key);
            return n;
        }

        private static byte[] ReadTexture(string folder, string file)
        {
            if (!Regex.IsMatch(file, @"\A[a-zA-Z0-9_-]{1,64}\.png\z"))
                throw new FormatException("Expected a local .png filename");
            var path = Path.Combine(folder, file);
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked texture");
            using (var stream = File.OpenRead(path))
            {
                if (stream.Length < 33 || stream.Length > 4194304) throw new InvalidDataException("PNG size");
                using (var reader = new BinaryReader(stream))
                {
                    var bytes = reader.ReadBytes((int)stream.Length);
                    if (BitConverter.ToString(bytes, 0, 16) != "89-50-4E-47-0D-0A-1A-0A-00-00-00-0D-49-48-44-52")
                        throw new InvalidDataException("PNG header");
                    foreach (var offset in new[] {16, 20})
                    {
                        int n = System.Net.IPAddress.NetworkToHostOrder(BitConverter.ToInt32(bytes, offset));
                        if (n < 1 || n > 2048) throw new InvalidDataException("PNG dimensions");
                    }
                    return bytes;
                }
            }
        }

        public static ResourcePlan Read(Package package)
        {
            if (package == null || package.State != Status.Catalogued || !package.HasResources)
                throw new InvalidDataException("Inactive package or no resources");
            var result = new ResourcePlan();
            var ids = new HashSet<string>();
            int count = 0;
            foreach (XmlNode child in package.Resources.ChildNodes)
            {
                if (child.NodeType == XmlNodeType.Comment) continue;
                if (!(child is XmlElement e) || ++count > 64 || (e.HasChildNodes && e.Name != "building" && e.Name != "gadget"))
                    throw new FormatException("Expected up to 64 resource elements");
                string Attr(string key) => e.GetAttribute(key);
                string id = Attr("id");
                if (e.Name != "attach" && (!Regex.IsMatch(id, @"\A[a-z][a-z0-9_-]{0,47}\z") || !ids.Add(id)))
                    throw new FormatException("Invalid or duplicate resource ID: " + id);
                switch (e.Name)
                {
                    case "texture":
                        if (result.Textures.Count >= 4) throw new FormatException("Too many textures");
                        result.Textures.Add(id, ReadTexture(package.Folder, Attr("file")));
                        break;
                    case "material":
                        result.Materials.Add(id, new Surface { Texture = Attr("texture"),
                            Color = e.HasAttribute("color") ? Color(Attr("color")) : "#FFFFFF" });
                        break;
                    case "prefab":
                        var shape = Attr("shape");
                        if (shape != "" && shape != "sphere" && shape != "cube") throw new FormatException("Unknown shape");
                        if ((shape == "") != (Attr("material") == "") || (shape == "" && !e.HasAttribute("light") && Attr("particles") == ""))
                            throw new FormatException("Expected shape with material or light");
                        if (e.HasAttribute("groundGlow") && (!e.HasAttribute("light") ||
                            (Attr("groundGlow") != "true" && Attr("groundGlow") != "false")))
                            throw new FormatException("Invalid ground glow");
                        result.Prefabs.Add(id, new Prefab {
                            Emitter = Attr("particles"), GroundGlow = Attr("groundGlow") == "true", Shape = shape, Material = Attr("material"), Size = Number(e, "size", 0.01f, 4, 1),
                            LightColor = e.HasAttribute("light") ? Color(Attr("light")) : null,
                            Range = Number(e, "range", 0.1f, 15, 5), Intensity = Number(e, "intensity", 0, 8, 2),
                            Height = Number(e, "height", -5, 5, 0) });
                        break;
                    case "attach":
                        string target = Attr("target");
                        if (!Regex.IsMatch(target, @"\A[A-Z][A-Z0-9_]{0,63}\z") || result.Attachments.ContainsKey(target))
                            throw new FormatException("Invalid or repeated target " + target);
                        result.Attachments.Add(target, Attr("prefab"));
                        break;
                    default: result.ParseContent(e, id); break;
                }
            }
            if (ids.Count == 0) throw new FormatException("Empty resources");
            foreach (var m in result.Materials.Values)
                if (m.Texture != "" && !result.Textures.ContainsKey(m.Texture)) throw new FormatException("Missing texture");
            foreach (var p in result.Prefabs.Values)
                if (p.Material != "" && !result.Materials.ContainsKey(p.Material)) throw new FormatException("Missing material");
            foreach (var name in result.Attachments.Values)
                if (!result.Prefabs.ContainsKey(name)) throw new FormatException("Missing prefab");
            result.ValidateContent();
            return result;
        }
    }
}
