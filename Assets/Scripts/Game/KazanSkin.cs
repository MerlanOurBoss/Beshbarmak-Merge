using UnityEngine;

namespace Beshbarmak
{
    /// <summary>
    /// Tints the inside of the kazan (drawn over the baked frame, under the dishes) with the chosen
    /// <see cref="Skins"/> gradient. The shape is the kazan's inner outline from <see cref="World"/>.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class KazanSkin : MonoBehaviour
    {
        const int Segments = 40;
        Mesh mesh;

        public void Apply(int index)
        {
            var def = Skins.All[Mathf.Clamp(index, 0, Skins.All.Length - 1)];
            var mr = GetComponent<MeshRenderer>();
            mr.enabled = def.top.a > 0f || def.bottom.a > 0f;
            if (!mr.enabled) return;
            if (mesh == null) Build();
            var colors = new Color[mesh.vertexCount];
            var verts = mesh.vertices;
            float yTop = World.UY(World.BoxTop), yBottom = World.UY(World.BoxFloor);
            for (int i = 0; i < verts.Length; i++)
                colors[i] = Color.Lerp(def.top, def.bottom, Mathf.InverseLerp(yTop, yBottom, verts[i].y));
            mesh.colors = colors;
        }

        /// <summary>Fan from the centre of the kazan: straight walls on top, half-ellipse bottom.</summary>
        void Build()
        {
            const float inset = 2f; // stay inside the painted rim
            var pts = new System.Collections.Generic.List<Vector3>
            {
                World.U(World.BowlCX, (World.BoxTop + World.BoxFloor) * 0.5f),
                World.U(World.BoxL + inset, World.BoxTop),
            };
            for (int i = 0; i <= Segments; i++)
            {
                float t = Mathf.PI * (1f - (float)i / Segments);
                pts.Add(World.U(World.BowlCX + (World.BowlA - inset) * Mathf.Cos(t), World.BowlCY + (World.BowlDepth - inset) * Mathf.Sin(t)));
            }
            pts.Add(World.U(World.BoxR - inset, World.BoxTop));
            pts.Add(pts[1]);

            var tris = new int[(pts.Count - 2) * 3];
            for (int i = 1; i < pts.Count - 1; i++)
            {
                tris[(i - 1) * 3] = 0;
                tris[(i - 1) * 3 + 1] = i + 1;
                tris[(i - 1) * 3 + 2] = i;
            }
            mesh = new Mesh { name = "KazanInside" };
            mesh.SetVertices(pts);
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
