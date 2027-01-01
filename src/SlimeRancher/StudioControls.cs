using System;
using System.Collections.Generic;
using System.Linq;
using RancherKit.Core;
using UnityEngine;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private StudioSurface surface;
        private Camera studioCamera;
        private StudioGrid floorGrid;
        private TimeDirector pausedByStudio;
        private readonly List<Canvas> hidden = new List<Canvas>();
        private readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();
        private Vector3 home;
        private Quaternion homeRotation;
        private int chosen = -1, dragAxis = -1;
        private bool placing, sceneTab, help, clean;
        private int stepIndex = 1;
        private readonly float[] steps = { 0.1f, 0.5f, 1, 2 };
        private float Step => steps[stepIndex];
        private Vector2 mouse, dragStart, dragVector;
        private Placement dragOrigin, dragged;
        private int field = -1, scroll;
        private string query = "", entry = "";
        private bool replaceEntry;
        private bool HasSelection => chosen >= 0 && chosen < placed.Count && placed[chosen];
        private Placement Current => dragged ?? (HasSelection ? layout.Items[chosen] : null);
        private static Vector3 Position(Placement p) => new Vector3(p.X, p.Y, p.Z);
        private static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;
        private Transform Rig => studioCamera.transform;

        private void ToggleStudio()
        {
            if (editing) { EndEditor(); return; }
            if (!world || !world.TimeDirector || world.TimeDirector.HasPauser() ||
                world.TimeDirector.IsFastForwarding() || !Camera.main) return;
            if (selected == null) { Notice(T("Install a building pack", "Установите пакет построек")); return; }
            var camera = Camera.main;
            world.TimeDirector.Pause();
            pausedByStudio = world.TimeDirector;
            editing = true;
            foreach (var canvas in FindObjectsOfType<Canvas>())
                if (canvas.enabled && canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace &&
                    canvas.gameObject != hud && (canvas.name == "HudUI" || canvas.name.StartsWith("TutorialPopupUI")))
                { hidden.Add(canvas); canvas.enabled = false; }

            studioCamera = new GameObject("RK.StudioCamera").AddComponent<Camera>();
            studioCamera.CopyFrom(camera);
            studioCamera.depth = camera.depth + 100;
            studioCamera.enabled = true;
            floorGrid = studioCamera.gameObject.AddComponent<StudioGrid>();
            studioCamera.fieldOfView = 55;
            studioCamera.nearClipPlane = 0.08f;
            homeRotation = Quaternion.Euler(25, camera.transform.eulerAngles.y, 0);
            home = camera.transform.position + Vector3.up * 3 - Quaternion.Euler(0, camera.transform.eulerAngles.y, 0) * Vector3.forward * 3;
            Rig.SetPositionAndRotation(home, homeRotation);
            noticeUntil = 0;
            help = clean = sceneTab = false;
            query = ""; scroll = 0; field = -1; angle = 0;
            int nearest = -1;
            float best = 12 * 12;
            for (int i = 0; i < placed.Count; i++)
            {
                if (!placed[i]) continue;
                float sq = (placed[i].transform.position - camera.transform.position).sqrMagnitude;
                if (sq < best) { best = sq; nearest = i; }
            }
            SelectItem(nearest);
            if (HasSelection) Focus();
        }

        private void OnDisable()
        {
            EndEditor();
            if (hud) hud.SetActive(false);
        }

        private void EndEditor()
        {
            if (!editing) return;
            editing = false;
            if (pausedByStudio) pausedByStudio.Unpause();
            pausedByStudio = null;
            foreach (var canvas in hidden) if (canvas) canvas.enabled = true;
            hidden.Clear();
            if (studioCamera) { studioCamera.enabled = false; Destroy(studioCamera.gameObject); }
            studioCamera = null;
            StopPreview();
            chosen = -1;
            if (hud) hud.SetActive(false);
            foreach (var image in thumbs.Values) if (image) Destroy(image);
            thumbs.Clear();
            noticeUntil = 0;
        }

        private void StopPreview()
        {
            if (dragAxis >= 0 && HasSelection) placed[chosen].transform.position = Position(dragOrigin);
            dragged = dragOrigin = null; dragAxis = -1;
            if (moving >= 0 && moving < placed.Count && placed[moving]) placed[moving].SetActive(true);
            moving = -1;
            placing = canBuild = false;
            if (preview) { preview.SetActive(false); Destroy(preview); }
            preview = null;
        }

        private void SelectItem(int i)
        {
            StopPreview();
            field = -1;
            chosen = i;
            if (HasSelection) { selected = Current.Key; angle = Current.Angle; }
        }

        private void StartPlacement(string key, int slot = -1, float yaw = 0)
        {
            if (palette[key].Rank > rank) { Notice(T("Required rank ", "Нужен ранг ") + "7Zee " + palette[key].Rank); return; }
            if (slot < 0 && layout.Count >= Layout.Limit) { Notice(T("Object limit reached", "Достигнут лимит объектов")); return; }
            SelectItem(-1);
            selected = key;
            moving = slot;
            if (moving >= 0) placed[moving].SetActive(false);
            angle = yaw;
            placing = true;
            preview = Assemble(key, Vector3.zero, angle, true);
            preview.SetActive(false);
        }

        private void CancelTool()
        {
            if (field >= 0) field = -1;
            else if (help) help = false;
            else if (dragAxis >= 0) StopPreview();
            else if (placing) SelectItem(moving);
            else if (clean) clean = false;
            else if (HasSelection) SelectItem(-1);
            else EndEditor();
        }

        private void CommitEdit(Action edit, int next)
        {
            StopPreview();
            try { edit(); }
            catch (Exception e) { Logger.LogWarning(e.Message); Notice(T("Cannot save layout", "Не удалось записать карту")); return; }
            RebuildWorld();
            SelectItem(next);
            Notice(T("Saved", "Сохранено"));
        }

        private void HistoryStep(bool redo)
        {
            if (redo ? !layout.CanRedo : !layout.CanUndo) return;
            var previous = layout.Items;
            CommitEdit(() => { if (redo) layout.Redo(); else layout.Undo(); }, -1);
            // Select the restored or modified object, never the neighbour of a deletion.
            var items = layout.Items;
            for (int i = 0; i < items.Count; i++)
                if (!previous.Contains(items[i]) && placed[i]) { SelectItem(i); break; }
        }

        private void DeleteItem()
        {
            if (HasSelection) CommitEdit(() => layout.Edit(chosen, null), -1);
        }

        private void SetValue(int axis, float value)
        {
            if (!HasSelection || Mathf.Abs(value) > 100000) return;
            var p = TransformEdit.Set(Current, axis, value);
            if (TransformEdit.Value(p, axis) != TransformEdit.Value(Current, axis))
                CommitEdit(() => layout.Edit(chosen, p), chosen);
        }

        private void Adjust(int axis, int sign)
        {
            float delta = axis == 3 ? 15 : Step;
            if (placing && axis == 3) angle = Mathf.Repeat(angle + delta * sign, 360);
            else if (HasSelection) SetValue(axis, TransformEdit.Value(Current, axis) + delta * sign);
        }

        private Bounds BoundsOf(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (Transform child in go.transform)
                if (child.TryGetComponent<MeshRenderer>(out var r)) b.Encapsulate(r.bounds);
            return b;
        }

        private void Focus()
        {
            if (!HasSelection) { Rig.SetPositionAndRotation(home, homeRotation); return; }
            var bounds = BoundsOf(placed[chosen]);
            float yaw = Current.Angle - 26;
            if (Mathf.Abs(Mathf.DeltaAngle(Mathf.Round(yaw / 90) * 90, yaw)) < 12) yaw += 18;
            Rig.rotation = Quaternion.Euler(22, yaw, 0);
            float distance = Mathf.Clamp(bounds.extents.magnitude * 3.15f, 5.8f, 90);
            Rig.position = bounds.center - Rig.forward * distance;
        }

        private void Navigate(float wheel)
        {
            if (Input.GetMouseButton(1))
            {
                var e = Rig.eulerAngles;
                float pitch = Mathf.DeltaAngle(0, e.x) - Input.GetAxisRaw("Mouse Y") * 2.5f;
                Rig.rotation = Quaternion.Euler(Mathf.Clamp(pitch, -85, 85), e.y + Input.GetAxisRaw("Mouse X") * 2.5f, 0);
            }
            if (Input.GetMouseButton(2))
                Rig.position -= (Rig.right * Input.GetAxisRaw("Mouse X") + Rig.up * Input.GetAxisRaw("Mouse Y")) * 0.28f;
            int Key(KeyCode key) => Input.GetKey(key) ? 1 : 0;
            var delta = Rig.forward * (Key(KeyCode.W) - Key(KeyCode.S)) + Rig.right * (Key(KeyCode.D) - Key(KeyCode.A))
                + Vector3.up * (Key(KeyCode.E) - Key(KeyCode.Q));
            Rig.position += delta.normalized * (Input.GetKey(KeyCode.LeftShift) ? 16 : 5) * Mathf.Min(Time.unscaledDeltaTime, 0.1f)
                + Rig.forward * wheel * 0.9f;
        }

        private Ray MouseRay => studioCamera.ScreenPointToRay(new Vector3(mouse.x * surface.Scale, Screen.height - mouse.y * surface.Scale));
        private Vector2 Project(Vector3 v)
        {
            var screen = studioCamera.WorldToScreenPoint(v);
            return new Vector2(screen.x, Screen.height - screen.y) / surface.Scale;
        }

        private bool Aim(Ray ray)
        {
            if (!Physics.Raycast(ray, out var hit, 100, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.rigidbody || hit.normal.y < 0.6f) return false;
            pointer = hit.point;
            if (grid)
            {
                var snap = new Vector3(Mathf.Round(pointer.x / Step) * Step, pointer.y + 1.6f, Mathf.Round(pointer.z / Step) * Step);
                if (!Physics.Raycast(snap, Vector3.down, out var floor, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || floor.rigidbody || floor.normal.y < 0.6f) return false;
                pointer = floor.point;
            }
            return true;
        }

        private void Place()
        {
            if (!canBuild || !placing) return;
            var p = new Placement(selected, pointer.x, pointer.y, pointer.z, angle);
            int slot = moving;
            CommitEdit(() => layout.Edit(slot, p), slot < 0 ? layout.Count : slot);
        }

        private int Pick(Ray ray)
        {
            int best = -1;
            float distance = Physics.Raycast(ray, out var hit, 100, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.distance + 0.05f : 100;
            var unit = new Bounds(Vector3.zero, Vector3.one);
            for (int i = 0; i < placed.Count; i++)
            {
                if (!placed[i]) continue;
                foreach (Transform child in placed[i].transform)
                {
                    if (!child.TryGetComponent<MeshFilter>(out var mesh)) continue;
                    var local = new Ray(child.InverseTransformPoint(ray.origin), child.InverseTransformVector(ray.direction));
                    var bounds = mesh.sharedMesh ? mesh.sharedMesh.bounds : unit;
                    if (!bounds.IntersectRay(local, out float d)) continue;
                    float dist = Vector3.Distance(ray.origin, child.TransformPoint(local.GetPoint(d)));
                    if (dist < distance) { distance = dist; best = i; }
                }
            }
            return best;
        }

        private void Drag(bool release)
        {
            float distance = Vector2.Dot(mouse - dragStart, dragVector) / dragVector.sqrMagnitude;
            float start = TransformEdit.Value(dragOrigin, dragAxis);
            float next = Mathf.Clamp(start + TransformEdit.Delta(distance, grid ? Step : 0), -100000, 100000);
            dragged = TransformEdit.Set(dragOrigin, dragAxis, next);
            placed[chosen].transform.position = Position(dragged);
            if (!release) return;
            int axis = dragAxis;
            StopPreview();
            SetValue(axis, next);
        }
    }
}
