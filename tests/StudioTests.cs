using System;
using System.IO;
using System.Linq;
using RancherKit.Core;

internal static class StudioTests
{
    internal static void Run(Action<bool, string> check)
    {
        var path = Path.Combine(Path.GetTempPath(), "RancherKit-" + Guid.NewGuid().ToString("N"));
        var dir = Directory.CreateDirectory(Path.Combine(path, "pack")).FullName;
        try
        {
            ResourcePlan Parse(string xml)
            {
                File.WriteAllText(Path.Combine(dir,"package.xml"),
                    $"<package schema='1' id='test' kind='mod' name='Content' version='1.0'><resources>{xml}</resources></package>");
                return ResourcePlan.Read(Catalog.Discover(path).Single());
            }
            void Reject(string xml, string name)
            {
                try { Parse(xml); throw new Exception("accepted " + name); }
                catch (FormatException) { check(true, name); }
            }
            const string slime = "<slime id='ice' base='PINK_SLIME' color='#80DDAA' chance='30' effect='halo'/>";
            const string aura = "<prefab id='halo' particles='flakes'/><particles id='flakes' rate='10' color='#AAFFDD'/>";
            const string grade = "<grade id='soft' color='#887766' strength='0.1' vignette='0.2'/>";
            const string station = "<gadget id='pad' name='Pad' charge='5'><part shape='cube' color='#223355'/></gadget>";
            var p = Parse(slime + aura + grade + station);
            check(p.Variants["ice"].Effect == "halo" && p.Prefabs["halo"].Emitter == "flakes", "slime to particles");
            check(Enumerable.Range(1,10000).Count(i => p.Variants["ice"].Matches(i)) == 3000, "stable variant distribution");
            check(p.Grades["soft"].Vignette == 0.2f, "camera preset");
            check(p.Objects["pad"].Charge == 5 && p.Objects["pad"].Label(true) == "Pad", "charging station fallback");
            Reject(slime, "missing slime effect");
            Reject(aura.Replace("rate='10'", "rate='-1'"), "particle rate");
            Reject(grade.Replace("0.1", "1.1"), "unsafe tint");
            Reject(station.Replace("charge='5'","charge='1.25'"), "integer-only charge");
            Reject(station.Replace("cube", "unknown"), "unknown part");
            Reject(station.Replace("cube", "cube' x='NaN"), "non-finite part");
            Reject("<building id='test' name='Test'/>", "empty building");
            var file = Path.Combine(path,Layout.FileName("A/B",1));
            check(Path.GetDirectoryName(file) == path && file != Path.Combine(path,Layout.FileName("a/b",1)) &&
                Layout.FileName("A/B",1) != Layout.FileName("A/B",2), "slot and region identity");
            var map = new Layout(file);
            var first = new Placement("test/pad", -1.25f, 4, 8, 15);
            var second = new Placement("unknown/gate", 3, 5, 6, 90);
            check(TransformEdit.TryNumber(" -1,25 ", out var comma) && comma == -1.25f, "decimal comma");
            check(TransformEdit.TryNumber("+0.875", out var dot) && dot == 0.875f, "decimal point");
            check(new[] {"12,3,4","NaN","Infinity","", "1e9", "100001"}.All(x => !TransformEdit.TryNumber(x, out _)), "invalid inspector values");
            check(TransformEdit.Delta(-0.25f, 0.5f) == -0.5f && TransformEdit.Delta(0.25f, 0.5f) == 0.5f, "symmetric snapping");
            check(TransformEdit.Delta(-0.17f,0) == -0.17f, "unsnapped drag");
            check(TransformEdit.Set(first, 3, -15).Angle == 345 && TransformEdit.Set(first, 3, 375).Angle == 15, "rotation wrap");
            for (int axis = 0; axis < 3; axis++)
            {
                var changed = TransformEdit.Set(first,axis,3.75f);
                check(changed.Key == first.Key && Enumerable.Range(0,4).All(i => TransformEdit.Value(changed,i) ==
                    (i == axis ? 3.75f : TransformEdit.Value(first,i))), "independent axis " + axis);
            }
            map.Add(first); map.Add(second);
            check(new Layout(file).Items[0].X == -1.25f && new Layout(file).Items[1].Key == second.Key, "disk round trip with missing package");
            map.Edit(0, second);
            check(map.Undo() && map.Items[0] == first && map.Redo() && map.Items[0] == second, "move, undo and redo");
            map.Edit(1,null);
            check(new Layout(file).Count == 1 && new Layout(file + ".bak").Count == 2, "delete and backup");
            map.Undo(); map.Add(first);
            check(!map.Redo() && new Layout(file).Count == 3, "new edit drops redo");
            try { new Placement("test/pad",float.NaN,0,0,0); throw new Exception(); }
            catch (InvalidDataException) { check(true,"reject invalid placement"); }
            File.WriteAllText(file,"<layout schema='2'/>");
            try { new Layout(file); throw new Exception(); }
            catch (InvalidDataException) { check(File.ReadAllText(file).Contains("schema='2'"),"unknown map untouched"); }
            var history = new Layout(Path.Combine(path, "history.xml"));
            check(!history.CanUndo && !history.CanRedo, "initial history state");
            for (int i = 0; i < Layout.Limit; i++) history.Add(first);
            try { history.Add(first); throw new Exception("overflow"); }
            catch (InvalidOperationException) { check(history.Count == Layout.Limit, "map size cap"); }
            for (int i = 0; i < 40; i++) history.Undo();
            check(!history.CanUndo && !history.Undo() && history.CanRedo && history.Count == Layout.Limit - 40, "bounded history");
            Reject("<building id='long' name='Long'>" + string.Concat(Enumerable.Repeat("<part shape='cube' color='#FFAA11'/>",25)) + "</building>", "part cap");
            Reject("<prefab id='dust' particles='missing'/>", "missing emitter");

            var fail = new Layout(Path.Combine(file, "bad.xml"));
            try { fail.Add(first); throw new Exception(); }
            catch (IOException) { check(fail.Count == 0 && !fail.Undo(), "write failure preserves history"); }
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path,true); }
    }
}
