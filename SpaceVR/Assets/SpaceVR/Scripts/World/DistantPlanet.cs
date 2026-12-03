using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Далёкая окольцованная экзопланета на фоне космоса.
    /// Следует за камерой с минимальным параллаксом, чтобы оставаться на горизонте при любых перелётах и сдвигах FloatingOrigin.
    /// </summary>
    public class DistantPlanet : MonoBehaviour
    {
        public Vector3 direction = new Vector3(0.62f, 0.32f, 0.71f);
        public float distance = 3200f;
        public float diameter = 1350f;
        public float spinSpeed = 0.35f;

        private Transform _planetBody;
        private Transform _cam;
        private Vector3 _dirNorm;

        private void Start()
        {
            _dirNorm = direction.normalized;
            var cam = Camera.main;
            if (cam != null)
            {
                _cam = cam.transform;
                if (cam.farClipPlane < 8000f) cam.farClipPlane = 8000f;
            }

            BuildPlanet();
        }

        private void BuildPlanet()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            // URP/Unlit может не попасть в билд при создании материала только через Shader.Find.
            // Particles/Unlit уже используется лучом станции и поддерживает прозрачность в собранной игре.
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");

            // 1. Тело планеты
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "PlanetBody";
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * diameter;
            _planetBody = sphere.transform;

            var texPlanet = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Planet_Albedo");
            var bodyShader = lit != null ? lit : unlit;
            if (bodyShader != null)
            {
                var mat = new Material(bodyShader);
                if (texPlanet != null)
                {
                    mat.mainTexture = texPlanet;
                    mat.SetTexture("_BaseMap", texPlanet);
                }
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", 0.12f);
                sphere.GetComponent<Renderer>().sharedMaterial = mat;
                sphere.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sphere.GetComponent<Renderer>().receiveShadows = false;
            }

            // 2. Тонкий атмосферный ореол
            var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            atmo.name = "PlanetAtmosphere";
            Destroy(atmo.GetComponent<Collider>());
            atmo.transform.SetParent(transform, false);
            atmo.transform.localScale = Vector3.one * (diameter * 1.032f);
            if (unlit != null)
            {
                var matAtmo = new Material(unlit);
                var ac = new Color(0.28f, 0.72f, 1.0f, 0.14f);
                matAtmo.color = ac;
                matAtmo.SetColor("_BaseColor", ac);
                matAtmo.SetFloat("_Surface", 1f);
                matAtmo.SetFloat("_Blend", 2f); // Additive
                matAtmo.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                matAtmo.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                matAtmo.SetInt("_ZWrite", 0);
                matAtmo.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Front); // Внутренний край атмосферы для эффекта ореола
                matAtmo.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                matAtmo.renderQueue = 2990;
                atmo.GetComponent<Renderer>().sharedMaterial = matAtmo;
                atmo.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 3. Кольца планеты
            var ringGo = new GameObject("PlanetRings", typeof(MeshFilter), typeof(MeshRenderer));
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localRotation = Quaternion.Euler(-22f, 18f, 28f);
            ringGo.GetComponent<MeshFilter>().sharedMesh = BuildRingMesh(diameter * 0.68f, diameter * 1.18f, 96);

            var texRings = Resources.Load<Texture2D>("SpaceVR/Textures/TEX_Planet_Rings");
            if (unlit != null)
            {
                var matRing = new Material(unlit);
                if (texRings != null)
                {
                    matRing.mainTexture = texRings;
                    matRing.SetTexture("_BaseMap", texRings);
                }
                matRing.SetColor("_BaseColor", new Color(0.95f, 0.92f, 0.88f, 0.78f));
                matRing.SetFloat("_Surface", 1f);
                matRing.SetFloat("_Blend", 0f);
                matRing.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                matRing.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                matRing.SetInt("_ZWrite", 0);
                matRing.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                matRing.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                matRing.renderQueue = 2995;
                ringGo.GetComponent<MeshRenderer>().sharedMaterial = matRing;
                ringGo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static Mesh BuildRingMesh(float innerR, float outerR, int segs)
        {
            var mesh = new Mesh { name = "PlanetRingMesh" };
            int vCount = (segs + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float t = (float)i / segs;
                float a = t * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                int idx = i * 2;
                verts[idx] = new Vector3(c * innerR, 0f, s * innerR);
                verts[idx + 1] = new Vector3(c * outerR, 0f, s * outerR);
                uvs[idx] = new Vector2(0f, t);
                uvs[idx + 1] = new Vector2(1f, t);

                if (i < segs)
                {
                    int ti = i * 6;
                    tris[ti] = idx; tris[ti + 1] = idx + 1; tris[ti + 2] = idx + 2;
                    tris[ti + 3] = idx + 2; tris[ti + 4] = idx + 1; tris[ti + 5] = idx + 3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (_cam == null && Camera.main != null)
            {
                _cam = Camera.main.transform;
                if (Camera.main.farClipPlane < 8000f) Camera.main.farClipPlane = 8000f;
            }

            if (_cam != null)
            {
                transform.position = _cam.position + _dirNorm * distance;
            }

            if (_planetBody != null)
            {
                _planetBody.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
            }
        }
    }
}
