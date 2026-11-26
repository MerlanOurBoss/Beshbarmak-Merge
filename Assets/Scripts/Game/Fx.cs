using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Confetti bursts and gold crumbs (one shared particle system), expanding rings, and "ghosts" of
    /// merged dishes flying into each other.
    /// </summary>
    public class Fx : MonoBehaviour
    {
        public Material particleMaterial;
        public Material lineMaterial;
        public int particleSortingOrder = 30;
        public int ringSortingOrder = 20;
        public int ghostSortingOrder = 9; // under the dishes, so the new dish pops on top

        public const float ConvergeTime = 0.09f;

        static readonly Color[] Gold =
        {
            Hex.C("#f2c448"), Hex.C("#ffe27a"), Hex.C("#e0a91f"), Hex.C("#fff3b0"),
        };

        static readonly Color[] Confetti =
        {
            Hex.C("#f2c448"), Hex.C("#1bb3cf"), Hex.C("#e83f5b"), Color.white, Hex.C("#7ac943"), Hex.C("#ff8f2a"),
        };

        const int RingSegments = 48;

        class RingAnim
        {
            public LineRenderer line;
            public Vector2 pos;
            public float radiusPx, t, life;
        }

        class GhostAnim
        {
            public SpriteRenderer sr;
            public Vector3 from, to, scale;
            public float t;
        }

        ParticleSystem particles;
        readonly List<RingAnim> rings = new();
        readonly Stack<LineRenderer> linePool = new();
        readonly List<GhostAnim> ghosts = new();
        readonly Stack<SpriteRenderer> ghostPool = new();

        void Awake() => BuildParticles();

        void BuildParticles()
        {
            var go = new GameObject("Confetti");
            go.transform.SetParent(transform, false);
            particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startSpeed = 0f;
            main.startLifetime = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 4000;
            main.gravityModifier = 7f / 9.81f; // 700 px/s² like the prototype

            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var col = particles.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.286f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

            var drag = particles.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 1000f;
            drag.drag = 1.2f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = particleMaterial;
            r.sortingOrder = particleSortingOrder;
            r.renderMode = ParticleSystemRenderMode.Billboard;

            particles.Play();
        }

        /// <summary>Burst of dots around <paramref name="pos"/> (Unity units). Radius is in world pixels.</summary>
        public void Burst(Vector2 pos, float radiusPx, Color? color, int count)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                float sp = (120f + Random.value * 320f) * (0.6f + radiusPx / 110f);
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                ep.position = new Vector3(pos.x + ca * radiusPx * 0.5f / World.PPU, pos.y - sa * radiusPx * 0.5f / World.PPU, 0f);
                ep.velocity = new Vector3(ca * sp, -(sa * sp - 120f), 0f) / World.PPU;
                ep.startSize = 2f * (2f + Random.value * 3.5f) * (1f + radiusPx / 90f) / World.PPU;
                ep.startLifetime = 0.5f + Random.value * 0.45f;
                ep.startColor = color ?? Confetti[i % Confetti.Length];
                particles.Emit(ep, 1);
            }
        }

        /// <summary>
        /// Gold crumbs and bright sparks flying out of a merge: smaller and faster than confetti.
        /// </summary>
        public void Crumbs(Vector2 pos, float radiusPx, int count)
        {
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                bool spark = i % 3 == 0;
                float a = Random.value * Mathf.PI * 2f;
                float sp = (spark ? 380f : 200f) + Random.value * 300f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                ep.position = new Vector3(pos.x + ca * radiusPx * 0.35f / World.PPU, pos.y + sa * radiusPx * 0.35f / World.PPU, 0f);
                ep.velocity = new Vector3(ca * sp, sa * sp + 150f, 0f) / World.PPU;
                ep.startSize = (spark ? 2.5f + Random.value * 2f : 3.5f + Random.value * 3f) * (1f + radiusPx / 120f) / World.PPU;
                ep.startLifetime = spark ? 0.25f + Random.value * 0.2f : 0.55f + Random.value * 0.4f;
                ep.startColor = spark ? Color.white : Gold[i % Gold.Length];
                particles.Emit(ep, 1);
            }
        }

        /// <summary>
        /// A copy of a merged dish that flies to <paramref name="to"/> and shrinks, so the two dishes
        /// look like they jump into each other. Purely visual; the physical bodies are already gone.
        /// </summary>
        public void Converge(SpriteRenderer source, Vector2 to)
        {
            if (source == null || source.sprite == null) return;
            var sr = ghostPool.Count > 0 ? ghostPool.Pop() : NewGhost();
            sr.gameObject.SetActive(true);
            sr.sprite = source.sprite;
            sr.color = Color.white;
            sr.transform.rotation = source.transform.rotation;
            var g = new GhostAnim { sr = sr, from = source.transform.position, to = to, scale = source.transform.lossyScale };
            g.from.z = 0f;
            ghosts.Add(g);
            UpdateGhost(g);
        }

        public void Ring(Vector2 pos, float radiusPx, float life)
        {
            var line = linePool.Count > 0 ? linePool.Pop() : NewLine();
            line.gameObject.SetActive(true);
            var ring = new RingAnim { line = line, pos = pos, radiusPx = radiusPx, life = life };
            rings.Add(ring);
            UpdateRing(ring);
        }

        public void Clear()
        {
            if (particles != null) particles.Clear();
            foreach (var r in rings) Release(r.line);
            rings.Clear();
            foreach (var g in ghosts) ReleaseGhost(g.sr);
            ghosts.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.t += dt;
                if (r.t >= r.life)
                {
                    Release(r.line);
                    rings.RemoveAt(i);
                }
                else UpdateRing(r);
            }
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                g.t += dt;
                if (g.t >= ConvergeTime)
                {
                    ReleaseGhost(g.sr);
                    ghosts.RemoveAt(i);
                }
                else UpdateGhost(g);
            }
        }

        static void UpdateGhost(GhostAnim g)
        {
            float k = Mathf.Clamp01(g.t / ConvergeTime);
            float e = k * k; // accelerates into the centre
            g.sr.transform.position = Vector3.Lerp(g.from, g.to, e);
            g.sr.transform.localScale = g.scale * (1f - 0.45f * e);
            g.sr.color = new Color(1f, 1f, 1f, 1f - 0.6f * k);
        }

        SpriteRenderer NewGhost()
        {
            var go = new GameObject("Ghost");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = ghostSortingOrder;
            return sr;
        }

        void ReleaseGhost(SpriteRenderer sr)
        {
            sr.gameObject.SetActive(false);
            ghostPool.Push(sr);
        }

        void UpdateRing(RingAnim r)
        {
            float k = r.t / r.life;
            float rad = r.radiusPx * (1f + k * 0.8f) / World.PPU;
            for (int i = 0; i < RingSegments; i++)
            {
                float a = i / (float)RingSegments * Mathf.PI * 2f;
                r.line.SetPosition(i, new Vector3(r.pos.x + Mathf.Cos(a) * rad, r.pos.y + Mathf.Sin(a) * rad, 0f));
            }
            r.line.widthMultiplier = (4f * (1f - k) + 1f) / World.PPU;
            var c = Hex.Rgba(255, 240, 190, (1f - k) * 0.8f);
            r.line.startColor = c;
            r.line.endColor = c;
        }

        LineRenderer NewLine()
        {
            var go = new GameObject("Ring");
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = RingSegments;
            line.numCapVertices = 0;
            line.numCornerVertices = 0;
            line.sortingOrder = ringSortingOrder;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        void Release(LineRenderer line)
        {
            line.gameObject.SetActive(false);
            linePool.Push(line);
        }
    }
}
