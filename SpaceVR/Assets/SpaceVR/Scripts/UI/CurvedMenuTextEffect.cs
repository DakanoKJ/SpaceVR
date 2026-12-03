using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceVR
{
    /// <summary>Изгибает геометрию TMP и UGUI-текста по той же цилиндрической поверхности, что и CurvedMenuImage.</summary>
    public sealed class CurvedMenuTextEffect : BaseMeshEffect
    {
        public RectTransform curveRoot;
        public float uiScale = 0.0011f;
        public float curveRadius = 1.05f;

        private TMP_Text _tmp;

        protected override void OnEnable()
        {
            base.OnEnable();
            _tmp = GetComponent<TMP_Text>();
            if (_tmp != null)
            {
                _tmp.OnPreRenderText -= ApplyTmpCurve;
                _tmp.OnPreRenderText += ApplyTmpCurve;
                _tmp.havePropertiesChanged = true;
                _tmp.SetVerticesDirty();
            }
        }

        protected override void OnDisable()
        {
            if (_tmp != null)
                _tmp.OnPreRenderText -= ApplyTmpCurve;
            base.OnDisable();
        }

        private void ApplyTmpCurve(TMP_TextInfo textInfo)
        {
            if (!IsActive() || curveRoot == null || textInfo == null) return;

            int matCount = textInfo.materialCount;
            for (int m = 0; m < matCount; m++)
            {
                var meshInfo = textInfo.meshInfo[m];
                var verts = meshInfo.vertices;
                if (verts == null) continue;

                int count = Mathf.Min(meshInfo.vertexCount, verts.Length);
                for (int i = 0; i < count; i++)
                {
                    verts[i] = CurvedMenuGeometry.Bend(verts[i], transform, curveRoot, uiScale, curveRadius);
                }
            }
        }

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
