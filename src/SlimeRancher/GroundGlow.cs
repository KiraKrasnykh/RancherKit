using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RancherKit.SlimeRancher
{
    // A small additive receiver for stylized terrain that ignores extra forward lights.
    internal sealed class GroundGlow : MonoBehaviour
    {
        private const int Layers = 3, Side = 13, Count = Side * Side;
        private Light source;
        private GameObject patch;
        private Mesh mesh;
        private Vector3[] vertices;
        private Color32[] colors;
        private bool[] valid;
        private List<int> indices;
        private float refresh;
        private Vector3 last;
        private static Material additive;

        internal void Bind(Light light) { source = light; }

        private void Create()
        {
            if (!additive)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (!shader || !shader.isSupported)
                {
                    Debug.LogWarning("RancherKit: missing additive shader, ground glow unavailable");
                    enabled = false;
                    return;
                }
                additive = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, renderQueue = 2990 };
                additive.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                additive.SetInt("_DstBlend", (int)BlendMode.One);
                additive.SetInt("_Cull", (int)CullMode.Off);
                additive.SetInt("_ZWrite", 0);
                additive.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            }
            patch = new GameObject("RK.GroundGlow");
            mesh = new Mesh { name = "RK.LightFootprint" };
            mesh.MarkDynamic();
            patch.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = additive;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            vertices = new Vector3[Count * Layers];
            colors = new Color32[Count * Layers];
            valid = new bool[Count];
            indices = new List<int>(Layers * (Side - 1) * (Side - 1) * 6);
        }

        private void OnDisable()
        {
            if (patch) patch.SetActive(false);
        }

        private void OnDestroy()
        {
            if (patch) Destroy(patch);
            if (mesh) Destroy(mesh);
        }

        private void LateUpdate()
        {
            if (!source || !source.isActiveAndEnabled || source.intensity <= 0)
            {
                if (patch && patch.activeSelf) patch.SetActive(false);
                return;
            }
            if (!patch) Create();
            if (!patch) return;
            var center = source.transform.position;
            if (patch.activeSelf && mesh.vertexCount > 0 && Time.time < refresh) return;
            refresh = Time.time + 0.10f;
            if (patch.activeSelf && mesh.vertexCount > 0 && (last - center).sqrMagnitude < 0.0004f) return;
            last = center;
            patch.SetActive(true);
            Rebuild(center);
        }

        private void Triangle(int a, int b, int c, float maxStep)
        {
            if (!valid[a] || !valid[b] || !valid[c]) return;
            float y = vertices[a].y;
            if (Mathf.Abs(y - vertices[b].y) > maxStep || Mathf.Abs(y - vertices[c].y) > maxStep) return;
            for (int j = 0; j < Layers * Count; j += Count)
            {
                indices.Add(a + j);
                indices.Add(b + j);
                indices.Add(c + j);
            }
        }

        private void Rebuild(Vector3 center)
        {
            indices.Clear();
            float radius = Mathf.Min(source.range * 0.58f, 4f);
            float step = 2 * radius / (Side - 1);
            var parent = source.transform.parent;
            int mask = Physics.DefaultRaycastLayers;
            if (parent && parent.gameObject.layer != 0) mask &= ~(1 << parent.gameObject.layer);
            var tint = source.color;
            for (int i = 0; i < Count; i++)
            {
                var ray = center + new Vector3((i % Side) * step - radius, 0, (i / Side) * step - radius);
                valid[i] = false;
                vertices[i] = center;
                if (!Physics.Raycast(ray, Vector3.down, out var hit, radius, mask, QueryTriggerInteraction.Ignore)
                    || hit.normal.y < 0.42f || hit.rigidbody) continue;
                valid[i] = true;
                // Stepped boards and rocks can protrude past their physics colliders.
                // Distribute the same brightness over three close layers to soften clipping.
                for (int j = 0; j < Layers; j++)
                    vertices[i + j * Count] = hit.point + Vector3.up * (0.055f + j * 0.035f);
                float falloff = Mathf.Clamp01(1 - (hit.point - center).sqrMagnitude / (radius * radius));
                tint.a = Mathf.Min(0.7f, source.intensity * 0.19f) * falloff * falloff * falloff / Layers;
                for (int j = 0; j < Layers; j++) colors[i + j * Count] = tint;
                if (i < Side || i % Side == 0) continue;
                Triangle(i, i - 1, i - Side, step);
                Triangle(i - Side - 1, i - Side, i - 1, step);
            }
            mesh.Clear();
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.SetTriangles(indices, 0);
        }
    }
}
