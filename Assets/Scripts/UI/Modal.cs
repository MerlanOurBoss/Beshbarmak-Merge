using UnityEngine;
using UnityEngine.EventSystems;

namespace Beshbarmak
{
    /// <summary>One dialog: darkened backdrop that fades in and a card that pops. Runs on unscaled time.</summary>
    public class Modal : MonoBehaviour, IPointerClickHandler
    {
        public Modals owner;
        public CanvasGroup group;
        public RectTransform card;
        [Tooltip("Close when the dark area around the card is clicked.")]
        public bool closeOnBackdrop = true;

        public bool IsOpen { get; private set; }
        float t;

        public void Open()
        {
            IsOpen = true;
            t = 0f;
            gameObject.SetActive(true);
            Apply();
        }

        public void Close()
        {
            IsOpen = false;
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsOpen) return;
            t += Time.unscaledDeltaTime;
            Apply();
        }

        void Apply()
        {
            group.alpha = Mathf.Clamp01(t / 0.2f);
            float k = Mathf.Clamp01(t / 0.28f);
            card.localScale = Vector3.one * Mathf.LerpUnclamped(0.8f, 1f, Ease.OutBack(k));
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (closeOnBackdrop && e.pointerPressRaycast.gameObject == gameObject) owner.Close(this);
        }
    }
}
