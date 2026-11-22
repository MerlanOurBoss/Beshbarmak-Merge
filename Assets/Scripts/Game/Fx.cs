using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Confetti bursts (one shared particle system) and expanding rings on merges.</summary>
    public class Fx : MonoBehaviour
    {
        public Material particleMaterial;
        public Material lineMaterial;
        public int particleSortingOrder = 30;
        public int ringSortingOrder = 20;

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

        ParticleSystem particles;
        readonly List<RingAnim> rings = new();
        readonly Stack<LineRenderer> linePool = new();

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
