using UnityEngine;
using UnityEngine.Rendering;

namespace RancherKit.SlimeRancher
{
    // World-space grid, depth tested so lines do not cover the object being placed.
    internal sealed class StudioGrid : MonoBehaviour
    {
        private Material paint;
        public Vector3 Center;
        public float Step;

        private void OnDestroy() { if (paint) Destroy(paint); }

        private void OnPostRender()
        {
            if (Step <= 0) return;
            if (!paint)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (!shader || !shader.isSupported) return;
                paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                paint.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                paint.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                paint.SetInt("_Cull", (int)CullMode.Off);
                paint.SetInt("_ZWrite", 0);
                paint.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            }
            if (!paint.SetPass(0)) return;
            const int count = 8;
            Vector3 center = Center + Vector3.up * 0.024f;
            GL.Begin(GL.LINES);
            for (int i = -count; i <= count; i++)
            {
                float a = i == 0 ? 1 : 0.67f - Mathf.Abs(i) * 0.07f;
                GL.Color(new Color(0.82f, 1, 0.98f, a));
                GL.Vertex(center + new Vector3(i, 0, -count) * Step);
                GL.Vertex(center + new Vector3(i, 0, count) * Step);
                GL.Vertex(center + new Vector3(-count, 0, i) * Step);
                GL.Vertex(center + new Vector3(count, 0, i) * Step);
            }
            GL.End();
        }
    }
}
