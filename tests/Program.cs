using System;
using System.IO;
using System.Linq;
using RancherKit.Core;

internal static class Program
{
    static void Check(bool ok, string description)
    {
        if (!ok) throw new Exception(description);
        Console.WriteLine("PASS  " + description);
    }

    static void Main()
    {
        ProfileTests.Run(Check);
        ResourceTests.Run(Check);
        StudioTests.Run(Check);
        var root = Path.Combine(Path.GetTempPath(), "RancherKit-" + Guid.NewGuid().ToString("N"));
        void Add(string folder, string xml)
        {
            var dir = Directory.CreateDirectory(Path.Combine(root, folder));
            if (xml != null) File.WriteAllText(Path.Combine(dir.FullName, "package.xml"), xml);
        }
        const string good = "<package schema='1' id='story' name='Story' ru='Сюжет' version='1.0' kind='campaign' />";
        Check(Catalog.Discover(root).Count == 0, "missing catalog");
        try
        {
            Add("story", good);
            var first = Catalog.Discover(root).Single();
            Check(first.Campaign && first.State == Status.Catalogued, "campaign");
            Check(first.Label(true) == "Сюжет" && first.Label(false) == "Story", "RU / EN");
            Add("disabled", "<package schema='1' id='a' name='Mod' kind='mod' enabled='false' version='2.1'/>");
            var mod = Catalog.Discover(root).Single(p => !p.Campaign);
            Check(mod.State == Status.Disabled && mod.Label(true) == "Mod", "disabled, fallback");
            Add("broken", "<package");
            Add("missing", null);
            Add("dtd", "<!DOCTYPE package [<!ENTITY x 'test'>]>" + good);
            Add("large", good + new string(' ', 70000));
            Add("schema", good.Replace("schema='1'", "schema='2'"));
            Add("badid", good.Replace("id='story'", "id='../other'"));
            Add("duplicate", good);
            var all = Catalog.Discover(root);
            Check(all.Count(p => p.State == Status.Duplicate) == 2, "both duplicates");
            Check(all.Count(p => p.State == Status.Invalid) == 6, "six invalid packages isolated");
            Check(all.Count == 9 && all.Single(p => p.Id == "a").State == Status.Disabled, "valid sibling preserved");
        }
        finally
        {
            foreach (var dir in Directory.GetDirectories(root))
            {
                File.Delete(Path.Combine(dir, "package.xml"));
                Directory.Delete(dir);
            }
            Directory.Delete(root);
        }
    }
}
