using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Layout of the game field in "world pixels" (same numbers as the HTML prototype, 520x940,
    /// y pointing down) and conversion to Unity units (100 px = 1 unit, y up, origin in the centre).
    /// </summary>
    public static class World
    {
        public const float W = 520f, H = 940f, PPU = 100f;
        public const float BoxL = 40f, BoxR = 480f, BoxTop = 212f, BoxFloor = 812f, Wall = 22f;
        public const float DropY = 160f, RailY = 116f;

        /// <summary>The kazan has an oval bottom: a half-ellipse this deep; above it the walls are straight.</summary>
        public const float BowlDepth = 200f;
        public const float BowlCX = (BoxL + BoxR) * 0.5f, BowlA = (BoxR - BoxL) * 0.5f, BowlCY = BoxFloor - BowlDepth;

        /// <summary>Inner bottom of the kazan under x, in world pixels.</summary>
        public static float FloorAt(float x)
        {
            float u = Mathf.Clamp01(Mathf.Abs(x - BowlCX) / BowlA);
            return BowlCY + BowlDepth * Mathf.Sqrt(1f - u * u);
        }

        public static float UX(float x) => (x - W * 0.5f) / PPU;
        public static float UY(float y) => (H * 0.5f - y) / PPU;
        public static Vector3 U(float x, float y) => new Vector3(UX(x), UY(y), 0f);
        public static float PX(float ux) => ux * PPU + W * 0.5f;
        public static float PY(float uy) => H * 0.5f - uy * PPU;

        /// <summary>Anchored position for a UI element anchored to the top-left of the 520x940 frame.</summary>
        public static Vector2 UI(float x, float y) => new Vector2(x, -y);
    }

    public static class Ease
    {
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);

        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }

        /// <summary>Damped spring from 0.6 to 1 (t in seconds): overshoots to ~1.15, wobbles, settles in ~0.5 s.</summary>
        public static float Spring(float t)
        {
            if (t >= 0.8f) return 1f;
            return 1f - 0.4f * Mathf.Exp(-t * 7f) * Mathf.Cos(t * 24f);
        }
    }

    public static class Hex
    {
        public static Color C(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = alpha;
            return c;
        }

        public static Color Rgba(int r, int g, int b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);
    }
}
