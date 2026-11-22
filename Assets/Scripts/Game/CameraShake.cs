using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Shakes the camera and the UI frame together, so the HUD stays aligned with the field.</summary>
    public class CameraShake : MonoBehaviour
    {
        [Tooltip("The 520x940 UI frame; moved by the same amount as the world.")]
        public RectTransform uiFrame;

        Vector3 camBase;
        Vector2 frameBase;
        float amplitude, duration, t;

        void Awake()
        {
            camBase = transform.localPosition;
            if (uiFrame != null) frameBase = uiFrame.anchoredPosition;
        }

        /// <summary>Amplitude in world pixels.</summary>
        public void Shake(float amplitudePx, float seconds)
        {
            float left = amplitude * Remaining();
            if (amplitudePx < left) return;
            amplitude = amplitudePx;
            duration = Mathf.Max(0.01f, seconds);
            t = 0f;
        }

        float Remaining() => amplitude <= 0f ? 0f : Mathf.Clamp01(1f - t / duration);

        void LateUpdate()
        {
            if (amplitude <= 0f) return;
            t += Time.deltaTime;
            float k = Remaining();
            if (k <= 0f)
            {
                amplitude = 0f;
                Apply(Vector2.zero);
                return;
            }
            Apply(Random.insideUnitCircle * amplitude * k * k);
        }

        void Apply(Vector2 px)
        {
            transform.localPosition = camBase + (Vector3)(px / World.PPU);
            // Moving the camera right moves the picture left; move the UI the same way as the picture.
            if (uiFrame != null) uiFrame.anchoredPosition = frameBase - px;
        }
    }
}
