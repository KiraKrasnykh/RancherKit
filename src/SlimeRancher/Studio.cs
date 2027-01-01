using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RancherKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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
        private TMP_Text title, hints, info;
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
                if (editing) EditorInput(camera);
                UpdateHud();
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
            editing = false;
            moving = -1;
            if (preview) Destroy(preview);
            if (hud) Destroy(hud);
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


        private Material Finish(string color)
        {
            if (finishes.TryGetValue(color, out var cached) && cached) return cached;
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
            finishes[color] = mat;
            return mat;
        }

        private GameObject Assemble(string key, Vector3 pos, float yaw, bool ghost)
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
                    obj.GetComponent<Renderer>().sharedMaterial = Finish(ghost ? "#68E7CE" : part.Color);
                }
                if (!ghost && spec.Effect != "") SpawnVisual(key.Split('/')[0], spec.Effect, root.transform);
                return root;
            }
            catch { Destroy(root); throw; }
        }

        // Unchanged placements keep their effects and scene objects across edits.
        private Dictionary<Placement, GameObject> instances = new Dictionary<Placement, GameObject>();

        private void RebuildWorld()
        {
            CancelMove();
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

        private void CancelMove()
        {
            if (moving >= 0 && moving < placed.Count && placed[moving]) placed[moving].SetActive(true);
            moving = -1;
            if (preview) Destroy(preview);
            preview = null;
        }

        private void ToggleStudio()
        {
            CancelMove();
            if (selected == null) { Notice(T("No building packs", "Нет пакетов построек")); return; }
            editing = !editing;
            noticeUntil = 0;
        }

        private void CommitEdit(Action edit)
        {
            try { edit(); }
            catch (Exception e) { Logger.LogWarning(e.Message); Notice(T("Cannot save layout", "Не удалось записать карту")); return; }
            RebuildWorld();
            Notice(T("Saved", "Сохранено"));
        }

        private bool Aim(Camera camera)
        {
            var ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            if (!Physics.Raycast(ray, out var hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.rigidbody || hit.normal.y < 0.6f) return false;
            pointer = hit.point;
            if (grid)
            {
                var snap = new Vector3(Mathf.Round(pointer.x * 2) / 2, pointer.y + 0.6f, Mathf.Round(pointer.z * 2) / 2);
                if (!Physics.Raycast(snap, Vector3.down, out var floor, 1.2f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || floor.rigidbody || floor.normal.y < 0.6f) return false;
                pointer = floor.point;
            }
            return true;
        }

        private int Nearest()
        {
            int found = -1;
            float best = 2.25f;
            for (int i = 0; i < placed.Count; i++)
            {
                if (!placed[i]) continue;
                float d = (placed[i].transform.position - pointer).sqrMagnitude;
                if (d < best) { found = i; best = d; }
            }
            return found;
        }

        private void Place()
        {
            if (!canBuild) return;
            var p = new Placement(selected, pointer.x, pointer.y, pointer.z, angle);
            CommitEdit(() => layout.Edit(moving, p));
        }

        private void EditorInput(Camera camera)
        {
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (ctrl && Input.GetKeyDown(KeyCode.Z)) { if (layout.CanUndo) CommitEdit(() => layout.Undo()); return; }
            if (ctrl && Input.GetKeyDown(KeyCode.Y)) { if (layout.CanRedo) CommitEdit(() => layout.Redo()); return; }
            if (Input.GetKeyDown(KeyCode.Backspace)) { CancelMove(); return; }
            if (Input.GetKeyDown(KeyCode.F6))
            {
                CancelMove();
                var keys = palette.Keys.ToList();
                selected = keys[(keys.IndexOf(selected) + 1) % keys.Count];
            }
            if (Input.GetKeyDown(KeyCode.R)) angle = (angle + 15) % 360;
            if (Input.GetKeyDown(KeyCode.G)) grid = !grid;
            bool surface = Aim(camera);
            if (surface && moving < 0 && (Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.M)))
            {
                int i = Nearest();
                if (i < 0) { Notice(T("Aim at the base", "Наведи на основание")); return; }
                if (Input.GetKeyDown(KeyCode.X)) { CommitEdit(() => layout.Edit(i, null)); return; }
                CancelMove();
                moving = i;
                placed[i].SetActive(false);
                selected = layout.Items[i].Key;
                angle = layout.Items[i].Angle;
            }
            canBuild = surface && palette[selected].Rank <= rank && (layout.Count < Layout.Limit || moving >= 0);
            if (canBuild && !preview) preview = Assemble(selected, pointer, angle, true);
            if (preview)
            {
                preview.SetActive(canBuild);
                if (canBuild) preview.transform.SetPositionAndRotation(pointer, Quaternion.Euler(0, angle, 0));
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Place();
        }

        private TMP_Text HudLine(float y, int size, Color color)
        {
            var obj = new GameObject("Text", typeof(RectTransform));
            var rect = (RectTransform)obj.transform;
            rect.SetParent(hud.transform, false);
            var text = obj.AddComponent<TextMeshProUGUI>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, y);
            rect.sizeDelta = new Vector2(930, 32);
            text.font = font;
            text.fontSize = size;
            text.richText = false;
            text.raycastTarget = false;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            return text;
        }

        private void UpdateHud()
        {
            bool notifying = noticeUntil > Time.unscaledTime;
            if (!editing && !notifying) { if (hud) hud.SetActive(false); return; }
            if (!hud)
            {
                hud = new GameObject("RancherKit Studio", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                var canvas = hud.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 29990;
                var scale = hud.GetComponent<CanvasScaler>();
                scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.matchWidthOrHeight = 0;
                scale.referenceResolution = new Vector2(1280,720);
                var strip = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                var r = (RectTransform)strip.transform;
                r.SetParent(hud.transform, false);
                r.anchorMin = r.anchorMax = new Vector2(0.5f,1);
                r.sizeDelta = new Vector2(960, 105);
                r.anchoredPosition = new Vector2(0,-68);
                strip.GetComponent<Image>().color = new Color32(17,35,55,234);
                title = HudLine(-38, 23, Mint);
                hints = HudLine(-70, 19, Color.white);
                info = HudLine(-98, 17, new Color32(190,213,226,255));
            }
            hud.SetActive(true);
            if (!editing) { title.text = "RANCHERKIT"; hints.text = notice; info.text = ""; return; }
            var spec = palette[selected];
            var state = spec.Rank > rank ? "7Zee " + spec.Rank : !canBuild ? T("Unavailable", "Недоступно") :
                moving >= 0 ? T("Move", "Перенос") : T("Place", "Установка");
            title.text = $"STUDIO   /   {spec.Label(ru)}     {angle:0}°     {layout.Count}/{Layout.Limit}     " + (notifying ? notice : state);
            hints.text = T("F6  Next     R  Rotate     Enter  Place     M  Move     X  Remove     F7  Exit",
                "F6  Выбор     R  Поворот     Enter  Поставить     M  Перенос     X  Убрать     F7  Выход");
            info.text = T("G  Grid ", "G  Сетка ") + (grid ? "0.5" : "—") +
                T("      Backspace  Cancel      Ctrl+Z / Y  Undo / Redo      F8  Filter",
                "      Backspace  Отмена      Ctrl+Z / Y  Назад / Вперёд      F8  Фильтр");
        }
    }
}
