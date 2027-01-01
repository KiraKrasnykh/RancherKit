using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RancherKit.SlimeRancher
{
    // One canvas batch for the panels, strokes and handles. Logical coordinates start at top left.
    internal sealed class StudioInk : MaskableGraphic
    {
        private readonly List<UIVertex> vertices = new List<UIVertex>();
        private readonly List<int> indices = new List<int>();

        public void Clear() { vertices.Clear(); indices.Clear(); SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            vh.AddUIVertexStream(vertices, indices);
        }

        private void Point(Vector2 p, Color32 color)
        {
            var v = UIVertex.simpleVert;
            v.position = new Vector3(p.x, -p.y);
            v.color = color;
            vertices.Add(v);
        }

        private void Tri(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        public void Line(Vector2 a, Vector2 b, Color32 color, float weight = 2)
        {
            var d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x);
            var clear = new Color32(color.r, color.g, color.b, 0);
            float w = Mathf.Max(0.1f, weight * 0.5f - 0.4f);
            int i = vertices.Count;
            for (int j = 0; j < 4; j++)
            {
                var off = n * (j == 0 ? -w - 0.9f : j == 1 ? -w : j == 2 ? w : w + 0.9f);
                var c = j == 0 || j == 3 ? clear : color;
                Point(a + off, c); Point(b + off, c);
                if (j != 0) { Tri(i, i + 1, i + 2); Tri(i + 1, i + 3, i + 2); i += 2; }
            }
        }

        public void Box(float x, float y, float width, float height, Color32 color, float radius = 0)
        {
            int start = vertices.Count;
            if (radius <= 0)
            {
                Point(new Vector2(x, y), color); Point(new Vector2(x + width, y), color);
                Point(new Vector2(x + width, y + height), color); Point(new Vector2(x, y + height), color);
                Tri(start, start + 1, start + 2); Tri(start, start + 2, start + 3);
                return;
            }
            var clear = new Color32(color.r, color.g, color.b, 0);
            float r = Mathf.Min(radius, Mathf.Min(width, height) / 2);
            int n = Mathf.Clamp(Mathf.CeilToInt(r * 0.6f), 3, 12);
            Point(new Vector2(x + width / 2, y + height / 2), color);
            for (int corner = 0; corner < 4; corner++)
            {
                var p = new Vector2(x + (corner == 0 || corner == 3 ? width - r : r),
                    y + (corner < 2 ? height - r : r));
                for (int j = 0; j <= n; j++)
                {
                    float t = (corner + j / (float)n) * Mathf.PI / 2;
                    var normal = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                    int i = vertices.Count;
                    Point(p + normal * (r - 0.45f), color); Point(p + normal * (r + 0.45f), clear);
                    int k = j == n && corner == 3 ? start + 1 : i + 2;
                    Tri(start, i, k); Tri(i, i + 1, k); Tri(k, i + 1, k + 1);
                }
            }
        }

        public void Dot(Vector2 p, float radius, Color32 c) =>
            Box(p.x - radius, p.y - radius, radius * 2, radius * 2, c, radius);
    }

    internal sealed class StudioSurface
    {
        private readonly Transform root;
        private readonly Canvas canvas;
        private readonly TMP_FontAsset font;
        private readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
        private readonly List<RawImage> images = new List<RawImage>();
        private int texts, pictures;
        public readonly StudioInk Pen;
        public float Width, Height, Scale;

        public StudioSurface(GameObject host, TMP_FontAsset face)
        {
            root = host.transform;
            font = face;
            canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;
            Pen = Add<StudioInk>();
            var rect = Pen.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        private T Add<T>() where T : Graphic
        {
            var go = new GameObject(typeof(T).Name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = Vector2.zero;
            var graphic = go.AddComponent<T>();
            graphic.raycastTarget = false;
            return graphic;
        }

        public void Begin()
        {
            Scale = Mathf.Max(0.25f, Mathf.Min(Screen.width / 1090f, Screen.height / 640f, Mathf.Max(1f, Screen.height / 880f)));
            Width = Screen.width / Scale; Height = Screen.height / Scale;
            canvas.scaleFactor = Scale;
            texts = pictures = 0;
            Pen.Clear();
        }

        public void End()
        {
            for (int i = texts; i < labels.Count; i++) labels[i].gameObject.SetActive(false);
            for (int i = pictures; i < images.Count; i++) images[i].gameObject.SetActive(false);
        }

        public void Text(float x, float y, float w, float h, string content, float size, Color32 color,
            bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
        {
            if (texts == labels.Count)
            {
                var label = Add<TextMeshProUGUI>();
                label.font = font;
                label.richText = false;
                label.enableWordWrapping = false;
                label.overflowMode = TextOverflowModes.Ellipsis;
                labels.Add(label);
            }
            var t = labels[texts++];
            t.gameObject.SetActive(true);
            t.rectTransform.anchoredPosition = new Vector2(x, -y);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.fontSize = size;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = align;
            t.color = color;
            t.text = content;
        }

        public void Picture(Rect rect, Texture image)
        {
            if (pictures == images.Count) images.Add(Add<RawImage>());
            var t = images[pictures++];
            t.gameObject.SetActive(true);
            t.rectTransform.anchoredPosition = new Vector2(rect.x, -rect.y);
            t.rectTransform.sizeDelta = rect.size;
            t.texture = image;
        }
    }
}
