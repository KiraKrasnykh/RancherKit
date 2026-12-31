using System;
using System.IO;
using System.Linq;
using RancherKit.Core;

internal static class ProfileTests
{
    internal static void Run(Action<bool, string> check)
    {
        var path = Path.Combine(Path.GetTempPath(), "RancherKit-" + Guid.NewGuid().ToString("N"));
        var packages = Path.Combine(path, "packages");
        var root = Path.Combine(path, "storage");
        var store = new ProfileStore(root, packages);
        void Add(string id, string options = "profile='isolated'", string folder = null)
        {
            var dir = Directory.CreateDirectory(Path.Combine(packages, folder ?? id));
            File.WriteAllText(Path.Combine(dir.FullName, "package.xml"),
                $"<package schema='1' id='{id}' name='Example' version='1.0' kind='campaign' {options}/>");
        }
        void Reject(string id)
        {
            try { store.Select(id); throw new Exception("Unexpected activation " + id); }
            catch (InvalidDataException) { check(true, "reject " + id); }
        }
        try
        {
            check(store.Read() == null && !Directory.Exists(root), "original without writes");
            Add("alpha"); Add("beta"); Add("off", "enabled='false' profile='isolated'");
            Add("legacy", ""); Add("dot.", folder: "dot"); Add("dup"); Add("dup", folder: "dup2");
            store.Select("alpha");
            var first = store.Read();
            var a = store.Prepare(first);
            File.WriteAllText(Path.Combine(a, "Twin.sav"), "A");
            store.Select("beta");
            var b = new ProfileStore(root, packages).Prepare(store.Read());
            check(first.Id == "alpha" && a != b && !File.Exists(Path.Combine(b, "Twin.sav")), "session snapshot");
            File.WriteAllText(Path.Combine(b, "Twin.sav"), "B");
            Reject("off"); Reject("legacy"); Reject("../alpha"); Reject("dot."); Reject("dup"); Reject("missing");
            check(store.Read().Id == "beta", "rejection preserves marker");
            store.Select("alpha");
            check(File.ReadAllText(Path.Combine(store.Prepare(store.Read()), "Twin.sav")) == "A", "same save names");
            Add("alpha", "enabled='false' profile='isolated'");
            try { store.Read(); throw new Exception("Disabled campaign restored"); }
            catch (InvalidDataException) { check(true, "disabled on restart"); }
            File.WriteAllText(Path.Combine(root, "active.txt"), "../beta");
            try { store.Read(); throw new Exception("Invalid marker restored"); }
            catch (InvalidDataException) { check(true, "tampered marker"); }
            store.Select("");
            check(store.Read() == null && Directory.GetFiles(root, "*.tmp").Length == 0 &&
                  File.ReadAllText(Path.Combine(b, "Twin.sav")) == "B", "original restored, data retained");
        }
        finally
        {
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }
}
