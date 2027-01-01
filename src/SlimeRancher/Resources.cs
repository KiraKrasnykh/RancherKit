using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using HarmonyLib;
using RancherKit.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private sealed class Assets
        {
            internal Dictionary<string, ResourcePlan.Variant> Variants;
            internal Dictionary<string, ResourcePlan.Placeable> Objects;
            internal Dictionary<string, ResourcePlan.Grade> Grades;
            internal readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
            internal readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
            internal readonly HashSet<string> Glow = new HashSet<string>();
            internal readonly Dictionary<string, GameObject> Prefabs = new Dictionary<string, GameObject>();
            internal readonly Dictionary<Identifiable.Id, string> Targets = new Dictionary<Identifiable.Id, string>();

            internal void Release()
            {
                foreach (var obj in Prefabs.Values) Object.Destroy(obj);
                foreach (var obj in Materials.Values) Object.Destroy(obj);
                foreach (var obj in Textures.Values) Object.Destroy(obj);
            }
        }

        private readonly Dictionary<string, Assets> loaded = new Dictionary<string, Assets>();
        private readonly HashSet<string> errors = new HashSet<string>();
        private readonly List<Light> lights = new List<Light>();
        private readonly List<Light> nearest = new List<Light>();
        private Transform templates;
        private int lightLimit;
        private float refreshAt;

        private static Color ParseColor(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out var color)) throw new FormatException(hex);
            return color;
        }

        private void BeginResources(Harmony harmony)
        {
            try
            {
                lightLimit = Mathf.Clamp(Config.Bind("Graphics", "MaxPointLights", 8,
                    "Maximum number of nearby RancherKit point lights (0-32). Restart after changing.").Value, 0, 32);
                templates = new GameObject("RK.Templates").transform;
                templates.gameObject.SetActive(false);
                templates.SetParent(transform, false);
                harmony.Patch(AccessTools.Method(typeof(Identifiable), "OnEnable"),
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(ActorEnabled)));
                harmony.Patch(AccessTools.Method(typeof(Identifiable), "SetModel"),
                    postfix: new HarmonyMethod(typeof(Plugin), nameof(ModelReady)));
                foreach (var p in Catalog.Discover(Packages))
                {
                    if (!p.HasResources || p.State != Status.Catalogued || (p.Campaign && p.Id != active?.Id)) continue;
                    var assets = new Assets();
                    try
                    {
                        BuildAssets(p, assets);
                        loaded.Add(p.Id, assets);
                        foreach (var grade in assets.Grades)
                            grades.Add(new KeyValuePair<string, ResourcePlan.Grade>(p.Id + "/" + grade.Key, grade.Value));
                        Logger.LogInfo($"Resources ready: {p.Id}, textures={assets.Textures.Count}, materials={assets.Materials.Count}, prefabs={assets.Prefabs.Count}");
                    }
                    catch (Exception e)
                    {
                        assets.Release();
                        errors.Add(p.Id);
                        Logger.LogError("Resources failed: " + p.Id + " / " + e.Message);
                    }
                }
            }
            catch (Exception e) { Logger.LogError(e); }
        }

        private void BuildAssets(Package p, Assets assets)
        {
            var plan = ResourcePlan.Read(p);
            assets.Variants = plan.Variants;
            assets.Grades = plan.Grades;
            assets.Objects = plan.Objects;
            foreach (var v in plan.Variants.Values)
                if (!Enum.TryParse(v.Base, out Identifiable.Id slime) || !Enum.IsDefined(typeof(Identifiable.Id), slime))
                    throw new FormatException("Unknown slime " + v.Base);
            foreach (var pair in plan.Attachments)
            {
                if (!Enum.TryParse(pair.Key, out Identifiable.Id id) || !Enum.IsDefined(typeof(Identifiable.Id), id)
                    || id == Identifiable.Id.NONE) throw new FormatException("Unknown actor " + pair.Key);
                assets.Targets.Add(id, pair.Value);
            }
            foreach (var pair in plan.Textures)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = p.Id + "/" + pair.Key };
                assets.Textures.Add(pair.Key, tex);
                if (!ImageConversion.LoadImage(tex, pair.Value, true)) throw new InvalidDataException(pair.Key);
            }
            foreach (var pair in plan.Materials)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Sprites/Default unavailable");
                var mat = new Material(shader) { name = p.Id + "/" + pair.Key };
                assets.Materials.Add(pair.Key, mat);
                mat.color = ParseColor(pair.Value.Color);
                if (pair.Value.Texture != "") mat.mainTexture = assets.Textures[pair.Value.Texture];
            }
            foreach (var pair in plan.Prefabs)
            {
                var spec = pair.Value;
                var obj = new GameObject("RK." + p.Id + "/" + pair.Key);
                assets.Prefabs.Add(pair.Key, obj);
                obj.SetActive(false);
                obj.transform.SetParent(templates, false);
                obj.transform.localPosition = Vector3.up * spec.Height;
                if (spec.Shape != "")
                {
                    var model = GameObject.CreatePrimitive(spec.Shape == "sphere" ? PrimitiveType.Sphere : PrimitiveType.Cube);
                    model.SetActive(false);
                    model.transform.SetParent(obj.transform, false);
                    DestroyImmediate(model.GetComponent<Collider>());
                    model.GetComponent<Renderer>().sharedMaterial = assets.Materials[spec.Material];
                    model.transform.localScale = Vector3.one * spec.Size;
                    model.SetActive(true);
                }
                if (spec.Emitter != "") AddParticles(obj, plan.Emitters[spec.Emitter]);
                if (spec.LightColor == null) continue;
                var light = obj.AddComponent<Light>();
                if (spec.GroundGlow) assets.Glow.Add(pair.Key);
                light.enabled = false;
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.color = ParseColor(spec.LightColor);
                light.range = spec.Range;
                light.intensity = spec.Intensity;
            }
        }

        private string ResourceStatus(Package p)
        {
            if (errors.Contains(p.Id)) return T("Resource error", "Ошибка ресурсов");
            if (loaded.ContainsKey(p.Id)) return T("Resources loaded", "Ресурсы загружены");
            return p.HasResources ? T("Restart required", "Нужен перезапуск") : T("Metadata only", "Только описание");
        }

        // Instances are parented to the owner. Shared textures and materials belong to the plugin.
        public static GameObject SpawnVisual(string packageId, string prefabId, Transform owner)
        {
            if (!instance || !owner || !instance.loaded.TryGetValue(packageId, out var assets)
                || !assets.Prefabs.TryGetValue(prefabId, out var template)) return null;
            var obj = Instantiate(template, owner, false);
            obj.name = template.name;
            var light = obj.GetComponent<Light>();
            if (light)
            {
                instance.lights.Add(light);
                if (assets.Glow.Contains(prefabId)) obj.AddComponent<GroundGlow>().Bind(light);
            }
            obj.SetActive(true);
            return obj;
        }

        private static void ActorEnabled(Identifiable __instance)
        {
            if (!instance || !__instance || !__instance.gameObject.scene.IsValid()) return;
            foreach (var entry in instance.loaded)
            {
                if (!entry.Value.Targets.TryGetValue(__instance.id, out var prefab)) continue;
                try
                {
                    var parent = __instance.transform;
                    var key = entry.Value.Prefabs[prefab].name;
                    bool found = false;
                    for (int i = 0; i < parent.childCount; i++)
                        if (parent.GetChild(i).name == key) { found = true; break; }
                    if (!found) SpawnVisual(entry.Key, prefab, parent);
                }
                catch (Exception e) { instance.Logger.LogError(e); }
            }
        }

        private void UpdateLights()
        {
            if (lights.Count == 0 || Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + 0.2f;
            lights.RemoveAll(l => !l);
            nearest.Clear();
            var camera = Camera.main;
            if (camera && lightLimit > 0)
            {
                var eye = camera.transform.position;
                foreach (var light in lights)
                {
                    if (!light.gameObject.activeInHierarchy) continue;
                    var distance = (light.transform.position - eye).sqrMagnitude;
                    if (distance > 1600f) continue;
                    int index = nearest.Count;
                    while (index > 0 && (nearest[index - 1].transform.position - eye).sqrMagnitude > distance) index--;
                    if (index >= lightLimit) continue;
                    nearest.Insert(index, light);
                    if (nearest.Count > lightLimit) nearest.RemoveAt(lightLimit);
                }
            }
            foreach (var light in lights)
            {
                bool on = nearest.Contains(light);
                if (light.enabled != on) light.enabled = on;
            }
        }
    }
}
