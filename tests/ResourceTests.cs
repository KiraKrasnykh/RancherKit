using System;
using System.IO;
using System.Linq;
using RancherKit.Core;

internal static class ResourceTests
{
    internal static void Run(Action<bool, string> check)
    {
        var path = Path.Combine(Path.GetTempPath(), "RancherKit-" + Guid.NewGuid().ToString("N"));
        var dir = Directory.CreateDirectory(Path.Combine(path, "demo")).FullName;
        const string point = "<prefab id='ember' light='#FF8038' intensity='2.4' range='5.5' height='0.25'/>";
        const string attach = "<attach target='FIRE_SLIME' prefab='ember'/>";
        ResourcePlan Parse(string xml, bool enabled = true)
        {
            File.WriteAllText(Path.Combine(dir, "package.xml"),
                $"<package schema='1' id='demo' kind='mod' enabled='{(enabled ? "true" : "false")}' name='Demo' version='0.0.3'><resources>{xml}</resources></package>");
            return ResourcePlan.Read(Catalog.Discover(path).Single());
        }
        void Invalid(string xml, string why, bool enabled = true)
        {
            try { Parse(xml, enabled); }
            catch (Exception ex) when (ex is FormatException || ex is InvalidDataException)
            { check(true, why); return; }
            throw new Exception("Invalid resource accepted: " + why);
        }
        try
        {
            var light = Parse(attach + point);
            check(light.Attachments["FIRE_SLIME"] == "ember" && light.Prefabs["ember"].Range == 5.5f &&
                light.Prefabs["ember"].Intensity == 2.4f, "light plan, forward reference");
            check(Parse(point.Replace("height=", "groundGlow='true' height=")).Prefabs["ember"].GroundGlow,
                "optional projected glow");
            Invalid(point.Replace("height=", "groundGlow='maybe' height="), "invalid glow setting");
            Invalid("<prefab id='test' shape='cube' material='mat' groundGlow='true'/><material id='mat'/>", "glow without light");
            var bytes = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
            var png = Path.Combine(dir, "tile.png");
            File.WriteAllBytes(png, bytes);
            const string texture = "<texture id='tile' file='tile.png'/>";
            var mesh = Parse(texture + "<material id='paint' texture='tile'/><prefab id='ball' material='paint' shape='sphere'/>");
            check(mesh.Textures["tile"].SequenceEqual(bytes) && mesh.Materials["paint"].Texture == "tile" &&
                mesh.Prefabs["ball"].Material == "paint", "texture -> material -> prefab");
            bytes[16] = 1;
            File.WriteAllBytes(png, bytes);
            Invalid(texture, "oversized PNG dimensions");
            File.WriteAllText(png, "bad");
            Invalid(texture, "invalid PNG");
            Invalid(texture.Replace("tile.png", "../tile.png"), "reject traversal");
            Invalid(attach, "missing prefab");
            Invalid(point + point, "duplicate resource");
            Invalid(point + attach + attach, "duplicate actor binding");
            Invalid(point.Replace("5.5", "NaN"), "reject NaN");
            Invalid(point.Replace("2.4", "100"), "intensity bound");
            Invalid(point.Replace("#FF8038", "red"), "invalid color");
            Invalid("<material id='paint' texture='missing'/>", "missing texture");
            Invalid("<prefab id='orb' shape='sphere' material='missing'/>", "missing material");
            Invalid(point, "disabled resources", false);
            Invalid("<script id='test'/>", "unknown resource");
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }
}
