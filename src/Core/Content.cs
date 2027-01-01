using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Xml;

namespace RancherKit.Core
{
    public sealed partial class ResourcePlan
    {
        public sealed class Variant
        {
            public string Base, Color, Effect;
            public float Speed, Jump, Chance;
            // Keep the result stable across reloads, independent of Unity's global random state.
            public bool Matches(long actorId)
            {
                long n = actorId % 10000;
                return (n * 7919 + 104729) % 10000 < Chance * 100;
            }
        }

        public sealed class Emitter
        {
            public string Color;
            public float Rate, Life, Speed, Size, Radius;
        }

        public sealed class Grade
        {
            public string Color;
            public float Strength, Vignette;
        }

        public sealed class Part
        {
            public string Shape, Color;
            public float X, Y, Z, Width, Height, Depth, Tilt;
        }

        public sealed class Placeable
        {
            public string Name, Russian, Effect;
            public float Radius;
            public int Charge, Rank;
            public readonly List<Part> Parts = new List<Part>();
            public string Label(bool ru) => ru && Russian != "" ? Russian : Name;
        }

        public readonly Dictionary<string, Variant> Variants = new Dictionary<string, Variant>();
        public readonly Dictionary<string, Emitter> Emitters = new Dictionary<string, Emitter>();
        public readonly Dictionary<string, Grade> Grades = new Dictionary<string, Grade>();
        public readonly Dictionary<string, Placeable> Objects = new Dictionary<string, Placeable>();

        private static int Integer(XmlElement node, string key, int min, int max, int fallback)
        {
            float n = Number(node, key, min, max, fallback);
            if ((int)n != n) throw new FormatException("Expected integer " + key);
            return (int)n;
        }

        private void ParseContent(XmlElement e, string id)
        {
            string A(string field) => e.GetAttribute(field);
            float N(string field, float min, float max, float fallback) => Number(e, field, min, max, fallback);
            switch (e.Name)
            {
                case "slime":
                    if (!Regex.IsMatch(A("base"), @"\A[A-Z][A-Z0-9_]*_SLIME\z")) throw new FormatException("Slime base");
                    Variants.Add(id, new Variant { Base = A("base"), Color = Color(A("color")), Effect = A("effect"),
                        Speed = N("speed", 0.25f, 3, 1), Jump = N("jump", 0.25f, 3, 1), Chance = N("chance", 0, 100, 100) });
                    break;
                case "particles":
                    Emitters.Add(id, new Emitter { Color = Color(A("color")), Rate = N("rate", 0.1f, 40, 6),
                        Life = N("life", 0.1f, 5, 1), Speed = N("speed", 0, 5, 0.4f),
                        Size = N("size", 0.01f, 0.6f, 0.06f), Radius = N("radius", 0.01f, 4, 0.6f) });
                    break;
                case "grade":
                    Grades.Add(id, new Grade { Color = Color(A("color")), Strength = N("strength", 0, 0.35f, 0.06f),
                        Vignette = N("vignette", 0, 0.7f, 0.15f) });
                    break;
                case "building":
                case "gadget":
                    var obj = new Placeable { Name = A("name"), Russian = A("ru"), Effect = A("effect"),
                        Rank = Integer(e, "rank", 0, 100, 0), Radius = N("radius", 0.5f, 8, 3),
                        Charge = e.Name == "gadget" ? Integer(e, "charge", 1, 100, 10) : 0 };
                    if (obj.Name.Trim().Length == 0 || obj.Name.Length > 60 || obj.Russian.Length > 60)
                        throw new FormatException("Invalid object name");
                    foreach (XmlNode child in e.ChildNodes)
                    {
                        if (child.NodeType == XmlNodeType.Comment) continue;
                        if (!(child is XmlElement part) || part.Name != "part" || part.HasChildNodes || obj.Parts.Count >= 24)
                            throw new FormatException("Expected up to 24 parts");
                        var shape = part.GetAttribute("shape");
                        if (shape != "cube" && shape != "sphere" && shape != "cylinder") throw new FormatException("Part shape");
                        float Axis(string key) => Number(part, key, -12, 12, 0);
                        float Scale(string key) => Number(part, key, 0.02f, 12, 1);
                        obj.Parts.Add(new Part { Shape = shape, Color = Color(part.GetAttribute("color")),
                            X = Axis("x"), Y = Axis("y"), Z = Axis("z"), Width = Scale("w"), Height = Scale("h"),
                            Depth = Scale("d"), Tilt = Number(part, "tilt", -180, 180, 0) });
                    }
                    if (obj.Parts.Count == 0) throw new FormatException("Object has no parts");
                    Objects.Add(id, obj);
                    break;
                default: throw new FormatException("Unknown resource: " + e.Name);
            }
        }

        private void ValidateContent()
        {
            void Check(string id)
            {
                if (id != "" && !Prefabs.ContainsKey(id)) throw new FormatException("Missing effect " + id);
            }
            foreach (var v in Variants.Values) Check(v.Effect);
            foreach (var p in Objects.Values) Check(p.Effect);
            foreach (var p in Prefabs.Values)
                if (p.Emitter != "" && !Emitters.ContainsKey(p.Emitter)) throw new FormatException("Missing particles " + p.Emitter);
        }
    }
}
