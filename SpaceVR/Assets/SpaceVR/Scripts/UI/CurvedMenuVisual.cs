using UnityEngine;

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
}
