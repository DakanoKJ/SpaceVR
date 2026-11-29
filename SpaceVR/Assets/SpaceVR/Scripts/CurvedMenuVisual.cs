using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>Общее цилиндрическое искривление вершин меню вокруг игрока.</summary>
    internal static class CurvedMenuGeometry
    {
        internal static Vector3 Bend(Vector3 point, Transform graphic, RectTransform root, float uiScale, float radius)
        {
            if (root == null || uiScale <= 0f || radius <= 0f) return point;

            Matrix4x4 toRoot = root.worldToLocalMatrix * graphic.localToWorldMatrix;
            Matrix4x4 fromRoot = graphic.worldToLocalMatrix * root.localToWorldMatrix;
            Vector3 canvasPoint = toRoot.MultiplyPoint3x4(point);

            float angle = canvasPoint.x * uiScale / radius;
            float curvedX = Mathf.Sin(angle) * radius / uiScale;
            float curvedZ = (Mathf.Cos(angle) - 1f) * radius / uiScale;
            canvasPoint = new Vector3(curvedX, canvasPoint.y, canvasPoint.z + curvedZ);
            return fromRoot.MultiplyPoint3x4(canvasPoint);
        }
    }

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

    /// <summary>Изгибает геометрию TMP по той же поверхности, что и CurvedMenuImage.</summary>
    public sealed class CurvedMenuTextEffect : BaseMeshEffect
    {
        public RectTransform curveRoot;
        public float uiScale = 0.0011f;
        public float curveRadius = 1.05f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || curveRoot == null) return;
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                UIVertex vertex = UIVertex.simpleVert;
                vh.PopulateUIVertex(ref vertex, i);
                vertex.position = CurvedMenuGeometry.Bend(vertex.position, transform, curveRoot, uiScale, curveRadius);
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
