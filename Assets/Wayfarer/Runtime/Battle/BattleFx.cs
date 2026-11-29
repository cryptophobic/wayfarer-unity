using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wayfarer.Battle
{
    /// Short-lived effects of the battle replay, built in code: bursts of sparks, flames, dust and
    /// smoke (particle systems that destroy themselves), a lightning bolt, and the glowing ring under
    /// the unit whose turn it is. Flat, untextured particles on purpose: they match the low-poly look.
    public static class BattleFx
    {
        static Material particles;

        /// Unlit, see-through, coloured by the particles' (or the line's) own colours.
        public static Material ParticleMaterial
        {
            get
            {
                if (particles != null) return particles;
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) throw new InvalidOperationException("URP Particles/Unlit shader not found");
                particles = new Material(shader) { name = "Battle Fx" };
                particles.SetFloat("_Surface", 1f);
                particles.SetFloat("_Blend", 0f);
                particles.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                particles.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                particles.SetFloat("_ZWrite", 0f);
                particles.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                particles.renderQueue = (int)RenderQueue.Transparent;
                return particles;
            }
        }

        /// A one-off burst of particles at `at`. rise: how strongly they float up (smoke, flames) or,
        /// below zero, fall (sparks). speed: the battle's playback speed.
        public static void Burst(Transform parent, Vector3 at, Color from, Color to, int count, float velocity,
                                 float size, float life, float rise, float spread, float speed)
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // it starts playing defaults at once

            var main = ps.main;
            main.duration = life;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(velocity * 0.4f, velocity);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(from, to);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI);
            main.gravityModifier = -rise;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.simulationSpeed = speed;
            main.maxParticles = count * 2;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = spread;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;

            var shrink = ps.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = ParticleMaterial;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            ps.Play();
        }

        // ---------- the kinds of effect the replay uses ----------

        public static void Sparks(Transform p, Vector3 at, float speed) =>
            Burst(p, at, new Color(1f, 1f, 0.85f), new Color(1f, 0.7f, 0.25f), 14, 3.2f, 0.09f, 0.35f, -0.6f, 0.08f, speed);

        public static void Blood(Transform p, Vector3 at, float speed) =>   // a dark red spray, toy-like, not gory
            Burst(p, at, new Color(0.85f, 0.15f, 0.12f), new Color(0.55f, 0.05f, 0.05f), 8, 1.8f, 0.08f, 0.4f, -1.2f, 0.06f, speed);

        public static void ShieldSparks(Transform p, Vector3 at, float speed) =>
            Burst(p, at, new Color(0.75f, 0.9f, 1f), new Color(0.35f, 0.6f, 1f), 16, 2.6f, 0.08f, 0.35f, -0.4f, 0.12f, speed);

        public static void Flames(Transform p, Vector3 at, float speed) =>
            Burst(p, at, new Color(1f, 0.85f, 0.3f), new Color(0.95f, 0.25f, 0.08f), 16, 1.1f, 0.2f, 0.65f, 0.6f, 0.3f, speed);

        public static void Dust(Transform p, Vector3 at, float speed) =>
            Burst(p, at, new Color(0.72f, 0.63f, 0.48f, 0.7f), new Color(0.55f, 0.5f, 0.42f, 0.5f), 6, 0.5f, 0.18f, 0.5f, 0.15f, 0.2f, speed);

        public static void Smoke(Transform p, Vector3 at, float speed) =>
            Burst(p, at, new Color(0.6f, 0.6f, 0.6f, 0.7f), new Color(0.4f, 0.4f, 0.42f, 0.5f), 12, 0.6f, 0.3f, 0.9f, 0.25f, 0.3f, speed);

        public static void Glitter(Transform p, Vector3 at, Color c, float speed) =>   // a spell gathering in the hands
            Burst(p, at, c, Color.white, 10, 0.8f, 0.07f, 0.5f, 0.5f, 0.25f, speed);

        /// A jagged bolt from the sky to `at` that flickers for a moment, then sparks where it strikes.
        public static void Lightning(Transform p, Vector3 at, float speed)
        {
            var go = new GameObject("Lightning");
            go.transform.SetParent(p, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = ParticleMaterial;
            line.widthMultiplier = 0.09f;
            line.positionCount = 9;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            var bright = new Color(0.85f, 0.92f, 1f);
            line.startColor = bright;
            line.endColor = new Color(0.55f, 0.75f, 1f);
            var bolt = go.AddComponent<FxBolt>();
            bolt.From = at + new Vector3(0.6f, 6f, -0.4f);
            bolt.To = at + Vector3.up * 0.3f;
            bolt.Seconds = 0.3f / Mathf.Max(0.1f, speed);
            Burst(p, at + Vector3.up * 0.3f, bright, new Color(0.5f, 0.7f, 1f), 18, 3.5f, 0.08f, 0.35f, -0.3f, 0.1f, speed);
        }

        /// A flat ring (inner to outer radius), lying on the ground: the marker under the active unit.
        public static Mesh Ring(float inner, float outer, int segments = 40)
        {
            var verts = new Vector3[segments * 2];
            var tris = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts[i * 2] = d * inner;
                verts[i * 2 + 1] = d * outer;
                int j = (i + 1) % segments;
                // clockwise seen from above
                tris[i * 6] = i * 2; tris[i * 6 + 1] = j * 2; tris[i * 6 + 2] = j * 2 + 1;
                tris[i * 6 + 3] = i * 2; tris[i * 6 + 4] = j * 2 + 1; tris[i * 6 + 5] = i * 2 + 1;
            }
            var mesh = new Mesh { name = "Ring", vertices = verts, triangles = tris };
            var normals = new Vector3[verts.Length];
            Array.Fill(normals, Vector3.up);
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// Keeps a lightning line jagged and flickering for a moment, then removes it.
    sealed class FxBolt : MonoBehaviour
    {
        public Vector3 From, To;
        public float Seconds = 0.3f;
        LineRenderer line;
        float t;

        void Awake() => line = GetComponent<LineRenderer>();

        void Update()
        {
            t += Time.deltaTime;
            if (t >= Seconds) { Destroy(gameObject); return; }
            int n = line.positionCount;
            for (int i = 0; i < n; i++)
            {
                float k = i / (n - 1f);
                var p = Vector3.Lerp(From, To, k);
                if (i > 0 && i < n - 1) p += new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0f, UnityEngine.Random.Range(-0.25f, 0.25f));
                line.SetPosition(i, p);
            }
            line.widthMultiplier = 0.09f * (1f - t / Seconds) * (UnityEngine.Random.value < 0.25f ? 0.4f : 1f);
        }
    }
}
