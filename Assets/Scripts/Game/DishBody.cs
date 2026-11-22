using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// One dish in the kazan. Physics is Unity's 2D physics (circle collider); this script handles
    /// the "grow in" after a merge, squash on hard landings, blinking, and reports touching
    /// same-level dishes to the game.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class DishBody : MonoBehaviour
    {
        const float GrowTime = 0.14f;

        [Tooltip("Child that squashes along the impact direction (kept unrotated by the body).")]
        public Transform squash;
        [Tooltip("Picture of the dish, child of 'squash'; turns with the body.")]
        public SpriteRenderer visual;

        public Rigidbody2D Rb { get; private set; }
        public CircleCollider2D Col { get; private set; }
        public int Level { get; private set; }
        public float Born { get; private set; }
        public bool Dead { get; set; }

        /// <summary>Current collider radius in world pixels.</summary>
        public float RadiusPx => Col.radius * World.PPU;
        public float TargetRadiusPx => targetRadius * World.PPU;

        GameController game;
        float targetRadius;
        float grow = 1f;
        float spriteSize = 1f;

        float squashAmp, squashT = 10f, squashAngle;
        Sprite normalSprite, blinkSprite;
        float blinkTimer, blinkLeft;

        public void Init(GameController owner, int level, DishInfo info, float born, bool growing)
        {
            game = owner;
            Level = level;
            Born = born;
            Dead = false;
            Rb = GetComponent<Rigidbody2D>();
            Col = GetComponent<CircleCollider2D>();
            targetRadius = info.radius / World.PPU;
            normalSprite = info.sprite;
            blinkSprite = info.blinkSprite;
            visual.sprite = normalSprite;
            spriteSize = normalSprite != null ? normalSprite.bounds.size.x : 1f;
            grow = growing ? 0f : 1f;
            Col.radius = targetRadius * (growing ? 0.6f : 1f);
            blinkTimer = Random.Range(1.5f, 6f);
            ApplyVisual(0f);
        }

        void FixedUpdate()
        {
            if (grow >= 1f) return;
            grow = Mathf.Min(1f, grow + Time.fixedDeltaTime / GrowTime);
            Col.radius = targetRadius * (0.6f + 0.4f * Ease.OutCubic(grow));
        }

        void LateUpdate() => ApplyVisual(Time.deltaTime);

        void ApplyVisual(float dt)
        {
            float r = grow < 1f ? targetRadius * (0.6f + 0.4f * Ease.OutBack(grow)) : targetRadius;
            visual.transform.localScale = Vector3.one * (2f * r / spriteSize);

            // Damped wobble: squeezed along the impact normal, stretched across it.
            squashT += dt;
            float a = squashAmp * Mathf.Exp(-squashT * 9f) * Mathf.Cos(squashT * 28f);
            squash.rotation = Quaternion.Euler(0f, 0f, squashAngle);
            squash.localScale = new Vector3(1f - a, 1f + a, 1f);
            visual.transform.rotation = transform.rotation;

            if (blinkSprite == null || dt <= 0f) return;
            if (blinkLeft > 0f)
            {
                blinkLeft -= dt;
                if (blinkLeft <= 0f) visual.sprite = normalSprite;
            }
            else if ((blinkTimer -= dt) <= 0f)
            {
                visual.sprite = blinkSprite;
                blinkLeft = 0.13f;
                blinkTimer = Random.Range(2.5f, 6.5f);
            }
        }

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
            if (speed > 3f) game.OnImpact(speed);
        }

        void OnCollisionStay2D(Collision2D c) => Touch(c);

        void Touch(Collision2D c)
        {
            if (Dead) return;
            var other = c.collider.GetComponent<DishBody>();
            if (other != null && !other.Dead && other.Level == Level) game.Merge(this, other);
        }
    }
}
