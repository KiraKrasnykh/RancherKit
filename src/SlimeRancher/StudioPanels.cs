using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RancherKit.Core;
using TMPro;
using UnityEngine;

namespace RancherKit.SlimeRancher
{
    public sealed partial class Plugin
    {
        private static readonly Color32 Navy = new Color32(21, 39, 58, 255);
        private static readonly Color32 Blue = new Color32(41, 63, 84, 255);
        private static readonly Color32 Teal = new Color32(9, 115, 108, 255);
        private static readonly Color32 Light = new Color32(184, 202, 214, 255);
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 Paper = new Color32(250, 252, 252, 255);
        private static readonly Color32 Muted = new Color32(84, 105, 124, 255);
        private static readonly Color32 Soft = new Color32(232, 239, 243, 255);
        private static readonly Color32 Green = new Color32(110, 238, 202, 255);
        private static readonly Color32 Aqua = new Color32(210, 247, 237, 255);
        private static readonly Color32 Red = new Color32(198, 61, 73, 255);
        private static readonly Color32 Shadow = new Color32(15, 27, 42, 45);

        private static Color32 AxisColor(int i) => i == 0 ? new Color32(222, 69, 82, 255) :
            i == 1 ? new Color32(17, 151, 108, 255) : new Color32(47, 113, 224, 255);
        private string Num(float n) => n.ToString("0.###", CultureInfo.InvariantCulture).Replace('.', ru ? ',' : '.');
        private void Center(float x, float y, float w, float h, string text, float size, Color32 c, bool bold = false) =>
            surface.Text(x, y, w, h, text, size, c, bold, TextAlignmentOptions.Midline);
        private void Caption(float x, float y, float w, string text) => surface.Text(x, y, w, 22, text, 12, Muted, true);
        private void Card(Rect r)
        {
            Pen.Box(r.x - 2, r.y + 4, r.width + 4, r.height + 2, Shadow, 17);
            Pen.Box(r.x, r.y, r.width, r.height, Paper, 15);
        }

        private bool Hit(Rect rect)
        {
            if (!press || !rect.Contains(mouse)) return false;
            press = false;
            return true;
        }

        private bool ButtonAt(float x, float y, float w, float h, string text, Color32 fill, Color32 fg,
            bool available = true, float size = 15, bool bold = false)
        {
            var r = new Rect(x, y, w, h);
            var col = available && r.Contains(mouse) ? (Color32)Color.Lerp(fill, fill.r > 180 ? Teal : White, 0.13f) : fill;
            Pen.Box(x, y, w, h, col, 8);
            Center(x + 2, y, w - 4, h, text, size, available ? fg : (Color32)Color.Lerp(fill, fg, 0.34f), bold);
            return available && Hit(r);
        }

        private void DrawToolbar()
        {
            Pen.Box(0, 0, W, Bar, Navy);
            Pen.Box(0, Bar, W, 3, Shadow);
            // Isometric open box mark.
            var a = new Vector2(35, 31);
            void Edge(int x, int y, int u, int v) => Pen.Line(a + new Vector2(x, y), a + new Vector2(u, v), Green, 3);
            Edge(-15, -8, 0, -16); Edge(0, -16, 15, -8); Edge(15, -8, 0, 0); Edge(0, 0, -15, -8);
            Edge(-15, -8, -15, 8); Edge(-15, 8, 0, 16); Edge(0, 16, 15, 8); Edge(15, 8, 15, -8); Edge(0, 0, 0, 16);
            surface.Text(62, 0, 128, Bar, "RancherKit", 21, White, true);
            surface.Text(191, 0, 90, Bar, "Studio", 21, Green);
            if (help) return;
            float x = 288;
            Pen.Box(x - 15, 16, 1, 30, Muted);
            for (int i = 0; i < 2; i++)
            {
                bool enabled = i == 0 ? layout.CanUndo : layout.CanRedo;
                var r = new Rect(x, 12, 42, 38);
                Pen.Box(x, 12, 42, 38, r.Contains(mouse) && enabled ? Muted : Blue, 9);
                var color = enabled ? White : (Color32)new Color32(126, 149, 164, 255);
                int sign = i == 0 ? 1 : -1;
                Vector2 P(float dx, float dy) => new Vector2(x + 21 + sign * dx, 31 + dy);
                Pen.Line(P(-10, -4), P(4, -4), color); Pen.Line(P(-10, -4), P(-4, -10), color);
                Pen.Line(P(-10, -4), P(-4, 2), color);
                Pen.Line(P(4, -4), P(9, 0), color); Pen.Line(P(9, 0), P(9, 6), color);
                Pen.Line(P(9, 6), P(4, 9), color); Pen.Line(P(4, 9), P(-3, 9), color);
                if (r.Contains(mouse)) hint = i == 0 ? T("Undo   Ctrl+Z", "Отменить   Ctrl+Z") : T("Redo   Ctrl+Y", "Повторить   Ctrl+Y");
                if (enabled && Hit(r)) HistoryStep(i == 1);
                x += 48;
            }
            x += 13;
            if (ButtonAt(x, 12, 114, 38, T("Snap   G", "Сетка   G"), grid ? Green : Blue, grid ? Navy : White, true, 15, true)) grid = !grid;
            if (ButtonAt(x + 120, 12, 86, 38, T("Step ", "Шаг ") + Num(Step), Blue, White))
                stepIndex = (stepIndex + 1) % steps.Length;
            if (ButtonAt(x + 219, 12, 136, 38, clean ? T("Show UI   Tab", "Панели   Tab") : T("Hide UI   Tab", "Скрыть   Tab"), Blue, White))
                clean = !clean;
            if (ButtonAt(W - 326, 12, 143, 38, T("Controls   F1", "Помощь   F1"), Blue, White)) { help = true; if (preview) preview.SetActive(false); }
            if (ButtonAt(W - 172, 12, 154, 38, T("Exit    F7", "Выйти    F7"), Green, Navy, true, 16, true)) EndEditor();
        }

        private string hint;

        private void DrawStatus()
        {
            float y = H - Bottom;
            Pen.Box(0, y, W, Bottom, Navy);
            Pen.Dot(new Vector2(23, y + 18), 4, Green);
            string state = Time.unscaledTime < noticeUntil ? notice :
                placing ? T("Place", "Установка") : dragAxis >= 0 ? T("Moving", "Перенос") : T("World paused", "Мир на паузе");
            surface.Text(37, y, 220, Bottom, state, 14, Green, true);
            string tips = placing ? T("Click to place    /    R  Rotate    /    Esc  Cancel", "ЛКМ  Поставить    /    R  Повернуть    /    Esc  Отмена") :
                field >= 0 ? T("Enter  Apply    /    Esc  Cancel", "Enter  Применить    /    Esc  Отмена") :
                T("RMB  Look     /     WASD  Fly     /     Q E  Height     /     Wheel  Zoom", "ПКМ  Обзор     /     WASD  Полёт     /     Q E  Высота     /     Колесо  Зум");
            Center(W / 2 - 328, y, 656, Bottom, hint ?? tips, 14, White);
            hint = null;
            surface.Text(W - 190, y, 170, Bottom, T("Objects   ", "Объекты   ") + layout.Count + " / " + Layout.Limit, 14, Light, false, TextAlignmentOptions.MidlineRight);
        }

        private Texture2D Thumbnail(string key)
        {
            if (thumbs.TryGetValue(key, out var texture)) return texture;
            var obj = Assemble(key, new Vector3(0, 12000, 0), 0, false, true);
            var camera = new GameObject("RK.Icon").AddComponent<Camera>();
            var rt = RenderTexture.GetTemporary(128, 128, 24, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                foreach (Transform child in obj.transform) child.gameObject.layer = 30;
                var bounds = BoundsOf(obj);
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(bounds.extents.y, Mathf.Max(bounds.extents.x, bounds.extents.z)) * 1.36f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << 30;
                camera.transform.rotation = Quaternion.Euler(18, -24, 0);
                camera.transform.position = bounds.center - camera.transform.forward * 80;
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture = new Texture2D(128, 128, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                texture.Apply(false, true);
                thumbs.Add(key, texture);
                return texture;
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
                obj.SetActive(false); Destroy(obj); Destroy(camera.gameObject);
            }
        }

        private readonly List<KeyValuePair<string, int>> visibleItems = new List<KeyValuePair<string, int>>();

        private void DrawLibrary(float wheel)
        {
            var r = libraryRect;
            float x = r.x + 12, y = r.y + 12, w = r.width - 24;
            Card(r);
            Pen.Box(x, y, w, 38, Soft, 10);
            if (ButtonAt(x + 3, y + 3, w * 0.55f - 4, 32, T("Library", "Библиотека"), !sceneTab ? Navy : Soft, !sceneTab ? White : Muted, true, 14, true))
            { sceneTab = false; scroll = 0; query = ""; }
            if (ButtonAt(x + w * 0.55f + 1, y + 3, w * 0.45f - 4, 32, T("Scene", "Сцена"), sceneTab ? Navy : Soft, sceneTab ? White : Muted, true, 14, true))
            { sceneTab = true; scroll = 0; query = ""; }
            y += 49;
            Pen.Box(x, y, w, 36, field == SearchField ? Teal : Soft, 8);
            Pen.Box(x + 1.5f, y + 1.5f, w - 3, 33, White, 7);
            Pen.Dot(new Vector2(x + 16, y + 16), 6, Muted); Pen.Dot(new Vector2(x + 16, y + 16), 4, White);
            Pen.Line(new Vector2(x + 20, y + 20), new Vector2(x + 25, y + 25), Muted);
            surface.Text(x + 32, y, w - 68, 36, field == SearchField ? query + "|" : query == "" ? T("Search", "Поиск") : query, 15, query == "" ? Muted : Navy);
            if (query != "" && ButtonAt(x + w - 30, y + 4, 26, 28, "×", White, Muted)) { query = ""; scroll = 0; }
            if (Hit(new Rect(x, y, w, 36))) { field = SearchField; replaceEntry = false; }
            y += 48;
            visibleItems.Clear();
            void Add(string key, int id)
            {
                if (query.Length == 0 || key.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (palette.TryGetValue(key, out var spec) && spec.Label(ru).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                    visibleItems.Add(new KeyValuePair<string, int>(key, id));
            }
            if (sceneTab)
            {
                var items = layout.Items;
                for (int i = 0; i < items.Count; i++) Add(items[i].Key, i);
            }
            else
            {
                foreach (var pair in palette) if (pair.Value.Rank <= rank) Add(pair.Key, -1);
                foreach (var pair in palette) if (pair.Value.Rank > rank) Add(pair.Key, -1);
            }
            int count = visibleItems.Count;
            int rows = Mathf.Max(1, Mathf.FloorToInt((r.height - 151) / 78));
            if (r.Contains(mouse) && wheel != 0) scroll -= Math.Sign(wheel);
            scroll = Mathf.Clamp(scroll, 0, Math.Max(0, count - rows));
            if (count == 0) Center(x, y + 20, w, 35, query != "" ? T("No matches", "Ничего не найдено") : T("Empty scene", "Сцена пуста"), 16, Muted);
            for (int i = scroll; i < Math.Min(count, scroll + rows); i++, y += 78)
            {
                var pair = visibleItems[i];
                var row = new Rect(x, y, w, 70);
                bool present = palette.TryGetValue(pair.Key, out var spec);
                bool locked = !present || spec.Rank > rank;
                bool activeRow = sceneTab ? chosen == pair.Value : selected == pair.Key && (HasSelection || placing);
                var fill = activeRow ? Aqua : row.Contains(mouse) ? Soft : White;
                Pen.Box(x, y, w, 70, activeRow ? Teal : Soft, 11);
                Pen.Box(x + 1.4f, y + 1.4f, w - 2.8f, 67.2f, fill, 10);
                Pen.Box(x + 7, y + 7, 56, 56, locked ? Soft : activeRow ? White : new Color32(226, 241, 247, 255), 8);
                if (present) surface.Picture(new Rect(x + 7, y + 7, 56, 56), Thumbnail(pair.Key));
                string label = present ? spec.Label(ru) : pair.Key;
                string type = !present ? T("Missing pack", "Нет пакета") : locked ? T("Rank ", "Ранг ") + "7Zee " + spec.Rank :
                    spec.Charge > 0 ? T("Gadget", "Устройство") : T("Building", "Постройка");
                if (sceneTab) type = "#" + (pair.Value + 1) + "   " + type;
                surface.Text(x + 70, y + 8, w - 76, 29, label, label.Length > 14 ? 13 : 15, locked ? Muted : Navy, true);
                surface.Text(x + 70, y + 35, w - 76, 24, type, 13, locked ? new Color32(164, 96, 23, 255) : Muted);
                if (row.Contains(mouse)) hint = label + "    /    " + pair.Key;
                if (!Hit(row)) continue;
                if (locked) { Notice(type); continue; }
                if (sceneTab) { SelectItem(pair.Value); Focus(); }
                else StartPlacement(pair.Key);
            }
            float bottom = r.yMax - 40;
            if (count > rows)
            {
                if (ButtonAt(x, bottom, 40, 30, "<", Soft, Navy, scroll > 0)) scroll--;
                if (ButtonAt(x + w - 40, bottom, 40, 30, ">", Soft, Navy, scroll + rows < count)) scroll++;
                Center(x + 42, bottom, w - 84, 30, (scroll + 1) + "–" + Math.Min(scroll + rows, count) + " / " + count, 14, Muted);
            }
            else Center(x, bottom, w, 30, sceneTab ? T("Click to focus", "Нажмите для фокуса") : T("Click to place", "Нажмите для установки"), 13, Muted);
        }
        private void DrawInspector()
        {
            var r = propertiesRect;
            float x = r.x + 16, y = r.y + 12, w = r.width - 32;
            Card(r);
            Caption(x, y, w, T("PROPERTIES", "СВОЙСТВА"));
            y += 28;
            if (!HasSelection && !placing)
            {
                surface.Text(x, y, w, 34, T("No selection", "Нет выделения"), 19, Navy, true);
                surface.Text(x, y + 38, w, 26, T("Pick a scene object", "Выберите объект"), 15, Muted);
                surface.Text(x, y + 62, w, 26, T("or a library template.", "на сцене или в библиотеке."), 15, Muted);
                if (ButtonAt(x, y + 112, w, 40, T("Reset camera   Home", "Сброс камеры   Home"), Soft, Navy))
                    Rig.SetPositionAndRotation(home, homeRotation);
                return;
            }
            var spec = palette[selected];
            surface.Text(x, y, w, 30, spec.Label(ru), spec.Label(ru).Length > 14 ? 17 : 20, Navy, true);
            surface.Text(x, y + 30, w, 23, placing ? moving >= 0 ? T("Move", "Перенос") : T("New object", "Новый объект") :
                "#" + (chosen + 1) + "    /    " + selected, 13, Muted);
            y += 68;
            Pen.Box(x, y - 7, w, 1, Soft);
            if (!placing)
            {
                Caption(x, y, w, T("POSITION", "ПОЛОЖЕНИЕ"));
                y += 28;
                for (int i = 0; i < 3; i++, y += 45) Coordinate(x, y, w, i);
            }
            Coordinate(x, y, w, 3);
            y += 52;
            if (placing)
            {
                surface.Text(x, y, w, 28, T("Click on level ground", "ЛКМ по ровной земле"), 15, Muted);
                if (ButtonAt(x, y + 45, w, 40, T("Cancel   Esc", "Отмена   Esc"), Soft, Navy)) SelectItem(moving);
                return;
            }
            Pen.Box(x, y - 1, w, 1, Soft);
            y += 13;
            if (ButtonAt(x, y, w, 38, T("Focus camera   F", "В фокус   F"), Navy, White, true, 15, true)) Focus();
            y += 46;
            if (ButtonAt(x, y, w * 0.5f - 3, 36, T("Move   M", "Перенос   M"), Soft, Navy, true, 14)) StartPlacement(selected, chosen, angle);
            if (ButtonAt(x + w * 0.5f + 3, y, w * 0.5f - 3, 36, T("Duplicate", "Копия"), Soft, Navy, layout.Count < Layout.Limit, 14)) StartPlacement(selected, -1, angle);
            if (ButtonAt(x, y + 42, w, 33, T("Delete   Del", "Удалить   Del"), new Color32(255, 235, 235, 255), Red, true, 14)) DeleteItem();
        }

        private void Coordinate(float x, float y, float w, int axis)
        {
            bool rotation = axis == 3;
            float left = x + (rotation ? 68 : 34);
            if (!rotation)
            {
                Pen.Dot(new Vector2(x + 12, y + 18), 12, AxisColor(axis));
                Center(x, y, 24, 36, "XYZ"[axis].ToString(), 14, White, true);
            }
            else surface.Text(x, y, 68, 36, T("Yaw", "Поворот"), 14, Muted, true);
            if (ButtonAt(left, y, 29, 36, "", Soft, Navy)) Adjust(axis, -1);
            Pen.Line(new Vector2(left + 9, y + 18), new Vector2(left + 20, y + 18), Navy, 2);
            if (ButtonAt(x + w - 29, y, 29, 36, "", Soft, Navy)) Adjust(axis, 1);
            Pen.Line(new Vector2(x + w - 20, y + 18), new Vector2(x + w - 9, y + 18), Navy, 2);
            Pen.Line(new Vector2(x + w - 14.5f, y + 12.5f), new Vector2(x + w - 14.5f, y + 23.5f), Navy, 2);
            var box = new Rect(left + 32, y, x + w - left - 64, 36);
            Pen.Box(box.x, y, box.width, 36, field == axis ? Aqua : White, 6);
            string value = Num(placing ? angle : TransformEdit.Value(Current, axis));
            Center(box.x, y, box.width, 36, field == axis ? entry + "|" : value + (rotation ? "°" : ""), 15, Navy);
            if (!placing && Hit(box)) { entry = value; replaceEntry = true; field = axis; }
        }

        private void DrawHelp()
        {
            Pen.Box(0, Bar, W, H - Bar - Bottom, new Color32(12, 30, 45, 138));
            var r = new Rect(W / 2 - 302, H / 2 - 230, 604, 480);
            Card(r);
            float x = r.x + 28, y = r.y + 18;
            surface.Text(x, y, 450, 44, T("Studio controls", "Управление Studio"), 25, Navy, true);
            if (ButtonAt(r.xMax - 64, y, 38, 38, "×", Soft, Navy, true, 24)) help = false;
            y += 63;
            void Row(string keys, string en, string russian)
            {
                Pen.Box(x, y, 548, 1, Soft);
                surface.Text(x, y, 190, 39, keys, 15, Teal, true);
                surface.Text(x + 194, y, 354, 39, T(en, russian), 15, Navy);
                y += 39;
            }
            Row(T("LMB", "ЛКМ"), "Select or place an object", "Выбрать или поставить объект");
            Row(T("Drag X, Y, Z", "Тянуть X, Y, Z"), "Move along one axis", "Перемещать по одной оси");
            Row(T("RMB / MMB", "ПКМ / СКМ"), "Look around / pan", "Повернуть / сдвинуть камеру");
            Row("WASD / Q E / Shift", "Fly / height / boost", "Полёт / высота / ускорение");
            Row("F / Home", "Focus selection / reset camera", "Приблизить объект / вернуть камеру");
            Row("M / R / Ctrl+D", "Move / rotate / duplicate", "Перенести / повернуть / скопировать");
            Row("Ctrl+Z / Ctrl+Y", "Undo / redo", "Отменить / повторить правку");
            Row("G / Tab / F8", "Snap / panels / color filter", "Сетка / панели / фильтр");
            Row("Esc / F7", "Cancel tool / exit Studio", "Отменить действие / выйти из Studio");
            Center(x, y + 1, 548, 34, T("Each edit is saved automatically", "Каждая правка сохраняется автоматически"), 14, Muted);
        }
    }
}
