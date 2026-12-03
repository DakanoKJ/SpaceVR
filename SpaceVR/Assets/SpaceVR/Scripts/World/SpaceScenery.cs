using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpaceVR
{
    /// <summary>
    /// Космическое окружение вдоль ломаного маршрута и по всей 360°-сфере сектора:
    /// гладкие высокополигональные планеты с CC0-текстурами, облачным слоем,
    /// Fresnel-атмосферой, кольцами и спутниками, а также объёмные 3D-туманности и пульсары.
    /// Создаётся как корневой объект сцены без родителя, чтобы корректно смещаться с FloatingOrigin.
    /// </summary>
    public class SpaceScenery : MonoBehaviour
    {
        private struct SpinningBody
        {
            public Transform transform;
            public float speed;
        }

        private struct OrbitingMoon
        {
            public Transform pivot;
            public float speed;
        }

        private readonly List<SpinningBody> _spins = new List<SpinningBody>();
        private readonly List<OrbitingMoon> _moons = new List<OrbitingMoon>();
        private readonly List<GameObject> _planetObjects = new List<GameObject>();
        private readonly List<ParticleSystem> _nebulaSystems = new List<ParticleSystem>();

        private static Mesh _smoothSphereMesh;

        public int PlanetCount { get; private set; }
        public int NebulaCount { get; private set; }
        public IReadOnlyList<GameObject> PlanetObjects => _planetObjects;
        public IReadOnlyList<ParticleSystem> NebulaSystems => _nebulaSystems;

        private static readonly Color[][] SciFiNebulaPalettes =
        {
            new[] // Неоново-лазурная (Cyan / Electric Blue)
            {
                new Color(0.06f, 0.72f, 1.00f, 0.056f),
                new Color(0.18f, 0.94f, 0.96f, 0.048f),
                new Color(0.24f, 0.48f, 1.00f, 0.060f)
            },
            new[] // Маджента / Аметист
            {
                new Color(0.72f, 0.24f, 0.98f, 0.056f),
                new Color(1.00f, 0.28f, 0.68f, 0.046f),
                new Color(0.36f, 0.46f, 1.00f, 0.054f)
            },
            new[] // Солнечное золото и бирюза
            {
                new Color(1.00f, 0.56f, 0.16f, 0.052f),
                new Color(0.18f, 0.78f, 0.98f, 0.058f),
                new Color(1.00f, 0.82f, 0.32f, 0.045f)
            },
            new[] // Изумрудно-фиолетовая (Sci-Fi Anomaly)
            {
                new Color(0.12f, 0.92f, 0.64f, 0.052f),
                new Color(0.56f, 0.28f, 0.98f, 0.062f),
                new Color(0.22f, 0.84f, 1.00f, 0.048f)
            }
        };

        /// <summary>
        /// Строит минималистичную 3D-композицию: 2 очень далёкие планеты в противоположных секторах неба,
        /// 3 лёгкие далёкие туманности и 1 далёкий пульсар.
        /// </summary>
        public void BuildAlongRoute(IReadOnlyList<Vector3> routePoints, int seed)
        {
            ClearChildren();
            if (routePoints == null || routePoints.Count < 2) return;

            var rnd = new System.Random(seed + 911);
            var matNebula = Resources.Load<Material>("SpaceVR/Materials/MAT_NebulaCloud")
                ?? Resources.Load<Material>("SpaceVR/Materials/MAT_CockpitGlow");
            var matMoon = Resources.Load<Material>("SpaceVR/Materials/MAT_Moon_Rock");
            var matClouds = Resources.Load<Material>("SpaceVR/Materials/MAT_Planet_Clouds");

            int last = routePoints.Count - 1;
            Vector3 routeMid = (routePoints[0] + routePoints[last]) * 0.5f;
            Vector3 startDir = (routePoints[1] - routePoints[0]).normalized;
            if (startDir.sqrMagnitude < 1e-4f) startDir = Vector3.forward;
            Vector3 startRight = Vector3.Cross(Vector3.up, startDir).normalized;
            if (startRight.sqrMagnitude < 1e-4f) startRight = Vector3.right;

            Vector3 finalDir = (routePoints[last] - routePoints[last - 1]).normalized;
            if (finalDir.sqrMagnitude < 1e-4f) finalDir = startDir;
            Vector3 finalRight = Vector3.Cross(Vector3.up, finalDir).normalized;
            if (finalRight.sqrMagnitude < 1e-4f) finalRight = Vector3.right;

            Vector3 orionBase = routePoints[last] + finalDir * 14500f + finalRight * 12500f;
            orionBase.y = Mathf.Min(routeMid.y, routePoints[last].y) - 5200f;

            // =========================================================================
            // 2 МАССИВНЫЕ ОЧЕНЬ ДАЛЁКИЕ ПЛАНЕТЫ В ПРОТИВОПОЛОЖНЫХ 3D-КВАДРАНТАХ
            // =========================================================================
            var panoramicSpecs = new (string name, Vector3 pos, float diameter,
                string bodyMat, string atmoMat, string ringMat, Vector3 ringTilt, bool hasClouds, int moonCount)[]
            {
                ("Planet_Hyperion_FarLeft",
                    routeMid - startRight * 16500f + Vector3.up * 7200f - startDir * 2500f,
                    5200f, "MAT_Planet_GasRinged", "MAT_PlanetAtmo_Cyan", "MAT_PlanetRing_Gold", new Vector3(-24f, 16f, 26f), false, 1),
                ("Planet_OrionPrime_FarRight",
                    orionBase,
                    6200f, "MAT_Planet_NebulaGas", "MAT_PlanetAtmo_Violet", "MAT_PlanetRing_Cyan", new Vector3(-28f, 12f, -18f), false, 1)
            };

            foreach (var p in panoramicSpecs)
            {
                Vector3 pos = p.pos;
                EnsureRouteClearance(ref pos, p.diameter * 0.75f + 9000f, routePoints);
                CreatePlanet(p.name, pos, p.diameter, p.bodyMat, p.atmoMat, p.ringMat, p.ringTilt, p.hasClouds, p.moonCount, matClouds, matMoon, rnd);
            }

            // =========================================================================
            // 3 ЛЁГКИЕ ДАЛЁКИЕ 3D-ТУМАННОСТИ
            // =========================================================================
            var nebulaPlacements = new (int leg, float tAlong, float rollDeg, float radialDist, float radius, int paletteIdx)[]
            {
                (0, 0.45f,  145f, 3800f, 1300f, 0),
                (1, 0.55f,  -42f, 4400f, 1400f, 1),
                (3, 0.60f,  112f, 5200f, 1500f, 3)
            };

            for (int i = 0; i < nebulaPlacements.Length; i++)
            {
                var np = nebulaPlacements[i];
                Vector3 pos = SamplePolarOffsetOnLeg(routePoints, np.leg, np.tAlong, np.rollDeg, np.radialDist);
                CreateNebula($"Nebula_Cluster_{i + 1:00}", pos, np.radius, SciFiNebulaPalettes[np.paletteIdx % SciFiNebulaPalettes.Length], matNebula, rnd);
            }

            // =========================================================================
            // 1 ДАЛЁКИЙ ПУЛЬСАР
            // =========================================================================
            CreatePulsar("Pulsar_Alpha", SamplePolarOffsetOnLeg(routePoints, 1, 0.45f, 128f, 9500f), new Color(0.24f, 0.88f, 1.00f, 0.35f), matNebula);
        }

        private static Vector3 SamplePolarOffsetOnLeg(IReadOnlyList<Vector3> routePoints, int leg, float tAlong, float rollDeg, float radialDist)
        {
            int segIdx = Mathf.Clamp(leg, 0, routePoints.Count - 2);
            Vector3 a = routePoints[segIdx];
            Vector3 b = routePoints[segIdx + 1];
            Vector3 segDir = (b - a).normalized;
            if (segDir.sqrMagnitude < 1e-4f) segDir = Vector3.forward;

            Vector3 sideDir = Vector3.Cross(Vector3.up, segDir).normalized;
            if (sideDir.sqrMagnitude < 1e-4f) sideDir = Vector3.right;
            Vector3 upDir = Vector3.Cross(segDir, sideDir).normalized;

            float rad = rollDeg * Mathf.Deg2Rad;
            Vector3 radialDir = sideDir * Mathf.Cos(rad) + upDir * Mathf.Sin(rad);
            return Vector3.Lerp(a, b, tAlong) + radialDir * radialDist;
        }

        private static void EnsureRouteClearance(ref Vector3 pos, float minClearance, IReadOnlyList<Vector3> routePoints)
        {
            float minSq = minClearance * minClearance;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < routePoints.Count - 1; i++)
                {
                    Vector3 a = routePoints[i];
                    Vector3 b = routePoints[i + 1];
                    Vector3 ab = b - a;
                    float lenSq = ab.sqrMagnitude;
                    Vector3 closest = lenSq > 1e-4f
                        ? a + ab * Mathf.Clamp01(Vector3.Dot(pos - a, ab) / lenSq)
                        : a;

                    Vector3 delta = pos - closest;
                    float distSq = delta.sqrMagnitude;
                    if (distSq < minSq)
                    {
                        Vector3 pushDir = distSq > 1e-4f ? delta.normalized : Vector3.up;
                        pos = closest + pushDir * minClearance;
                    }
                }
            }
        }

        private void ClearChildren()
        {
            _spins.Clear();
            _moons.Clear();
            _planetObjects.Clear();
            _nebulaSystems.Clear();
            PlanetCount = 0;
            NebulaCount = 0;

            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private void CreatePlanet(
            string planetName,
            Vector3 worldPos,
            float diameter,
            string bodyMatName,
            string atmoMatName,
            string ringMatName,
            Vector3 ringTilt,
            bool hasClouds,
            int moonCount,
            Material cloudMat,
            Material moonMat,
            System.Random rnd)
        {
            var sphereMesh = GetSmoothSphereMesh();

            var root = new GameObject(planetName);
            root.transform.SetParent(transform, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(
                Mathf.Lerp(-14f, 14f, (float)rnd.NextDouble()),
                Mathf.Lerp(0f, 360f, (float)rnd.NextDouble()),
                Mathf.Lerp(-12f, 12f, (float)rnd.NextDouble()));

            var body = CreateSphereChild(root.transform, "Body", sphereMesh, diameter, $"SpaceVR/Materials/{bodyMatName}", null);
            float bodySpin = Mathf.Lerp(0.35f, 0.85f, (float)rnd.NextDouble());
            _spins.Add(new SpinningBody { transform = body.transform, speed = bodySpin });

            if (hasClouds && cloudMat != null)
            {
                var clouds = CreateSphereChild(root.transform, "Clouds", sphereMesh, diameter * 1.016f, null, cloudMat);
                _spins.Add(new SpinningBody { transform = clouds.transform, speed = bodySpin * 1.55f });
            }

            if (!string.IsNullOrEmpty(atmoMatName))
            {
                CreateSphereChild(root.transform, "Atmosphere", sphereMesh, diameter * 1.055f, $"SpaceVR/Materials/{atmoMatName}", null);
            }

            if (!string.IsNullOrEmpty(ringMatName))
            {
                var ringGo = new GameObject("Rings", typeof(MeshFilter), typeof(MeshRenderer));
                ringGo.transform.SetParent(root.transform, false);
                ringGo.transform.localRotation = Quaternion.Euler(ringTilt);
                ringGo.GetComponent<MeshFilter>().sharedMesh = BuildRingMesh(diameter * 0.66f, diameter * 1.24f, 96);
                var ringMr = ringGo.GetComponent<MeshRenderer>();
                ringMr.shadowCastingMode = ShadowCastingMode.Off;
                ringMr.receiveShadows = false;
                var matRing = Resources.Load<Material>($"SpaceVR/Materials/{ringMatName}");
                if (matRing != null) ringMr.sharedMaterial = matRing;
            }

            for (int m = 0; m < moonCount; m++)
            {
                var pivot = new GameObject($"MoonPivot_{m + 1}");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localRotation = Quaternion.Euler(
                    Mathf.Lerp(-18f, 18f, (float)rnd.NextDouble()),
                    Mathf.Lerp(0f, 360f, (float)rnd.NextDouble()),
                    Mathf.Lerp(-14f, 14f, (float)rnd.NextDouble()));

                float orbitDist = diameter * (0.95f + m * 0.42f);
                float moonDiam = diameter * (0.12f - m * 0.03f);
                var moon = CreateSphereChild(pivot.transform, $"Moon_{m + 1}", sphereMesh, moonDiam, null, moonMat);
                moon.transform.localPosition = new Vector3(orbitDist, 0f, 0f);

                _moons.Add(new OrbitingMoon { pivot = pivot.transform, speed = (m == 0 ? 1.8f : -1.1f) });
            }

            _planetObjects.Add(root);
            PlanetCount = _planetObjects.Count;
        }

        private static GameObject CreateSphereChild(
            Transform parent,
            string childName,
            Mesh sphereMesh,
            float diameter,
            string matResourcePath,
            Material explicitMat)
        {
            var go = new GameObject(childName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<MeshFilter>().sharedMesh = sphereMesh;

            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mat = explicitMat != null ? explicitMat : Resources.Load<Material>(matResourcePath);
            if (mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private void CreateNebula(string nebulaName, Vector3 worldPos, float radius, Color[] palette, Material matNebula, System.Random rnd)
        {
            var go = new GameObject(nebulaName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;

            // Слой 1: объёмные газовые облака
            var cloudGo = new GameObject("GasClouds");
            cloudGo.transform.SetParent(go.transform, false);
            var ps = ConfigureStaticParticleSystem(cloudGo, matNebula, 64);
            var arr = new ParticleSystem.Particle[56];
            for (int i = 0; i < arr.Length; i++)
            {
                Vector3 offset = new Vector3(
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.9f,
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.48f,
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.9f);
                Color col = palette[i % palette.Length];
                col.a *= Mathf.Lerp(0.80f, 1.35f, (float)rnd.NextDouble());
                arr[i] = new ParticleSystem.Particle
                {
                    position = offset,
                    velocity = Vector3.zero,
                    startSize = Mathf.Lerp(radius * 0.42f, radius * 0.84f, (float)rnd.NextDouble()),
                    startColor = col,
                    startLifetime = 999999f,
                    remainingLifetime = 999999f,
                    rotation = (float)rnd.NextDouble() * 360f
                };
            }
            ps.SetParticles(arr, arr.Length);
            ps.Play();

            // Слой 2: яркие молодые звёзды внутри ядра туманности
            var starGo = new GameObject("StarCore");
            starGo.transform.SetParent(go.transform, false);
            var starPs = ConfigureStaticParticleSystem(starGo, matNebula, 48);
            var stars = new ParticleSystem.Particle[36];
            for (int i = 0; i < stars.Length; i++)
            {
                Vector3 offset = new Vector3(
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.58f,
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.32f,
                    (float)(rnd.NextDouble() * 2.0 - 1.0) * radius * 0.58f);
                Color baseCol = palette[i % palette.Length];
                Color starCol = Color.Lerp(baseCol, Color.white, 0.74f);
                starCol.a = Mathf.Lerp(0.60f, 0.98f, (float)rnd.NextDouble());
                stars[i] = new ParticleSystem.Particle
                {
                    position = offset,
                    velocity = Vector3.zero,
                    startSize = Mathf.Lerp(22f, 60f, (float)rnd.NextDouble()),
                    startColor = starCol,
                    startLifetime = 999999f,
                    remainingLifetime = 999999f
                };
            }
            starPs.SetParticles(stars, stars.Length);
            starPs.Play();

            _nebulaSystems.Add(ps);
            NebulaCount = _nebulaSystems.Count;
        }

        private void CreatePulsar(string pulsarName, Vector3 worldPos, Color jetColor, Material matNebula)
        {
            var go = new GameObject(pulsarName);
            go.transform.SetParent(transform, false);
            go.transform.position = worldPos;
            go.transform.rotation = Quaternion.Euler(28f, 40f, -18f);

            var ps = ConfigureStaticParticleSystem(go, matNebula, 32);
            var parts = new ParticleSystem.Particle[24];
            parts[0] = new ParticleSystem.Particle
            {
                position = Vector3.zero,
                startSize = 320f,
                startColor = new Color(0.94f, 0.98f, 1f, 0.94f),
                startLifetime = 999999f,
                remainingLifetime = 999999f
            };
            for (int i = 1; i < parts.Length; i++)
            {
                float dir = (i % 2 == 0) ? 1f : -1f;
                float step = (i / 2) / 11f;
                Color c = jetColor;
                c.a *= (1f - step * 0.72f);
                parts[i] = new ParticleSystem.Particle
                {
                    position = Vector3.up * (dir * (75f + step * 840f)),
                    startSize = Mathf.Lerp(125f, 38f, step),
                    startColor = c,
                    startLifetime = 999999f,
                    remainingLifetime = 999999f
                };
            }
            ps.SetParticles(parts, parts.Length);
            ps.Play();
            _spins.Add(new SpinningBody { transform = go.transform, speed = 8f });
        }

        private static ParticleSystem ConfigureStaticParticleSystem(GameObject go, Material mat, int maxParticles)
        {
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = maxParticles;
            main.startLifetime = 999999f;

            var em = ps.emission;
            em.enabled = false;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.maxParticleSize = 1.5f;
            psr.minParticleSize = 0.002f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (mat != null) psr.sharedMaterial = mat;
            return ps;
        }

        private static Mesh GetSmoothSphereMesh()
        {
            if (_smoothSphereMesh == null)
                _smoothSphereMesh = BuildUVSphereMesh(56, 32);
            return _smoothSphereMesh;
        }

        private static Mesh BuildUVSphereMesh(int lonSegments, int latSegments)
        {
            var mesh = new Mesh { name = "SmoothPlanetSphere" };
            int vCount = (lonSegments + 1) * (latSegments + 1);
            var verts = new Vector3[vCount];
            var normals = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[lonSegments * latSegments * 6];

            int vi = 0;
            for (int y = 0; y <= latSegments; y++)
            {
                float v = (float)y / latSegments;
                float theta = (v - 0.5f) * Mathf.PI; // -pi/2 .. +pi/2
                float cosT = Mathf.Cos(theta);
                float sinT = Mathf.Sin(theta);

                for (int x = 0; x <= lonSegments; x++)
                {
                    float u = (float)x / lonSegments;
                    float phi = u * Mathf.PI * 2f;
                    // Нормаль и вершина сферы диаметра 1.0 (радиус 0.5)
                    Vector3 n = new Vector3(-cosT * Mathf.Cos(phi), sinT, -cosT * Mathf.Sin(phi));
                    normals[vi] = n;
                    verts[vi] = n * 0.5f;
                    uvs[vi] = new Vector2(u, v);
                    vi++;
                }
            }

            int ti = 0;
            int row = lonSegments + 1;
            for (int y = 0; y < latSegments; y++)
            {
                for (int x = 0; x < lonSegments; x++)
                {
                    int i0 = y * row + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + row;
                    int i3 = i2 + 1;

                    tris[ti++] = i0;
                    tris[ti++] = i2;
                    tris[ti++] = i1;

                    tris[ti++] = i1;
                    tris[ti++] = i2;
                    tris[ti++] = i3;
                }
            }

            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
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

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < _spins.Count; i++)
            {
                if (_spins[i].transform != null)
                    _spins[i].transform.Rotate(Vector3.up, _spins[i].speed * dt, Space.Self);
            }
            for (int i = 0; i < _moons.Count; i++)
            {
                if (_moons[i].pivot != null)
                    _moons[i].pivot.Rotate(Vector3.up, _moons[i].speed * dt, Space.Self);
            }
        }
    }
}
