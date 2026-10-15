// SpaceVR — кубическая развёртка (box UV) для модели корабля при импорте.
// Модели из Blender сделаны без развёртки, а текстурам потёртого металла нужны UV.
// Каждая грань проецируется на плоскость ближайшей оси; масштаб — в метрах (1 UV = 1 м),
// одинаковый для всех деталей, поэтому царапины и швы везде одного размера.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace SpaceVR.EditorTools
{
    public class SpaceVRBoxUV : AssetPostprocessor
    {
        const string ShipFolder = "Assets/SpaceVR/Models/Ship";

        // Версия обработки: при изменении Unity переимпортирует модель
        public override uint GetVersion() => 4;

        // Меши должны быть доступны для записи, иначе Unity не даст их изменить при импорте
        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(ShipFolder)) return;
            var mi = (ModelImporter)assetImporter;
            if (!mi.isReadable) mi.isReadable = true;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.Replace('\\', '/').StartsWith(ShipFolder)) return;
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name.EndsWith("_COL")) continue;
                if (mf.name.StartsWith("GAUGE_Face")) continue;   // у шкал своя развёртка из Blender
                if (Apply(mf.sharedMesh, root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix)) n++;
            }
            Debug.Log($"[SpaceVR] Кубическая развёртка: {n} мешей в {assetPath}");
        }

        static bool Apply(Mesh mesh, Matrix4x4 m)   // m: меш → пространство модели (Y — вверх, метры)
        {
            var v = mesh.vertices;
            var nrm = mesh.normals;
            if (v.Length == 0) return false;
            bool hasN = nrm != null && nrm.Length == v.Length;
            var uv2 = new List<Vector2>(); mesh.GetUVs(1, uv2);
            var col = mesh.colors;

            var nv = new List<Vector3>(v.Length);
            var nn = new List<Vector3>(v.Length);
            var nuv = new List<Vector2>(v.Length);
            var nuv2 = new List<Vector2>();
            var ncol = new List<Color>();
            var map = new Dictionary<long, int>();
            var subs = new List<int[]>();

            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tri = mesh.GetTriangles(s);
                var outTri = new int[tri.Length];
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(v[tri[i]]);
                    var b = m.MultiplyPoint3x4(v[tri[i + 1]]);
                    var c = m.MultiplyPoint3x4(v[tri[i + 2]]);
                    var fn = Vector3.Cross(b - a, c - a);
                    var an = new Vector3(Mathf.Abs(fn.x), Mathf.Abs(fn.y), Mathf.Abs(fn.z));
                    int axis = an.x >= an.y && an.x >= an.z ? 0 : an.y >= an.z ? 1 : 2;
                    int sign = fn[axis] >= 0 ? 1 : 0;
                    int code = axis * 2 + sign;
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tri[i + k];
                        long key = ((long)vi << 3) | (long)code;
                        if (!map.TryGetValue(key, out int ni))
                        {
                            ni = nv.Count;
                            map[key] = ni;
                            nv.Add(v[vi]);
                            if (hasN) nn.Add(nrm[vi]);
                            if (uv2.Count == v.Length) nuv2.Add(uv2[vi]);
                            if (col != null && col.Length == v.Length) ncol.Add(col[vi]);
                            var p = m.MultiplyPoint3x4(v[vi]);
                            // «верх» текстуры — вертикаль модели, чтобы потёки грязи шли сверху вниз
                            Vector2 uv;
                            switch (axis)
                            {
                                case 0: uv = new Vector2(sign == 1 ? -p.z : p.z, p.y); break;
                                case 1: uv = new Vector2(p.x, sign == 1 ? p.z : -p.z); break;
                                default: uv = new Vector2(sign == 1 ? p.x : -p.x, p.y); break;
                            }
                            nuv.Add(uv);
                        }
                        outTri[i + k] = ni;
                    }
                }
                subs.Add(outTri);
            }

            mesh.Clear();
            if (nv.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(nv);
            if (hasN) mesh.SetNormals(nn);
            mesh.SetUVs(0, nuv);
            if (nuv2.Count == nv.Count) mesh.SetUVs(1, nuv2);
            if (ncol.Count == nv.Count) mesh.SetColors(ncol);
            mesh.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s, false);
            mesh.RecalculateBounds();
            if (!hasN) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return true;
        }
    }
}
