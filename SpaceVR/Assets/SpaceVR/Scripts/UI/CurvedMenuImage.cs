using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>Image с сегментированной сеткой: фон изгибается, а не остаётся плоской хордой.</summary>
    public sealed class CurvedMenuImage : Image
    {
        public RectTransform curveRoot;
        public float uiScale = 0.0011f;
        public float curveRadius = 1.05f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (curveRoot == null || sprite != null)
            {
                base.OnPopulateMesh(vh);
                return;
            }

            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            int segments = Mathf.Clamp(Mathf.CeilToInt(rect.width / 45f), 1, 24);
            Color32 vertexColor = color;

            for (int x = 0; x <= segments; x++)
            {
                float u = x / (float)segments;
                float px = Mathf.Lerp(rect.xMin, rect.xMax, u);
                Vector3 bottom = CurvedMenuGeometry.Bend(new Vector3(px, rect.yMin, 0f), transform, curveRoot, uiScale, curveRadius);
                Vector3 top = CurvedMenuGeometry.Bend(new Vector3(px, rect.yMax, 0f), transform, curveRoot, uiScale, curveRadius);
                vh.AddVert(bottom, vertexColor, new Vector2(u, 0f));
                vh.AddVert(top, vertexColor, new Vector2(u, 1f));
            }

            for (int x = 0; x < segments; x++)
            {
                int bottom = x * 2;
                int top = bottom + 1;
                int nextBottom = bottom + 2;
                int nextTop = bottom + 3;
                vh.AddTriangle(bottom, top, nextTop);
                vh.AddTriangle(nextTop, nextBottom, bottom);
            }
        }
    }
}
