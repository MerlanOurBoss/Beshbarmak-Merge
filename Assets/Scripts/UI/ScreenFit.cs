using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak
{
    /// <summary>
    /// Keeps the 520x940 field fully visible on any screen: the canvas scaler fits the UI frame,
    /// and the camera is sized from the canvas so world and UI line up. Also stretches the page background.
    /// </summary>
    [ExecuteAlways]
    public class ScreenFit : MonoBehaviour
    {
        public Camera cam;
        public CanvasScaler scaler;
        public RectTransform canvasRect;
        public SpriteRenderer pageGradient;
        public SpriteRenderer pageTile;
        [Tooltip("Share of the screen the field takes on desktop (the prototype used 0.97). Phones use the full screen.")]
        public float desktopFill = 0.97f;

        Vector2 lastSize;

        void OnEnable()
        {
            lastSize = Vector2.zero;
            if (scaler != null)
            {
                float fill = Application.isMobilePlatform ? 1f : desktopFill;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                scaler.referenceResolution = new Vector2(World.W / fill, World.H / fill);
            }
        }

        void LateUpdate()
        {
            if (cam == null || canvasRect == null) return;
            var size = canvasRect.rect.size;
            if (size == lastSize || size.x <= 0f || size.y <= 0f) return;
            lastSize = size;

            cam.orthographicSize = size.y / (2f * World.PPU);
            // A little larger than the view, so camera shake never shows the edges.
            float vw = size.x / World.PPU + 0.4f, vh = size.y / World.PPU + 0.4f;
            var c = cam.transform.position;

            if (pageGradient != null && pageGradient.sprite != null)
            {
                var b = pageGradient.sprite.bounds.size;
                pageGradient.transform.position = new Vector3(c.x, c.y, 0f);
                pageGradient.transform.localScale = new Vector3(vw / b.x, vh / b.y, 1f);
            }
            if (pageTile != null)
            {
                pageTile.transform.position = new Vector3(c.x, c.y, 0f);
                pageTile.size = new Vector2(vw, vh);
            }
        }
    }
}
