using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>
    /// Button feedback like the prototype's CSS: round buttons grow on hover and shrink while pressed;
    /// big "pill" buttons sink by a few pixels (pressed sprite + label moved down).
    /// </summary>
    public class UIButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public float hoverScale = 1.07f;
        public float pressScale = 0.94f;

        [Header("Optional: sink when pressed")]
        public Image image;
        public Sprite pressedSprite;
        public HorizontalLayoutGroup layout;
        public int pressedOffset = 3;

        bool hover, down;
        float scale = 1f;
        Sprite normalSprite;
        RectOffset basePadding;

        void Awake()
        {
            if (image != null) normalSprite = image.sprite;
            if (layout != null) basePadding = new RectOffset(layout.padding.left, layout.padding.right, layout.padding.top, layout.padding.bottom);
        }

        void OnEnable()
        {
            hover = false;
            SetDown(false);
            scale = 1f;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float target = down ? pressScale : hover ? hoverScale : 1f;
            scale = Mathf.Lerp(scale, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 25f));
            transform.localScale = Vector3.one * scale;
        }

        void SetDown(bool value)
        {
            down = value;
            if (image != null && pressedSprite != null) image.sprite = value ? pressedSprite : normalSprite;
            if (layout != null && basePadding != null)
            {
                int o = value ? pressedOffset : 0;
                layout.padding = new RectOffset(basePadding.left, basePadding.right, basePadding.top + o, basePadding.bottom - o);
            }
        }

        public void OnPointerEnter(PointerEventData e) => hover = true;

        public void OnPointerExit(PointerEventData e)
        {
            hover = false;
            if (down) SetDown(false);
        }

        public void OnPointerDown(PointerEventData e) => SetDown(true);

        public void OnPointerUp(PointerEventData e)
        {
            SetDown(false);
            // Don't keep the button selected, otherwise Space (drop) would also "click" it.
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
