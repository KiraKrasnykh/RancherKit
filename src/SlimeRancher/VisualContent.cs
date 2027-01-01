using System;
using System.Collections.Generic;
using RancherKit.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RancherKit.SlimeRancher
{
    internal sealed class VariantMark : MonoBehaviour
    {
        public string Key;
        public Color Tint;
        private readonly List<Renderer> bodies = new List<Renderer>();
        private readonly List<Material> materials = new List<Material>();
        private MaterialPropertyBlock block;
        private float nextCheck;

        private void LateUpdate()
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.5f;
            // The game can replace the body when the appearance changes.
            if (block == null) block = new MaterialPropertyBlock();
            GetComponentsInChildren(true, bodies);
            foreach (var renderer in bodies)
            {
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                {
                    var mat = materials[i];
                    if (!mat || !mat.HasProperty("_TopColor")) continue;
                    renderer.GetPropertyBlock(block, i);
                    if (block.isEmpty) renderer.GetPropertyBlock(block);
                    block.SetColor("_TopColor", Color.Lerp(Tint, Color.white, 0.25f));
                    block.SetColor("_MiddleColor", Tint);
                    block.SetColor("_BottomColor", Color.Lerp(Tint, Color.black, 0.45f));
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }
    }

    public sealed partial class Plugin
    {
        private readonly List<KeyValuePair<string, ResourcePlan.Grade>> grades =
            new List<KeyValuePair<string, ResourcePlan.Grade>>();
        private int gradeIndex = -1;
        private GradePass pass;
        private static Material particleMaterial;

        private static void ModelReady(Identifiable __instance)
        {
            if (!instance || !__instance || !Identifiable.IsSlime(__instance.id) || __instance.GetComponent<VariantMark>()) return;
            try
            {
                foreach (var package in instance.loaded)
                foreach (var item in package.Value.Variants)
                {
                    var v = item.Value;
                    if (v.Base != __instance.id.ToString() || !v.Matches(__instance.GetActorId())) continue;
                    var marker = __instance.gameObject.AddComponent<VariantMark>();
                    marker.Key = package.Key + "/" + item.Key;
                    marker.Tint = ParseColor(v.Color);
                    var movement = __instance.GetComponent<SlimeRandomMove>();
                    if (movement)
                    {
                        movement.scootSpeedFactor *= v.Speed;
                        movement.verticalFactor *= v.Jump;
                    }
                    if (v.Effect != "") SpawnVisual(package.Key, v.Effect, __instance.transform);
                    return;
                }
            }
            catch (Exception e) { instance.Logger.LogError(e); }
        }

        private static void AddParticles(GameObject parent, ResourcePlan.Emitter spec)
        {
            if (!particleMaterial)
            {
                var shader = Shader.Find("Sprites/Default");
                if (!shader || !shader.isSupported) throw new InvalidOperationException("Missing particle shader");
                var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                    tex.SetPixel(x, y, new Color(1,1,1, Mathf.SmoothStep(0, 1, (1 - d) * 1.6f)));
                }
                tex.Apply(false, true);
                particleMaterial = new Material(shader) { mainTexture = tex, name = "RK.Motes" };
            }
            var go = new GameObject("RK.Particles");
            go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = 96;
            main.startLifetime = spec.Life;
            main.startSize = new ParticleSystem.MinMaxCurve(spec.Size * 0.5f, spec.Size);
            main.startSpeed = spec.Speed;
            main.startColor = ParseColor(spec.Color);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            main.loop = true;
            var emission = ps.emission;
            emission.rateOverTime = spec.Rate;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = spec.Radius;
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.18f), new GradientAlphaKey(0, 1) });
            fade.color = g;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private void UpdateGrade(Camera camera)
        {
            if (grades.Count == 0) return;
            if (Input.GetKeyDown(KeyCode.F8))
            {
                gradeIndex = (gradeIndex + 2) % (grades.Count + 1) - 1;
                Logger.LogInfo("Grade: " + (gradeIndex < 0 ? "off" : grades[gradeIndex].Key));
                Notice(gradeIndex < 0 ? T("Filter off", "Фильтр выключен") : grades[gradeIndex].Key);
            }
            if (pass && pass.gameObject != camera.gameObject) { pass.enabled = false; pass = null; }
            if (!pass && gradeIndex >= 0)
                pass = camera.GetComponent<GradePass>() ?? camera.gameObject.AddComponent<GradePass>();
            if (!pass) return;
            pass.enabled = gradeIndex >= 0;
            if (gradeIndex >= 0) pass.Set(grades[gradeIndex].Value);
        }
    }

    internal sealed class GradePass : MonoBehaviour
    {
        private Material paint;
        private Color tint;
        private float vignette;
        private ResourcePlan.Grade current;

        public void Set(ResourcePlan.Grade grade)
        {
            if (grade == current) return;
            current = grade;
            ColorUtility.TryParseHtmlString(grade.Color, out tint);
            tint.a = grade.Strength;
            vignette = grade.Vignette;
        }

        private void OnDestroy() { if (paint) Destroy(paint); }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Graphics.Blit(source, destination);
            if (current == null) return;
            if (!paint)
            {
                var shader = Shader.Find("Hidden/Internal-Colored");
                if (!shader || !shader.isSupported) { enabled = false; return; }
                paint = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                paint.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                paint.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                paint.SetInt("_Cull", (int)CullMode.Off);
                paint.SetInt("_ZWrite", 0);
                paint.SetInt("_ZTest", (int)CompareFunction.Always);
            }
            RenderTexture.active = destination;
            GL.PushMatrix();
            try
            {
                GL.LoadOrtho();
                if (!paint.SetPass(0)) return;
                GL.Begin(GL.QUADS);
                GL.Color(tint);
                GL.Vertex3(0,0,0); GL.Vertex3(1,0,0); GL.Vertex3(1,1,0); GL.Vertex3(0,1,0);
                GL.End();
                if (vignette <= 0) return;
                const int n = 20;
                for (int y = 0; y < n; y++)
                {
                    GL.Begin(GL.TRIANGLE_STRIP);
                    for (int x = 0; x <= n; x++)
                    for (int k = 0; k < 2; k++)
                    {
                        float u = x / (float)n, v = (y + k) / (float)n;
                        float r = ((u - 0.5f)*(u - 0.5f) + (v - 0.5f)*(v - 0.5f)) * 2;
                        GL.Color(new Color(0.06f, 0.03f, 0.14f, vignette * r * r));
                        GL.Vertex3(u, v, 0);
                    }
                    GL.End();
                }
            }
            finally { GL.PopMatrix(); }
        }
    }
}
