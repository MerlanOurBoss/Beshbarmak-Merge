using UnityEngine;

namespace Beshbarmak
{
    /// <summary>Soft shadow under a dialog card: follows the card's size, position and pop animation.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class ShadowFollower : MonoBehaviour
    {
        public RectTransform target;
        [Tooltip("How far the blur reaches past the card (matches the baked shadow sprite).")]
        public float margin = 50f;
        public Vector2 offset = new(0f, -14f);

        void LateUpdate()
        {
            if (target == null) return;
            var rt = (RectTransform)transform;
            rt.anchoredPosition = target.anchoredPosition + offset;
            rt.sizeDelta = target.rect.size + Vector2.one * (2f * margin);
            rt.localScale = target.localScale;
        }
    }
}
