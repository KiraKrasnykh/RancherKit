using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RancherKit.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private string studioRoot, worldFile;
        private SceneContext world;
        private Layout layout;
        private readonly List<GameObject> placed = new List<GameObject>();
        private readonly SortedDictionary<string, ResourcePlan.Placeable> palette =
            new SortedDictionary<string, ResourcePlan.Placeable>(StringComparer.Ordinal);
        private readonly Dictionary<string, Material> finishes = new Dictionary<string, Material>();
        private string selected, notice;
        private int moving = -1;
        private float angle, noticeUntil, nextPulse;
        private bool editing, grid = true, canBuild;
        private Vector3 pointer;
        private GameObject preview, hud;
        private int rank;
        private bool studioFault;
        private int region;

        private void Notice(string text)
        {
            notice = text;
            noticeUntil = Time.unscaledTime + 2.5f;
        }

        private void WorldUpdate()
        {
            try
            {
                if (Levels.isSpecialNonAlloc())
                {
                    if (worldFile != null) UnloadStudio();
                    studioFault = false;
                    return;
                }
                if (studioFault) return;
                var scene = SRSingleton<SceneContext>.Instance;
                var game = SRSingleton<GameContext>.Instance;
                if (editing)
                {
                    if (!scene || world != scene || !studioCamera || !world.TimeDirector || !scene.RegionRegistry ||
                        !game || !game.AutoSaveDirector ||
                        !world.TimeDirector.ExactlyOnePauser() || game.AutoSaveDirector.IsLoadingGame() ||
                        region != (int)scene.RegionRegistry.GetCurrentRegionSetId())
                    { EndEditor(); return; }
                    UpdateGrade(studioCamera);
                    EditorInput();
                    return;
                }
                var camera = Camera.main;
                if (!scene || !game || !camera || !scene.Player || !scene.RegionRegistry ||
                    !scene.ProgressDirector || !scene.PlayerState || !game.AutoSaveDirector ||
                    game.AutoSaveDirector.IsLoadingGame()) return;
                var set = (int)scene.RegionRegistry.GetCurrentRegionSetId();
                if (set < 0) return;
                if (world != scene || set != region || worldFile == null)
                {
                    string slot = game.AutoSaveDirector.SavedGame.GetName();
                    if (string.IsNullOrWhiteSpace(slot)) return;
                    LoadStudio(scene, slot, set);
                }
                UpdateGrade(camera);
                if (Time.timeScale <= 0) return;
                if (Time.time >= nextPulse)
                {
                    nextPulse = Time.time + 1;
                    int level = world.ProgressDirector.GetProgress(ProgressDirector.ProgressType.CORPORATE_PARTNER);
                    if (level != rank) { rank = level; RebuildWorld(); }
                    ChargePlayer();
                }
                if (Input.GetKeyDown(KeyCode.F7)) ToggleStudio();
                if (!editing) DrawToast();
            }
            catch (Exception ex)
            {
                Logger.LogError(ex);
                UnloadStudio();
                studioFault = true;
            }
        }

        private void LoadStudio(SceneContext scene, string slot, int set)
        {
            UnloadStudio();
            world = scene;
            region = set;
            rank = scene.ProgressDirector.GetProgress(ProgressDirector.ProgressType.CORPORATE_PARTNER);
            foreach (var package in loaded)
                foreach (var item in package.Value.Objects)
                    palette.Add(package.Key + "/" + item.Key, item.Value);
            selected = palette.FirstOrDefault(x => x.Value.Rank <= rank).Key ?? palette.Keys.FirstOrDefault();
            worldFile = Path.Combine(sessionPath ?? studioRoot, "Studio", Layout.FileName(slot, set));
            layout = new Layout(worldFile);
            RebuildWorld();
            Logger.LogInfo($"Studio: region {set}, {palette.Count} templates, {layout.Count} placements");
        }

        private void UnloadStudio()
        {
            EndEditor();
            moving = -1;
            if (preview) Destroy(preview);
            if (hud) Destroy(hud);
            surface = null;
            if (pass) pass.enabled = false;
            foreach (var go in placed) if (go) Destroy(go);
            placed.Clear();
            instances.Clear();
            palette.Clear();
            worldFile = null;
            layout = null;
            noticeUntil = nextPulse = 0;
            world = null;
        }

        // Keep the palette readable even in areas with strong global lighting.
        private readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

        private void Shade(GameObject part, PrimitiveType shape)
        {
            var filter = part.GetComponent<MeshFilter>();
            if (!meshes.TryGetValue(shape, out var mesh) || !mesh)
            {
                var source = filter.sharedMesh;
                if (!source.isReadable) return;
                mesh = Instantiate(source);
                mesh.name = "RK." + shape;
                var normals = mesh.normals;
                var colors = new Color[normals.Length];
                var sun = new Vector3(-0.45f, 0.8f, -0.3f).normalized;
                for (int i = 0; i < colors.Length; i++)
                {
                    float v = 0.77f + 0.23f * Vector3.Dot(normals[i], sun);
                    colors[i] = new Color(v, v, v, 1);
                }
                mesh.colors = colors;
                meshes[shape] = mesh;
            }
            filter.sharedMesh = mesh;
        }


        private Material Finish(string color, bool ghost)
        {
            string key = ghost ? "preview" + color : color;
            if (finishes.TryGetValue(key, out var cached) && cached) return cached;
            var shader = Shader.Find("Hidden/Internal-Colored");
            bool vertexColors = shader && shader.isSupported;
            if (!vertexColors) shader = Shader.Find("Unlit/Color");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("No building shader");
            var mat = new Material(shader) { color = ParseColor(color), name = "RK." + color };
            if (vertexColors)
            {
                mat.renderQueue = (int)RenderQueue.Geometry;
                mat.SetInt("_SrcBlend", (int)BlendMode.One);
                mat.SetInt("_DstBlend", (int)BlendMode.Zero);
                mat.SetInt("_Cull", (int)CullMode.Back);
                mat.SetInt("_ZWrite", 1);
                mat.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            }
            if (ghost) mat.color = Color.Lerp(mat.color, Mint, 0.48f);
            finishes[key] = mat;
            return mat;
        }

        private GameObject Assemble(string key, Vector3 pos, float yaw, bool ghost, bool icon = false)
        {
            var spec = palette[key];
            var root = new GameObject(ghost ? "RK.Preview" : "RK." + key);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            try
            {
                foreach (var part in spec.Parts)
                {
                    var shape = part.Shape == "cube" ? PrimitiveType.Cube :
                        part.Shape == "sphere" ? PrimitiveType.Sphere : PrimitiveType.Cylinder;
                    var obj = GameObject.CreatePrimitive(shape);
                    obj.transform.SetParent(root.transform, false);
                    obj.transform.localPosition = new Vector3(part.X, part.Y, part.Z);
                    obj.transform.localRotation = Quaternion.Euler(0, 0, part.Tilt);
                    obj.transform.localScale = new Vector3(part.Width,
                        shape == PrimitiveType.Cylinder ? part.Height / 2 : part.Height, part.Depth);
                    // Decoration cannot trap the player or block original ranch interactions.
                    DestroyImmediate(obj.GetComponent<Collider>());
                    Shade(obj, shape);
                    obj.GetComponent<Renderer>().sharedMaterial = Finish(part.Color, ghost);
                }
                if (!ghost && !icon && spec.Effect != "") SpawnVisual(key.Split('/')[0], spec.Effect, root.transform);
                return root;
            }
            catch { Destroy(root); throw; }
        }

        // Unchanged placements keep their effects and scene objects across edits.
        private Dictionary<Placement, GameObject> instances = new Dictionary<Placement, GameObject>();

        private void RebuildWorld()
        {
            StopPreview();
            var next = new Dictionary<Placement, GameObject>();
            placed.Clear();
            foreach (var p in layout.Items)
            {
                GameObject obj = null;
                if (palette.TryGetValue(p.Key, out var spec) && spec.Rank <= rank)
                {
                    if (!instances.TryGetValue(p, out obj) || !obj)
                        obj = Assemble(p.Key, new Vector3(p.X, p.Y, p.Z), p.Angle, false);
                    next.Add(p, obj);
                }
                placed.Add(obj);
            }
            foreach (var pair in instances)
                if (!next.ContainsKey(pair.Key) && pair.Value) { pair.Value.SetActive(false); Destroy(pair.Value); }
            instances = next;
        }

        private void ChargePlayer()
        {
            int amount = 0;
            var player = world.Player.transform.position;
            var items = layout.Items;
            for (int i = 0; i < placed.Count; i++)
            {
                if (!placed[i] || !placed[i].activeInHierarchy) continue;
                var spec = palette[items[i].Key];
                if (spec.Charge > amount && (placed[i].transform.position - player).sqrMagnitude <= spec.Radius * spec.Radius)
                    amount = spec.Charge;
            }
            var state = world.PlayerState;
            if (amount > 0 && state.GetCurrEnergy() < state.GetMaxEnergy())
                state.SetEnergy(Math.Min(state.GetMaxEnergy(), state.GetCurrEnergy() + amount));
        }

    }
}
