using System;
using System.Linq;
using RancherKit.Core;
using UnityEngine;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private bool press;
        private Rect libraryRect, propertiesRect;
        private float W => surface.Width;
        private float H => surface.Height;
        private StudioInk Pen => surface.Pen;
        private const float Bar = 62, Bottom = 36;
        private const int SearchField = 4;
        private bool OverTools => help || mouse.x < 0 || mouse.x >= W || mouse.y < Bar || mouse.y > H - Bottom ||
            (!clean && (libraryRect.Contains(mouse) || propertiesRect.Contains(mouse)));

        private void BeginDraw()
        {
            if (!hud)
            {
                hud = new GameObject("RancherKit Studio", typeof(RectTransform), typeof(Canvas));
                surface = new StudioSurface(hud, font);
            }
            hud.SetActive(true);
            surface.Begin();
        }

        private void DrawToast()
        {
            if (Time.unscaledTime >= noticeUntil) { if (hud) hud.SetActive(false); return; }
            BeginDraw();
            Pen.Box(W / 2 - 180, 20, 360, 44, Navy, 12);
            Center(W / 2 - 175, 20, 350, 44, notice, 17, White);
            surface.End();
        }

        private void EditorInput()
        {
            if (!Application.isFocused)
            {
                if (dragAxis >= 0) StopPreview();
                BeginDraw();
                DrawFrame(new Vector2(-1, -1), false, false, 0, false);
                return;
            }
            BeginDraw();
            mouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / surface.Scale;
            if (Input.GetKeyDown(KeyCode.F7)) { EndEditor(); return; }
            if (Input.GetKeyDown(KeyCode.Escape)) { CancelTool(); if (!editing) return; }
            if (dragAxis < 0 && Input.GetKeyDown(KeyCode.F1)) { field = -1; help = !help; if (preview) preview.SetActive(false); }
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            if (field >= 0)
            {
                ReadField();
                if (enter) FinishField();
            }
            else if (!help && dragAxis < 0)
            {
                bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
                if (ctrl && Input.GetKeyDown(KeyCode.Z)) HistoryStep(false);
                if (ctrl && Input.GetKeyDown(KeyCode.Y)) HistoryStep(true);
                if (ctrl && Input.GetKeyDown(KeyCode.D) && HasSelection) StartPlacement(selected, -1, angle);
                if (Input.GetKeyDown(KeyCode.Tab)) clean = !clean;
                if (Input.GetKeyDown(KeyCode.G)) grid = !grid;
                if (Input.GetKeyDown(KeyCode.R)) Adjust(3, 1);
                if (Input.GetKeyDown(KeyCode.F)) Focus();
                if (Input.GetKeyDown(KeyCode.Home)) Rig.SetPositionAndRotation(home, homeRotation);
                if (Input.GetKeyDown(KeyCode.Backspace)) CancelTool();
                if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.X)) DeleteItem();
                if (Input.GetKeyDown(KeyCode.M) && HasSelection) StartPlacement(selected, chosen, angle);
                if (Input.GetKeyDown(KeyCode.F6))
                {
                    var keys = palette.Where(p => p.Value.Rank <= rank).Select(p => p.Key).ToList();
                    if (keys.Count > 0) StartPlacement(keys[(keys.IndexOf(selected) + 1) % keys.Count]);
                }
                if (enter) Place();
            }
            if (editing) DrawFrame(mouse, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0) ||
                !Input.GetMouseButton(0), Input.mouseScrollDelta.y, true);
        }

        private void ReadField()
        {
            foreach (char ch in Input.inputString)
            {
                string s = field == SearchField ? query : entry;
                if (ch == '\b') s = replaceEntry || s.Length == 0 ? "" : s.Substring(0, s.Length - 1);
                else
                {
                    if (char.IsControl(ch) || field != SearchField && !"0123456789-+.,".Contains(ch)) continue;
                    if (replaceEntry) s = "";
                    if (s.Length < (field == SearchField ? 30 : 12)) s += ch;
                }
                replaceEntry = false;
                if (field == SearchField) { query = s; scroll = 0; } else entry = s;
            }
        }

        private void FinishField()
        {
            int id = field;
            field = -1;
            if (id < 0 || id == SearchField || replaceEntry) return;
            if (TransformEdit.TryNumber(entry, out var number)) SetValue(id, number);
            else Notice(T("Invalid number", "Проверьте число"));
        }

        private void DrawFrame(Vector2 point, bool click, bool released, float wheel, bool live)
        {
            mouse = point;
            press = click;
            float width = W < 1200 ? 232 : 258;
            libraryRect = new Rect(16, Bar + 16, width, Mathf.Min(156 + Mathf.Max(3, sceneTab ? layout.Count : palette.Count) * 78, H - Bar - Bottom - 32));
            propertiesRect = new Rect(W - width - 16, Bar + 16, width, HasSelection ? 472 : placing ? 257 : 210);
            if (press && field >= 0)
            {
                FinishField();
                if (!OverTools) press = false;
            }
            if (dragAxis >= 0) { Drag(released); press = false; }
            else if (!help)
            {
                if (live && field < 0 && !Input.GetKey(KeyCode.LeftControl) && (!OverTools || Input.GetMouseButton(1) || Input.GetMouseButton(2)))
                    Navigate(OverTools ? 0 : wheel);
                if (placing)
                {
                    canBuild = !OverTools && Aim(MouseRay);
                    preview.SetActive(canBuild);
                    if (canBuild)
                    {
                        preview.transform.SetPositionAndRotation(pointer, Quaternion.Euler(0, angle, 0));
                        if (press) { Place(); press = false; }
                    }
                    else if (press && !OverTools) Notice(T("Aim at level ground", "Выберите ровную поверхность"));
                }
                else if (press && !OverTools)
                {
                    if (!BeginDrag()) SelectItem(Pick(MouseRay));
                    press = false;
                }
            }
            if (!help)
            {
                if (HasSelection) Handles(false);
                if (!clean)
                {
                    DrawLibrary(wheel);
                    DrawInspector();
                }
            }
            floorGrid.Step = !help && grid && (dragAxis >= 0 || canBuild) ? Step : 0;
            if (floorGrid.Step > 0) floorGrid.Center = dragAxis >= 0 ? Position(Current) : pointer;
            DrawToolbar();
            DrawStatus();
            if (help) DrawHelp();
            surface.End();
        }

        private bool BeginDrag() => HasSelection && Handles(true);

        private readonly Vector2[] handleEnds = new Vector2[3];

        private bool Handles(bool hitTest)
        {
            var pivot = Position(Current) + Vector3.up * 0.32f;
            float depth = Vector3.Dot(pivot - Rig.position, Rig.forward);
            if (depth < 0.4f) return false;
            var center = Project(pivot);
            if (center.x < -90 || center.x > W + 90 || center.y < -90 || center.y > H + 90) return false;
            var origin = Position(Current);
            if (!hitTest)
            {
                float radius = Mathf.Clamp(BoundsOf(placed[chosen]).extents.x + 0.2f, 0.65f, 5);
                var prev = Project(origin + Vector3.right * radius);
                for (int i = 1; i <= 48; i++)
                {
                    float t = i * Mathf.PI / 24;
                    var point = origin + new Vector3(Mathf.Cos(t), 0, Mathf.Sin(t)) * radius;
                    if (Vector3.Dot(point - Rig.position, Rig.forward) < 0.2f) break;
                    var cur = Project(point);
                    Pen.Line(prev, cur, new Color32(255, 244, 170, 215), 2);
                    prev = cur;
                }
            }
            // Keep the vertical handle above the pivot. Reverse a horizontal handle
            // when the camera projects it onto another one. The drag still follows its world axis.
            for (int order = 0; order < 3; order++)
            {
                int i = order == 0 ? 1 : order == 1 ? 0 : 2;
                var v = (Project(pivot + Axis(i) * depth * 0.01f) - center) / (depth * 0.01f);
                if (v.sqrMagnitude < 0.01f) { handleEnds[i] = center; continue; }
                var dir = v.normalized;
                float length = i == 1 ? 103 : 91;
                var end = center + dir * length;
                if (i != 1 && ((end - handleEnds[1]).sqrMagnitude < 42 * 42 ||
                    i == 2 && (end - handleEnds[0]).sqrMagnitude < 42 * 42))
                {
                    dir = -dir;
                    end = center + dir * length;
                }
                handleEnds[i] = end;
                if (end.y < Bar + 15 || end.y > H - Bottom - 15 || (!clean && (libraryRect.Contains(end) || propertiesRect.Contains(end)))) continue;
                bool hot = (mouse - end).sqrMagnitude <= 17 * 17 ||
                    ((mouse - center).magnitude > 12 && (mouse - (center + dir * Mathf.Clamp(Vector2.Dot(mouse - center, dir), 0, length))).sqrMagnitude < 49);
                if (hitTest)
                {
                    if (!hot) continue;
                    dragAxis = i; dragVector = v; dragStart = mouse; dragOrigin = Current;
                    return true;
                }
                var c = AxisColor(i);
                Pen.Line(center, end, Navy, 6); Pen.Line(center, end, c, 4);
                Pen.Dot(end, hot || dragAxis == i ? 16 : 13, White);
                Pen.Dot(end, hot || dragAxis == i ? 14 : 11.5f, c);
                Center(end.x - 11, end.y - 11, 22, 22, "XYZ"[i].ToString(), 14, White, true);
            }
            if (!hitTest) { Pen.Dot(center, 7, Navy); Pen.Dot(center, 5, White); }
            return false;
        }
    }
}
