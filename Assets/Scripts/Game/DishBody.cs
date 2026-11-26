using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// One dish in the kazan. Physics is Unity's 2D physics; the collider is the convex hull of the
    /// sprite's physics shape, so non-round dishes (samsa, manty, kazy) touch where they are drawn. This script handles
    /// the springy "pop in" after a merge, squash on hard landings, the face (blinking, scared when
    /// the kazan is almost full, squinting after a hard hit, happy after a merge), and reports touching
    /// same-level dishes to the game.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(PolygonCollider2D))]
    public class DishBody : MonoBehaviour
    {
        const float GrowTime = 0.14f;
        const float SquintTime = 0.35f, HappyTime = 1.1f;
        /// <summary>Impact speed (units/s) along the normal that makes a dish squint.</summary>
        public const float SquintSpeed = 4.5f;

        public enum Mood { Normal, Blink, Scared, Squint, Happy }

        [Tooltip("Child that squashes along the impact direction (kept unrotated by the body).")]
        public Transform squash;
        [Tooltip("Picture of the dish, child of 'squash'; turns with the body.")]
        public SpriteRenderer visual;

        public Rigidbody2D Rb { get; private set; }
        public PolygonCollider2D Col { get; private set; }
        public int Level { get; private set; }
        public float Born { get; private set; }
        public bool Dead { get; set; }

        /// <summary>Current nominal radius in world pixels (the catalog radius while growing after a merge).</summary>
        public float RadiusPx => targetRadius * colliderScale * World.PPU;
        public float TargetRadiusPx => targetRadius * World.PPU;
        /// <summary>Highest point of the collider in world pixels (y down), for the danger line.</summary>
        public float TopPx => World.PY(Col.bounds.max.y);

        GameController game;
        float targetRadius;
        float grow = 1f;
        float spriteSize = 1f;
        float colliderScale = 1f;
        Vector2[] hull, path;

        float squashAmp, squashT = 10f, squashAngle;
        float popT = 10f;
        DishInfo info;
        float blinkTimer, blinkLeft, squintLeft, happyLeft;

        public Mood Face { get; private set; }

        public void Init(GameController owner, int level, DishInfo info, float born, bool growing)
        {
            game = owner;
            Level = level;
            Born = born;
            Dead = false;
            Rb = GetComponent<Rigidbody2D>();
            Col = GetComponent<PolygonCollider2D>();
            targetRadius = info.radius / World.PPU;
            this.info = info;
            visual.sprite = info.sprite;
            spriteSize = info.sprite != null ? info.sprite.bounds.size.x : 1f;
            hull = HullOf(info.sprite);
            if (path == null || path.Length != hull.Length) path = new Vector2[hull.Length];
            grow = growing ? 0f : 1f;
            popT = growing ? 0f : 10f;
            SetColliderScale(growing ? 0.6f : 1f);
            blinkTimer = Random.Range(1.5f, 6f);
            squintLeft = blinkLeft = 0f;
            happyLeft = growing ? HappyTime : 0f;
            Face = Mood.Normal;
            ApplyVisual(0f);
        }

        void FixedUpdate()
        {
            if (game != null && game.SimDriven) return; // the balance bot calls Grow itself
            Grow(Time.fixedDeltaTime);
        }

        /// <summary>A freshly merged dish grows its collider from 60 % to full size.</summary>
        internal void Grow(float dt)
        {
            if (grow >= 1f) return;
            grow = Mathf.Min(1f, grow + dt / GrowTime);
            SetColliderScale(0.6f + 0.4f * Ease.OutCubic(grow));
        }

        /// <summary>Collider = sprite hull scaled like the picture at full size, times <paramref name="k"/>.</summary>
        void SetColliderScale(float k)
        {
            colliderScale = k;
            float s = 2f * targetRadius / spriteSize * k;
            for (int i = 0; i < hull.Length; i++) path[i] = hull[i] * s;
            Col.pathCount = 1;
            Col.SetPath(0, path);
        }

        static readonly Dictionary<Sprite, Vector2[]> Hulls = new();
        static readonly List<Vector2> ShapeTmp = new();

        /// <summary>
        /// Convex hull of the sprite's physics shape, in sprite units. Convex so dishes roll and slide
        /// instead of snagging on folds; a circle of the sprite's size if there is no shape.
        /// </summary>
        internal static Vector2[] HullOf(Sprite sprite)
        {
            if (sprite != null && Hulls.TryGetValue(sprite, out var cached)) return cached;
            var pts = new List<Vector2>();
            if (sprite != null)
                for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
                {
                    sprite.GetPhysicsShape(i, ShapeTmp);
                    pts.AddRange(ShapeTmp);
                }
            Vector2[] h = pts.Count >= 3 ? ConvexHull(pts) : null;
            if (h == null || h.Length < 3)
            {
                float r = sprite != null ? sprite.bounds.extents.x : 0.5f;
                h = new Vector2[24];
                for (int i = 0; i < h.Length; i++)
                {
                    float a = i * Mathf.PI * 2f / h.Length;
                    h[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
            }
            if (sprite != null) Hulls[sprite] = h;
            return h;
        }

        /// <summary>Andrew's monotone chain, counter-clockwise, without collinear points.</summary>
        static Vector2[] ConvexHull(List<Vector2> pts)
        {
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new Vector2[pts.Count * 2];
            int k = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                while (k >= 2 && Cross(h[k - 2], h[k - 1], pts[i]) <= 0f) k--;
                h[k++] = pts[i];
            }
            for (int i = pts.Count - 2, t = k + 1; i >= 0; i--)
            {
                while (k >= t && Cross(h[k - 2], h[k - 1], pts[i]) <= 0f) k--;
                h[k++] = pts[i];
            }
            System.Array.Resize(ref h, k - 1);
            return h;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        void LateUpdate() => ApplyVisual(Time.deltaTime);

        void ApplyVisual(float dt)
        {
            // Springy pop after a merge: starts at 60 %, overshoots a few times, settles.
            popT += dt;
            float r = targetRadius * Ease.Spring(popT);
            visual.transform.localScale = Vector3.one * (2f * r / spriteSize);

            // Damped wobble: squeezed along the impact normal, stretched across it.
            squashT += dt;
            float a = squashAmp * Mathf.Exp(-squashT * 9f) * Mathf.Cos(squashT * 28f);
            squash.rotation = Quaternion.Euler(0f, 0f, squashAngle);
            squash.localScale = new Vector3(1f - a, 1f + a, 1f);
            visual.transform.rotation = transform.rotation;

            if (dt > 0f) UpdateFace(dt);
        }

        void UpdateFace(float dt)
        {
            squintLeft -= dt;
            happyLeft -= dt;
            blinkLeft -= dt;
            if (blinkLeft <= 0f && (blinkTimer -= dt) <= 0f)
            {
                blinkLeft = 0.13f;
                blinkTimer = Random.Range(2.5f, 6.5f);
            }

            // A freshly merged dish stays happy even if it lands hard; everyone smiles during a feast.
            Mood m = happyLeft > 0f ? Mood.Happy
                : squintLeft > 0f ? Mood.Squint
                : game != null && game.Danger ? Mood.Scared
                : game != null && game.FeastActive ? Mood.Happy
                : blinkLeft > 0f ? Mood.Blink
                : Mood.Normal;
            SetFace(m);
        }

        void SetFace(Mood m)
        {
            Face = m;
            Sprite s = m switch
            {
                Mood.Squint => info.squintSprite,
                Mood.Happy => info.happySprite,
                Mood.Scared => info.scaredSprite,
                Mood.Blink => info.blinkSprite,
                _ => null,
            };
            visual.sprite = s != null ? s : info.sprite;
        }

        /// <summary>Squeeze the eyes shut for a moment (hard hit).</summary>
        public void Squint() => squintLeft = SquintTime;

        void OnCollisionEnter2D(Collision2D c)
        {
            Touch(c);
            if (Dead || c.contactCount == 0) return;
            Vector2 n = c.GetContact(0).normal;
            float speed = Mathf.Abs(Vector2.Dot(c.relativeVelocity, n));
            float amp = Mathf.Clamp((speed - 1f) / 14f, 0f, 0.16f);
            float current = squashAmp * Mathf.Exp(-squashT * 9f);
            if (amp > 0.02f && amp > current)
            {
                squashAmp = amp;
                squashT = 0f;
                squashAngle = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg;
            }
            if (speed > SquintSpeed && GameTimeAlive > 0.05f) Squint();
            if (speed > 3f) game.OnImpact(speed);
        }

        float GameTimeAlive => game != null ? game.GameTime - Born : 1f;

        void OnCollisionStay2D(Collision2D c) => Touch(c);

        void Touch(Collision2D c)
        {
            if (Dead) return;
            var other = c.collider.GetComponent<DishBody>();
            if (other != null && !other.Dead && other.Level == Level) game.Merge(this, other);
        }
    }
}
