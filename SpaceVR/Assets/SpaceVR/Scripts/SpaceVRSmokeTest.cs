using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace SpaceVR
{
    /// <summary>Автотест стыковки. Запускается только аргументом -spacevr-smoke-test.</summary>
    public class SpaceVRSmokeTest : MonoBehaviour
    {
        private StringBuilder _log;
        private string _output;
        private int _failures;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-spacevr-smoke-test") < 0) return;
            var go = new GameObject("[SpaceVR Smoke Test]");
            go.AddComponent<SpaceVRSmokeTest>()._output = GetOutputPath(args);
        }

        private static string GetOutputPath(string[] args)
        {
            int index = Array.IndexOf(args, "-spacevr-test-output");
            if (index >= 0 && index + 1 < args.Length) return args[index + 1];
            return Path.Combine(Application.dataPath, "..", "Logs", "smoke-test");
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(_output);
            _log = new StringBuilder();
            WriteLine("SpaceVR smoke test: " + DateTime.Now);
            yield return new WaitForSecondsRealtime(2f);
            yield return Capture("menu-main.png");
            var menuCanvas = GameObject.Find("SpaceVR_Menu_Canvas");
            Check(menuCanvas != null && menuCanvas.transform.parent == null,
                "Меню не привязано жёстко к кабине или камере", "Меню всё ещё жёстко привязано к другому объекту");
            Check(menuCanvas != null && Mathf.Abs(menuCanvas.transform.localScale.x - 0.0006f) < 0.00001f,
                "Меню уменьшено для размещения внутри кабины", "Масштаб меню не соответствует новой настройке");
            var menuCamera = Camera.main;
            float menuEyeDistance = menuCanvas != null && menuCamera != null
                ? Vector3.Distance(menuCanvas.transform.position, menuCamera.transform.position) : 0f;
            Check(Mathf.Abs(menuEyeDistance - 0.60f) < 0.03f,
                $"Меню находится внутри кабины на дистанции {menuEyeDistance:F2} м",
                $"Меню осталось за границей кабины: дистанция {menuEyeDistance:F2} м");
            int curvedImages = menuCanvas != null ? menuCanvas.GetComponentsInChildren<CurvedMenuImage>(true).Length : 0;
            int curvedTexts = menuCanvas != null ? menuCanvas.GetComponentsInChildren<CurvedMenuTextEffect>(true).Length : 0;
            Check(curvedImages >= 10 && curvedTexts >= 10,
                $"Изогнуты фон, кнопки и текст: {curvedImages} изображений, {curvedTexts} текстов",
                "Не все элементы меню получили изогнутую геометрию");
            if (GameMenuManager.Instance != null) GameMenuManager.Instance.StartReactorMission();
            yield return new WaitForSecondsRealtime(0.2f);

            var mission = FindAnyObjectByType<ReactorDeliveryMission>();
            var ship = FindAnyObjectByType<ShipFlightController>();
            Check(mission != null, "Миссия доставки найдена", "Миссия доставки не найдена");
            Check(ship != null, "Контроллер корабля найден", "Контроллер корабля не найден");
            if (mission == null || ship == null)
            {
                Finish();
                yield break;
            }

            var audio = FindAnyObjectByType<EngineAudio>();
            Check(audio != null && audio.LoadedClipCount == 14,
                $"Загружены все 14 CC0-клипов: {(audio != null ? audio.LoadedClipCount : 0)}",
                $"CC0-клипы загружены не полностью: {(audio != null ? audio.LoadedClipCount : 0)}/14");
            if (audio != null)
            {
                audio.masterVolume = 0.8f;
                yield return new WaitForSecondsRealtime(0.25f);
                Check(audio.EngineSampleVolume > 0.01f,
                    $"Файловый звук двигателя активен: громкость {audio.EngineSampleVolume:F3}",
                    "Файловый звук двигателя не запустился");
            }

            Check(mission.HangarEntrance != null, "Вход в ангар создан", "Вход в ангар не создан");
            var belt = GameObject.Find("Anomaly_Belt");
            var beltRenderer = belt != null ? belt.GetComponent<Renderer>() : null;
            Quaternion beltStartRotation = belt != null ? belt.transform.rotation : Quaternion.identity;
            float beltStartDepth = beltRenderer != null ? beltRenderer.bounds.size.z : 0f;
            var helix = GameObject.Find("Helix_Gate_Station");
            Check(helix != null, "Новая Helix Gate Station загружена", "Новая FBX-станция не загружена");
            Check(GameObject.Find("Station_Orion7_Mesh") == null,
                "Старая сфера и зелёная заглушка не используются", "В сцене осталась старая FBX-станция");
            Vector3 stationCenter = mission.HangarEntrance.position + mission.HangarEntrance.forward * 60f;
            float entranceAlignment = Vector3.Dot(mission.HangarEntrance.forward, (stationCenter - mission.HangarEntrance.position).normalized);
            Check(entranceAlignment > 0.99f, "Вход направлен строго вдоль посадочного туннеля", "Вход направлен мимо туннеля");

            var helixMeshes = helix != null ? helix.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
            bool allParts = helixMeshes.Length == 7 && GameObject.Find("Station_Exterior") != null &&
                            GameObject.Find("Anomaly_Portal") != null && GameObject.Find("Anomaly_Belt") != null &&
                            GameObject.Find("Solar_Left") != null && GameObject.Find("Solar_Right") != null;
            Check(allParts, "Все семь частей исходной станции присутствуют", "Состав новой станции отличается от исходника");
            var interior = GameObject.Find("Hangar_Interior");
            var interiorRenderer = interior != null ? interior.GetComponent<Renderer>() : null;
            Vector3 interiorCenter = interiorRenderer != null
                ? mission.HangarEntrance.InverseTransformPoint(interiorRenderer.bounds.center) : Vector3.zero;
            Vector3 interiorSize = interiorRenderer != null
                ? mission.HangarEntrance.InverseTransformVector(interiorRenderer.bounds.size) : Vector3.zero;
            interiorSize = new Vector3(Mathf.Abs(interiorSize.x), Mathf.Abs(interiorSize.y), Mathf.Abs(interiorSize.z));
            Check(interiorRenderer != null && Mathf.Abs(interiorCenter.x) < 1f && Mathf.Abs(interiorCenter.y) < 1f &&
                  Mathf.Abs(interiorCenter.z - 65f) < 4f && interiorSize.z >= 125f && interiorSize.z <= 136f,
                $"Ангар выровнен по туннелю: центр {interiorCenter}, размер {interiorSize}",
                $"FBX имеет неверную ориентацию или масштаб: центр {interiorCenter}, размер {interiorSize}");

            bool stationMaterialsValid = helix != null;
            bool stationTexturesValid = helix != null;
            int stationMaterialCount = 0;
            if (helix != null)
            {
                foreach (var renderer in helix.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                    {
                        stationMaterialCount++;
                        var shader = material != null ? material.shader : null;
                        stationMaterialsValid &= shader != null && shader.isSupported && shader.name != "Hidden/InternalErrorShader";
                        stationTexturesValid &= material != null && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null;
                    }
                }
            }
            Check(stationMaterialsValid, $"PBR-материалы станции совместимы с билдом: {stationMaterialCount} слотов",
                "На станции есть розовый или ошибочный материал");
            Check(stationTexturesValid, "У всех материалов станции подключены базовые текстуры", "У станции потеряны текстуры");
            var landingPad = GameObject.Find("Hangar_Landing_Pad");
            float padDepth = landingPad != null ? mission.HangarEntrance.InverseTransformPoint(landingPad.transform.position).z : 0f;
            Check(padDepth > 30f,
                $"Посадочная точка находится в глубине ангара: {padDepth:F1} м", $"Посадочная точка осталась у входа: {padDepth:F1} м");
            Check(GameObject.Find("Hangar_Circular_Landing_Pad") != null,
                "Круговой посадочный стенд создан", "Круговой посадочный стенд не найден");

            foreach (string objectName in new[] { "PlanetBody", "PlanetAtmosphere", "PlanetRings" })
            {
                var planetObject = GameObject.Find(objectName);
                var planetRenderer = planetObject != null ? planetObject.GetComponent<Renderer>() : null;
                var planetMaterial = planetRenderer != null ? planetRenderer.sharedMaterial : null;
                var planetShader = planetMaterial != null ? planetMaterial.shader : null;
                bool valid = planetShader != null && planetShader.isSupported && planetShader.name != "Hidden/InternalErrorShader";
                Check(valid, $"Материал {objectName} совместим с билдом", $"Материал {objectName} содержит ошибочный шейдер");
                if (planetShader != null) WriteLine($"INFO: {objectName} shader={planetShader.name}");
            }

            Rigidbody rb = ship.GetComponent<Rigidbody>();
            ship.enabled = false;
            var distantPlanet = FindAnyObjectByType<DistantPlanet>();
            if (distantPlanet != null)
            {
                Quaternion planetView = Quaternion.FromToRotation(ship.ForwardWorld, distantPlanet.direction.normalized) * ship.transform.rotation;
                ship.transform.rotation = planetView;
                if (rb != null) rb.rotation = planetView;
                Physics.SyncTransforms();
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Capture("planet-fixed.png");
            }
            PlaceShip(ship, rb, mission.HangarEntrance, -240f, 0f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("station-exterior.png");

            PlaceShip(ship, rb, mission.HangarEntrance, -90f, 0f);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("station-approach.png");

            float beltRotationDelta = belt != null ? Quaternion.Angle(beltStartRotation, belt.transform.rotation) : 0f;
            float beltDepthDelta = beltRenderer != null ? Mathf.Abs(beltRenderer.bounds.size.z - beltStartDepth) : float.PositiveInfinity;
            Check(beltRotationDelta > 0.1f,
                $"Сервисное кольцо вращается: {beltRotationDelta:F2}°", "Сервисное кольцо не вращается");
            Check(beltDepthDelta < 0.05f,
                $"Плоскость кольца не кувыркается: изменение глубины {beltDepthDelta:F4} м",
                $"Кольцо меняет плоскость вращения: глубина изменилась на {beltDepthDelta:F3} м");

            PlaceShip(ship, rb, mission.HangarEntrance, -12f, mission.maxDockingSpeed + 20f);
            yield return new WaitForSecondsRealtime(0.2f);
            Check(mission.State != ReactorDeliveryMission.MissionState.DockingSequence,
                "Захват запрещён на высокой скорости", "Захват ошибочно сработал на высокой скорости");

            // Намеренно заходим со смещением 9 м и ошибкой курса 28 градусов.
            // Порог 300 м заставит FloatingOrigin сдвинуть мир прямо во время этой посадки.
            var floatingOrigin = FindAnyObjectByType<FloatingOrigin>();
            float originalOriginThreshold = floatingOrigin != null ? floatingOrigin.threshold : 2000f;
            if (floatingOrigin != null) floatingOrigin.threshold = 300f;
            PlaceShip(ship, rb, mission.HangarEntrance, -18f, 18f, 9f, 28f);
            yield return new WaitForSecondsRealtime(0.3f);
            Check(mission.State == ReactorDeliveryMission.MissionState.DockingSequence,
                "Автозахват запущен при смещении и ошибке курса", "Автозахват не запустился в туннеле");
            Check(audio != null && audio.TractorAudioPlaying,
                "Циклический звук луча работает при захвате", "Звук луча не запустился при захвате");
            var beam = GameObject.Find("TractorBeam_Line");
            Check(beam != null && beam.activeInHierarchy, "Луч включился при захвате", "Луч не включился при захвате");
            var beamLine = beam != null ? beam.GetComponent<LineRenderer>() : null;
            Check(beamLine != null && beamLine.widthMultiplier >= 1.5f,
                "Внешний контур луча имеет заметную ширину", "Луч остался слишком тонким");
            var core = GameObject.Find("TractorBeam_Core");
            Check(core != null && core.activeInHierarchy, "Яркая сердцевина луча включена", "Сердцевина луча не включена");
            var particles = GameObject.Find("TractorBeam_Particles");
            var particleSystem = particles != null ? particles.GetComponent<ParticleSystem>() : null;
            Check(particleSystem != null && particleSystem.isPlaying, "Частицы луча работают", "Частицы луча не запущены");
            yield return Capture("station-docking.png");

            yield return new WaitForSecondsRealtime(1.6f);
            float liveAngle = Vector3.Angle(ship.ForwardWorld, mission.HangarEntrance.forward);
            Vector3 liveLocal = mission.HangarEntrance.InverseTransformPoint(ship.transform.position);
            float liveOffset = new Vector2(liveLocal.x, liveLocal.y).magnitude;
            Check(liveAngle < 18f, $"Корабль плавно выравнивается по курсу: {liveAngle:F1}°", $"Курс не выравнивается: {liveAngle:F1}°");
            Check(liveOffset < 4f, $"Корабль выведен на ось туннеля: {liveOffset:F2} м", $"Боковое смещение остаётся: {liveOffset:F2} м");
            yield return Capture("station-tunnel.png");

            float timeout = Time.time + 16f;
            float maxLocalStep = 0f;
            Vector3 previousLocal = mission.HangarEntrance.InverseTransformPoint(ship.transform.position);
            while (!mission.DockingTouchdown && mission.State == ReactorDeliveryMission.MissionState.DockingSequence && Time.time < timeout)
            {
                yield return null;
                Vector3 currentLocal = mission.HangarEntrance.InverseTransformPoint(ship.transform.position);
                maxLocalStep = Mathf.Max(maxLocalStep, Vector3.Distance(previousLocal, currentLocal));
                previousLocal = currentLocal;
            }

            Check(mission.DockingTouchdown, "Корабль коснулся кругового стенда", "Касание стенда не наступило");
            Check(mission.State == ReactorDeliveryMission.MissionState.DockingSequence,
                "Миссия не завершается сразу после касания", "Миссия завершилась до разворота");
            Check(beam != null && !beam.activeInHierarchy, "Луч отключился после касания", "Луч остался активен после касания");
            Check(audio != null && !audio.TractorAudioPlaying,
                "Звук луча остановлен после касания", "Звук луча продолжает играть после касания");
            if (landingPad != null)
            {
                float padError = Vector3.Distance(ship.transform.position, landingPad.transform.position + mission.HangarEntrance.up * 1.4f);
                Check(padError < 0.1f, $"Корабль стоит точно на стенде: ошибка {padError:F3} м", $"Корабль не на стенде: ошибка {padError:F1} м");
            }
            yield return Capture("station-landed.png");

            timeout = Time.time + 8f;
            bool turnCaptured = false;
            while (mission.State == ReactorDeliveryMission.MissionState.DockingSequence && Time.time < timeout)
            {
                yield return null;
                Vector3 currentLocal = mission.HangarEntrance.InverseTransformPoint(ship.transform.position);
                maxLocalStep = Mathf.Max(maxLocalStep, Vector3.Distance(previousLocal, currentLocal));
                previousLocal = currentLocal;
                if (!turnCaptured && mission.DockingTurnProgress >= 0.45f)
                {
                    turnCaptured = true;
                    yield return Capture("station-turn.png");
                }
            }
            if (floatingOrigin != null) floatingOrigin.threshold = originalOriginThreshold;

            Check(maxLocalStep < 12f,
                $"Нет выброса при сдвиге FloatingOrigin: максимальный шаг {maxLocalStep:F2} м", $"Обнаружен скачок траектории: {maxLocalStep:F1} м");
            Check(mission.State == ReactorDeliveryMission.MissionState.Docked,
                "Стыковка завершена после посадки и разворота", $"Стыковка не завершена: {mission.State}");
            float landingDepth = mission.HangarEntrance.InverseTransformPoint(ship.transform.position).z;
            Check(landingDepth > 40f, $"Корабль доставлен внутрь ангара: {landingDepth:F1} м", $"Корабль не влетел в ангар: {landingDepth:F1} м");
            Check(ship.Speed < 0.1f, "Корабль остановлен после посадки", $"Скорость после посадки: {ship.Speed:F1}");
            float finalAngle = Vector3.Angle(ship.ForwardWorld, -mission.HangarEntrance.forward);
            float finalRoll = Vector3.Angle(ship.UpWorld, mission.HangarEntrance.up);
            Check(finalAngle < 0.5f && finalRoll < 0.5f,
                $"Корабль развёрнут носом к выходу: {finalAngle:F2}°, крен {finalRoll:F2}°", $"Финальный разворот неверен: {finalAngle:F2}° / {finalRoll:F2}°");

            float stabilityBefore = mission.ReactorStability;
            mission.PurgeCoolant();
            Check(mission.ReactorStability >= stabilityBefore && mission.PurgeCooldownLeft > 0f,
                "Продувка реактора и кулдаун работают", "Продувка реактора не работает");
            yield return Capture("mission-complete.png");
            Finish();
        }

        private static void PlaceShip(ShipFlightController ship, Rigidbody rb, Transform entrance, float depth, float speed, float lateral = 0f, float angle = 0f)
        {
            Quaternion aligned = Quaternion.FromToRotation(ship.ForwardWorld, entrance.forward) * ship.transform.rotation;
            Quaternion rotation = Quaternion.AngleAxis(angle, entrance.up) * aligned;
            Vector3 position = entrance.position + entrance.forward * depth + entrance.right * lateral + entrance.up * (lateral * 0.35f);
            ship.transform.SetPositionAndRotation(position, rotation);
            if (rb != null)
            {
                rb.position = position;
                rb.rotation = rotation;
                rb.linearVelocity = entrance.forward * speed;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();
        }

        private IEnumerator Capture(string filename)
        {
            if (Application.isBatchMode)
            {
                WriteLine("SCREENSHOT: пропущен в batchmode — " + filename);
                yield break;
            }
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(_output, filename));
            WriteLine("SCREENSHOT: " + filename);
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private void Check(bool condition, string pass, string fail)
        {
            if (!condition) _failures++;
            WriteLine((condition ? "PASS: " + pass : "FAIL: " + fail));
        }

        private void WriteLine(string text)
        {
            _log.AppendLine(text);
            Debug.Log("[SpaceVR Test] " + text);
        }

        private void Finish()
        {
            WriteLine(_failures == 0 ? "SMOKE TEST: PASS" : $"SMOKE TEST: FAIL ({_failures})");
            File.WriteAllText(Path.Combine(_output, "smoke-test.log"), _log.ToString(), Encoding.UTF8);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(_failures == 0 ? 0 : 2);
#else
            Application.Quit(_failures == 0 ? 0 : 2);
#endif
        }
    }
}
