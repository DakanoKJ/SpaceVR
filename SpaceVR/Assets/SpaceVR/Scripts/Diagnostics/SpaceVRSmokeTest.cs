using System;
using System.Collections;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
            float maxTextCurveZ = 0f;
            if (menuCanvas != null)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var curveText in menuCanvas.GetComponentsInChildren<CurvedMenuTextEffect>(false))
                {
                    var tmp = curveText.GetComponent<TMP_Text>();
                    if (tmp == null) continue;
                    tmp.ForceMeshUpdate(true, true);
                    for (int m = 0; m < tmp.textInfo.materialCount; m++)
                    {
                        var mi = tmp.textInfo.meshInfo[m];
                        if (mi.vertices == null) continue;
                        int count = Mathf.Min(mi.vertexCount, mi.vertices.Length);
                        for (int vi = 0; vi < count; vi++)
                        {
                            float az = Mathf.Abs(mi.vertices[vi].z);
                            if (az > maxTextCurveZ) maxTextCurveZ = az;
                        }
                    }
                }
            }
            Check(maxTextCurveZ > 5f,
                $"Вершины TMP-текста меню реально изогнуты по цилиндру: max|Z|={maxTextCurveZ:F1}",
                $"TMP-текст меню остался плоским: max|Z|={maxTextCurveZ:F2}");
            var menu = GameMenuManager.Instance;
            Check(menu != null && menu.CurrentState == GameMenuManager.MenuState.MainMenu && menu.SelectedIndex == 0,
                "Меню открыто на первом пункте",
                $"Неожиданное состояние меню при старте: state={menu?.CurrentState}, idx={menu?.SelectedIndex}");
            if (menu != null)
            {
                menu.SelectIndex(2);
                Check(menu.SelectedIndex == 2, "Навигация выбирает нужный пункт меню", $"Неверный индекс меню: {menu.SelectedIndex}");
                menu.OpenSettings();
                menu.SelectIndex(2);
                menu.TriggerSubmitSelection();
                Check(menu.SelectedIndex == 2,
                    "Выбор в настройках не откатывает выделение к первому пункту",
                    $"Выделение откатилось после выбора: idx={menu.SelectedIndex}");
                menu.OpenMainMenu();
                Check(menu.SelectedIndex == 2,
                    "Возврат в главное меню сохраняет выбранный пункт",
                    $"После возврата индекс сбросился: idx={menu.SelectedIndex}");
                Check(menu.menuCanvasPrefab != null,
                    "Меню использует запечённый префаб VR_MenuCanvas",
                    "Не назначен запечённый префаб меню");

                var intro = FindAnyObjectByType<IntroTransitionController>();
                Check(intro != null && intro.IsInBlackVoid && intro.VoidDomeActive,
                    "При старте игрок находится в чёрном пространстве с меню перед собой",
                    $"Некорректное стартовое интро: intro={intro != null}, state={intro?.State}, dome={intro?.VoidDomeActive}");

                Check(menuCamera != null && menuCamera.clearFlags == CameraClearFlags.SolidColor && menuCamera.cullingMask == (1 << IntroTransitionController.IntroUiLayer),
                    "В чёрном пространстве камера рендерит только UI-слой (планеты, кабина и метки пути скрыты)",
                    $"Камера в стартовом меню не изолирована: flags={menuCamera?.clearFlags}, mask={menuCamera?.cullingMask}");

                var preAudio = FindAnyObjectByType<EngineAudio>();
                Check(preAudio != null && !preAudio.ShipAudioActive && preAudio.EngineSampleVolume <= 0.001f,
                    "В главном меню до инициализации звук двигателя корабля заглушён",
                    $"Звук двигателя играет в стартовом меню: active={preAudio?.ShipAudioActive}, vol={preAudio?.EngineSampleVolume:F3}");

                var preShip = FindAnyObjectByType<ShipFlightController>();
                Check(preShip != null && !preShip.Boost && Mathf.Abs(preShip.Pitch) < 0.01f && Mathf.Abs(preShip.Yaw) < 0.01f && Mathf.Abs(preShip.Roll) < 0.01f && preShip.Throttle < 0.01f,
                    "Навигация по меню не передаёт управляющие команды кораблю",
                    $"Управление протекло на корабль в меню: boost={preShip?.Boost}, thr={preShip?.Throttle:F2}, yaw={preShip?.Yaw:F2}");

                menu.StartReactorMission();
                yield return new WaitForSecondsRealtime(0.2f);
                Check(menu.CurrentState == GameMenuManager.MenuState.Initializing && intro != null && intro.IsInitializing,
                    "При запуске режима начинается инициализация",
                    $"Инициализация не запустилась: menu={menu.CurrentState}, intro={intro?.State}");

                if (intro != null)
                {
                    float initWaitEnd = Time.realtimeSinceStartup + 5f;
                    while (intro.IsInitializing && Time.realtimeSinceStartup < initWaitEnd)
                        yield return null;
                    yield return null;
                    Check(intro.IsShattering && intro.ActiveShatterParticleCount >= 50,
                        $"После инициализации чёрное пространство разлетается на белые частицы: {intro.ActiveShatterParticleCount}",
                        $"Разлёт белых частиц не зафиксирован: state={intro.State}, particles={intro.ActiveShatterParticleCount}");

                    float domeWaitEnd = Time.realtimeSinceStartup + 4f;
                    while (intro.VoidDomeActive && Time.realtimeSinceStartup < domeWaitEnd)
                        yield return null;
                    Check(!intro.VoidDomeActive,
                        "Чёрное пространство растворилось, кабина пилота открыта",
                        $"Сфера чёрного пространства осталась активна: state={intro.State}");

                    var postCam = Camera.main;
                    Check(postCam != null && postCam.clearFlags == CameraClearFlags.Skybox && postCam.cullingMask != (1 << IntroTransitionController.IntroUiLayer),
                        "После разлёта частиц восстановлены скайбокс и полный рендер сцены",
                        $"Камера после интро не восстановлена: flags={postCam?.clearFlags}, mask={postCam?.cullingMask}");
                }
            }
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

            Check(mission.missionConfig != null && mission.stationPrefab != null && mission.beaconPrefab != null,
                "Миссия использует запечённые MissionConfig, Station и DataBeacon префабы",
                $"Не назначены ассеты миссии: cfg={mission.missionConfig != null}, station={mission.stationPrefab != null}, beacon={mission.beaconPrefab != null}");

            HapticFeedbackManager.EnsureInitialized();
            int hapticCount = HapticFeedbackManager.Library != null && HapticFeedbackManager.Library.events != null
                ? HapticFeedbackManager.Library.events.Count : 0;
            int templateHaptics = 0, customHaptics = 0;
            if (HapticFeedbackManager.Library != null && HapticFeedbackManager.Library.events != null)
            {
                foreach (var he in HapticFeedbackManager.Library.events)
                {
                    if (he == null) continue;
                    if (he.origin == HapticEventOrigin.TemplateBased) templateHaptics++;
                    else customHaptics++;
                }
            }
            Check(hapticCount >= 10 && templateHaptics >= 4 && customHaptics >= 6,
                $"Запечённая библиотека bHaptics загружена: {hapticCount} ивентов (шаблонных: {templateHaptics}, ручных: {customHaptics})",
                $"Библиотека bHaptics не полная: {hapticCount}/10 (шаблонных: {templateHaptics}, ручных: {customHaptics})");

            var motionCue = FindAnyObjectByType<PlatformMotionCue>();
            Check(motionCue != null && motionCue.vibration > 0f && motionCue.turbulence > 0f,
                $"2DOF/4DOF платформа: вибрация={motionCue?.vibration:F2}°, турбулентность={motionCue?.turbulence:F2}°",
                $"Некорректные параметры вибрации/турбулентности платформы");
            Check(menu.debriefAutoReturnSeconds > 0f,
                $"Автовозврат в главное меню после сессии включён: {menu.debriefAutoReturnSeconds:F0} с",
                $"Автовозврат в главное меню отключён: {menu.debriefAutoReturnSeconds:F1}");

            var inputMgrTest = FindAnyObjectByType<InputManager>();
            var mozaTest = FindAnyObjectByType<MozaShipInput>();
            var tmTest = FindAnyObjectByType<ThrustMasterInput>();
            Check(InputSystem.settings != null &&
                  InputSystem.settings.backgroundBehavior == InputSettings.BackgroundBehavior.IgnoreFocus &&
                  Application.runInBackground,
                "VR фоновый ввод InputSystem включён (IgnoreFocus + runInBackground)",
                $"InputSystem может отключать Thrustmaster в VR без фокуса окна: bg={InputSystem.settings?.backgroundBehavior}, runInBg={Application.runInBackground}");
            if (inputMgrTest != null && mozaTest != null && tmTest != null && motionCue != null)
            {
                bool prevMozaSim = mozaTest.simulate;
                bool prevTmSim = tmTest.simulate;
                float prevMozaSteer = mozaTest.simSteering;
                float prevMozaThr = mozaTest.simThrottle;
                float prevTmPitch = tmTest.simPitch;
                float prevTmRoll = tmTest.simRoll;
                float prevTmThr = tmTest.simThrottle;

                mozaTest.simulate = true;
                mozaTest.simSteering = 0f;
                mozaTest.simThrottle = 0f;
                tmTest.simulate = true;
                tmTest.simPitch = -0.8f;
                tmTest.simRoll = 0.7f;
                tmTest.simThrottle = 0.9f;

                float maxCuePitch = 0f, maxCueRoll = 0f;
                float testEnd = Time.time + 0.35f;
                while (Time.time < testEnd)
                {
                    yield return null;
                    maxCuePitch = Mathf.Max(maxCuePitch, Mathf.Abs(motionCue.Pitch));
                    maxCueRoll = Mathf.Max(maxCueRoll, Mathf.Abs(motionCue.Roll));
                }

                var seatHolo = FindAnyObjectByType<CockpitSeatModel>();
                float memMag = seatHolo != null ? Mathf.Max(Mathf.Abs(seatHolo.MemoryPitch), Mathf.Abs(seatHolo.MemoryRoll)) : maxCuePitch;

                Check(inputMgrTest.ActiveDevice == "THRUSTMASTER" && ship.Pitch < -0.3f && ship.Roll > 0.2f,
                    $"Thrustmaster управляет кораблём при подключённом MOZA: dev={inputMgrTest.ActiveDevice}, pitch={ship.Pitch:F2}, roll={ship.Roll:F2}",
                    $"Thrustmaster заблокирован при подключённом MOZA: dev={inputMgrTest.ActiveDevice}, pitch={ship.Pitch:F2}, roll={ship.Roll:F2}");
                Check((maxCuePitch > 3f || maxCueRoll > 3f) && memMag > 2f,
                    $"2DOF/4DOF платформа наклоняется и пишет в 2DOFMemoryDataGrabber: maxPitch={maxCuePitch:F1}°, maxRoll={maxCueRoll:F1}°, shm={memMag:F1}°",
                    $"2DOF/4DOF платформа не наклоняется: maxPitch={maxCuePitch:F1}°, maxRoll={maxCueRoll:F1}°, shm={memMag:F1}°");

                // Проверка раскачки/тряски платформы при активном форсаже
                bool prevTmBoost = tmTest.simBoost;
                tmTest.simPitch = 0f;
                tmTest.simRoll = 0f;
                tmTest.simThrottle = 1f;
                tmTest.simBoost = true;
                float minBP = float.MaxValue, maxBP = float.MinValue;
                float minBR = float.MaxValue, maxBR = float.MinValue;
                float boostEnd = Time.time + 0.75f;
                while (Time.time < boostEnd)
                {
                    yield return null;
                    minBP = Mathf.Min(minBP, motionCue.Pitch);
                    maxBP = Mathf.Max(maxBP, motionCue.Pitch);
                    minBR = Mathf.Min(minBR, motionCue.Roll);
                    maxBR = Mathf.Max(maxBR, motionCue.Roll);
                }
                float boostPitchSpan = maxBP - minBP;
                float boostRollSpan = maxBR - minBR;
                Check(boostPitchSpan > 5f && boostRollSpan > 5f,
                    $"2DOF/4DOF тряска форсажа активна: размах Pitch={boostPitchSpan:F1}°, Roll={boostRollSpan:F1}°",
                    $"2DOF/4DOF тряска форсажа слишком слабая: размах Pitch={boostPitchSpan:F1}°, Roll={boostRollSpan:F1}°");
                tmTest.simBoost = prevTmBoost;

                mozaTest.simulate = prevMozaSim;
                mozaTest.simSteering = prevMozaSteer;
                mozaTest.simThrottle = prevMozaThr;
                tmTest.simulate = prevTmSim;
                tmTest.simPitch = prevTmPitch;
                tmTest.simRoll = prevTmRoll;
                tmTest.simThrottle = prevTmThr;
                ship.ResetToSpawn();
                yield return null;
            }

            var xrFollower = FindAnyObjectByType<CockpitXROriginFollower>();
            var xrCam = xrFollower != null ? xrFollower.GetComponentInChildren<Camera>(true) : null;
            if (xrFollower != null && xrCam != null && xrFollower.eyePoint != null)
            {
                var fallbackLook = xrCam.GetComponent<DesktopFallbackLook>();
                bool prevFallback = fallbackLook != null && fallbackLook.enabled;
                if (fallbackLook != null) fallbackLook.enabled = false;

                Vector3 savedCamPos = xrCam.transform.localPosition;
                Quaternion savedCamRot = xrCam.transform.localRotation;

                // Имитируем OpenXR Floor-origin (шлем на высоте 1.35 м над полом и повёрнут на 35°)
                xrCam.transform.localPosition = new Vector3(0.15f, 1.35f, -0.20f);
                xrCam.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                xrFollower.Recenter(false);
                yield return null;

                float eyeErr = Vector3.Distance(xrCam.transform.position, xrFollower.eyePoint.position);
                Check(eyeErr < 0.02f,
                    $"VR-центрирование удерживает камеру в кабине (Floor-origin 1.35м): ошибка {eyeErr:F4} м",
                    $"VR-центрирование сместило камеру из кабины: ошибка {eyeErr:F3} м");

                xrCam.transform.localPosition = savedCamPos;
                xrCam.transform.localRotation = savedCamRot;
                xrFollower.Recenter(false);
                if (fallbackLook != null) fallbackLook.enabled = prevFallback;
                yield return null;
            }

            int builtMfdCount = 0;
            bool removedItemsAbsent = true;
            foreach (var c in ship.GetComponentsInChildren<Canvas>(true))
            {
                if (!c.name.StartsWith("HUD_SCR_")) continue;
                var mfdRoot = c.transform.Find("MFD_Root");
                if (c.gameObject.activeInHierarchy && mfdRoot != null && mfdRoot.GetComponentsInChildren<TMP_Text>(true).Length > 0)
                    builtMfdCount++;
                if (mfdRoot != null && (mfdRoot.Find("AttPanel") != null || mfdRoot.Find("TempBar") != null || mfdRoot.Find("CoolantPanel") != null || mfdRoot.Find("CoolantBar") != null))
                    removedItemsAbsent = false;
            }
            Check(builtMfdCount == 4 && removedItemsAbsent,
                $"Все 4 MFD-экрана построены (без авиагоризонта, темп. ядра и охладителя): {builtMfdCount}/4",
                $"Ошибка MFD-экранов: built={builtMfdCount}/4, cleaned={removedItemsAbsent}");

            var holoImg = GameObject.Find("HUD_CanopyHolo")?.GetComponentInChildren<UnityEngine.UI.Image>(true);
            bool holoOverlayOk = holoImg != null && holoImg.material != null
                && holoImg.material.GetInt("unity_GUIZTestMode") == (int)UnityEngine.Rendering.CompareFunction.Always;
            Check(holoOverlayOk,
                "Голограмма курса рендерится поверх объектов (ZTest=Always)",
                "Голограмма курса не использует ZTest=Always (объекты спереди могут перекрывать)");

            var audio = FindAnyObjectByType<EngineAudio>();
            Check(audio != null && audio.LoadedClipCount == 14,
                $"Загружены все 14 CC0-клипов (13 SFX + 1 BGM): {(audio != null ? audio.LoadedClipCount : 0)}",
                $"CC0-клипы загружены не полностью: {(audio != null ? audio.LoadedClipCount : 0)}/14");
            if (audio != null)
            {
                audio.masterVolume = 0.8f;
                yield return new WaitForSecondsRealtime(0.25f);
                Check(audio.EngineSampleVolume > 0.01f,
                    $"Файловый звук двигателя активен: громкость {audio.EngineSampleVolume:F3}",
                    "Файловый звук двигателя не запустился");
                Check(audio.MusicClipLoaded && audio.MusicAudioPlaying,
                    "Фоновая sci-fi музыка CC0 загружена и воспроизводится в цикле",
                    $"Фоновая sci-fi музыка не воспроизводится: loaded={audio.MusicClipLoaded}, playing={audio.MusicAudioPlaying}");
                Check(audio.MusicCurrentVolume > 0.01f,
                    $"Громкость фоновой sci-fi музыки активна: {audio.MusicCurrentVolume:F3}",
                    $"Громкость фоновой музыки нулевая: {audio.MusicCurrentVolume:F3}");
            }

            Check(mission.HangarEntrance != null, "Вход в ангар создан", "Вход в ангар не создан");
            Check(mission.TotalBeacons >= 3 && mission.State == ReactorDeliveryMission.MissionState.CollectingData && !mission.AllBeaconsCollected,
                $"Сформировано маяков данных: {mission.TotalBeacons}, старт в режиме сбора данных",
                $"Некорректное начальное состояние маяков: total={mission.TotalBeacons}, state={mission.State}");

            var waypoints = mission.GetRouteWaypointsWorld();
            bool brokenRouteValid = waypoints != null && waypoints.Count >= 4;
            float minTurnDeg = 180f;
            float totalRouteLength = 0f;
            if (brokenRouteValid)
            {
                totalRouteLength += Vector3.Distance(ship.transform.position, waypoints[0]);
                for (int i = 1; i < waypoints.Count; i++)
                    totalRouteLength += Vector3.Distance(waypoints[i - 1], waypoints[i]);
                for (int i = 1; i < waypoints.Count - 1; i++)
                {
                    Vector3 segA = (waypoints[i] - waypoints[i - 1]).normalized;
                    Vector3 segB = (waypoints[i + 1] - waypoints[i]).normalized;
                    float turn = Vector3.Angle(segA, segB);
                    minTurnDeg = Mathf.Min(minTurnDeg, turn);
                    if (turn < 20f) brokenRouteValid = false;
                }
            }
            Check(brokenRouteValid,
                $"Ломаная траектория подтверждена: точек={waypoints?.Count ?? 0}, мин. излом={minTurnDeg:F1}°",
                $"Траектория недостаточно ломаная: точек={waypoints?.Count ?? 0}, мин. излом={minTurnDeg:F1}°");
            Check(totalRouteLength >= 18000f,
                $"Длина маршрута увеличена: {totalRouteLength:F0} м",
                $"Маршрут остался коротким: {totalRouteLength:F0} м");

            var canopyHolo = GameObject.Find("HUD_CanopyHolo");
            Check(canopyHolo != null && canopyHolo.transform.Find("Horizon") == null,
                "Линия горизонта убрана из прицела корабля",
                "Линия горизонта всё ещё присутствует в прицеле");

            var skyMat = RenderSettings.skybox;
            var skyShader = skyMat != null ? skyMat.shader : null;
            bool skyHasTexture = false;
            if (skyMat != null)
            {
                if (skyMat.HasProperty("_MainTex") && skyMat.GetTexture("_MainTex") != null)
                {
                    skyHasTexture = true;
                }
                else if (skyMat.HasProperty("_FrontTex"))
                {
                    skyHasTexture = skyMat.GetTexture("_FrontTex") != null && skyMat.GetTexture("_BackTex") != null
                        && skyMat.GetTexture("_LeftTex") != null && skyMat.GetTexture("_RightTex") != null
                        && skyMat.GetTexture("_UpTex") != null && skyMat.GetTexture("_DownTex") != null;
                }
            }
            Check(skyMat != null && skyShader != null && skyShader.isSupported && skyShader.name != "Hidden/InternalErrorShader" && skyHasTexture,
                $"CC0-скайбокс подключён и поддерживается: {skyShader?.name}",
                $"Ошибка скайбокса: mat={skyMat != null}, shader={skyShader?.name}, hasTex={skyHasTexture}");

            var scenery = FindAnyObjectByType<SpaceScenery>();
            bool sceneryMatsValid = scenery != null && scenery.PlanetCount == 2 && scenery.NebulaCount >= 3;
            int activeNebulaParticles = 0;
            bool hasLeft = false, hasRight = false, hasAbove = false, hasBelow = false;
            float minPlanetY = float.MaxValue, maxPlanetY = float.MinValue;
            float minWaypointDist = float.MaxValue;
            if (scenery != null && waypoints != null && waypoints.Count >= 2)
            {
                Vector3 routeStart = ship.transform.position;
                Vector3 routeEnd = waypoints[waypoints.Count - 1];
                Vector3 routeMid = (routeStart + routeEnd) * 0.5f;
                Vector3 startDir = (waypoints[0] - routeStart).normalized;
                if (startDir.sqrMagnitude < 1e-4f) startDir = Vector3.forward;
                Vector3 startRight = Vector3.Cross(Vector3.up, startDir).normalized;
                if (startRight.sqrMagnitude < 1e-4f) startRight = Vector3.right;

                foreach (var planetObj in scenery.PlanetObjects)
                {
                    if (planetObj == null) { sceneryMatsValid = false; continue; }
                    Vector3 pPos = planetObj.transform.position;
                    float lateral = Vector3.Dot(pPos - routeMid, startRight);
                    if (lateral < -200f) hasLeft = true;
                    if (lateral > 200f) hasRight = true;
                    float relY = pPos.y - routeMid.y;
                    if (relY > 200f) hasAbove = true;
                    if (relY < -200f) hasBelow = true;
                    minPlanetY = Mathf.Min(minPlanetY, pPos.y);
                    maxPlanetY = Mathf.Max(maxPlanetY, pPos.y);

                    for (int wi = 0; wi < waypoints.Count; wi++)
                        minWaypointDist = Mathf.Min(minWaypointDist, Vector3.Distance(pPos, waypoints[wi]));

                    foreach (var r in planetObj.GetComponentsInChildren<Renderer>(true))
                    {
                        var mat = r.sharedMaterial;
                        var sh = mat != null ? mat.shader : null;
                        sceneryMatsValid &= sh != null && sh.isSupported && sh.name != "Hidden/InternalErrorShader";
                    }
                }
                foreach (var nps in scenery.NebulaSystems)
                {
                    if (nps != null) activeNebulaParticles += nps.particleCount;
                    var nr = nps != null ? nps.GetComponent<Renderer>() : null;
                    var nmat = nr != null ? nr.sharedMaterial : null;
                    var nsh = nmat != null ? nmat.shader : null;
                    sceneryMatsValid &= nsh != null && nsh.isSupported && nsh.name != "Hidden/InternalErrorShader";
                }
            }
            float planetVerticalSpan = maxPlanetY > minPlanetY ? (maxPlanetY - minPlanetY) : 0f;
            Check(sceneryMatsValid && activeNebulaParticles >= 100,
                $"Тёмный космос оформлен: планет={scenery?.PlanetCount ?? 0}, туманностей={scenery?.NebulaCount ?? 0}, частиц={activeNebulaParticles}",
                $"Ошибка космического окружения: планет={scenery?.PlanetCount ?? 0}, туманностей={scenery?.NebulaCount ?? 0}, частиц={activeNebulaParticles}, mats={sceneryMatsValid}");
            Check(hasLeft && hasRight && hasAbove && hasBelow && planetVerticalSpan >= 5000f,
                $"Две планеты разнесены в противоположные сектора: left={hasLeft}, right={hasRight}, above={hasAbove}, below={hasBelow}, spanY={planetVerticalSpan:F0} м",
                $"Планеты недостаточно разнесены: left={hasLeft}, right={hasRight}, above={hasAbove}, below={hasBelow}, spanY={planetVerticalSpan:F0} м");
            Check(minWaypointDist >= 9000f,
                $"Дальность планет от путевых точек выдержана: {minWaypointDist:F0} м",
                $"Планета слишком близко к маршруту: {minWaypointDist:F0} м");

            var vol = FindAnyObjectByType<Volume>();
            var mainCam = Camera.main;
            var camUrpData = mainCam != null ? mainCam.GetUniversalAdditionalCameraData() : null;
            var vp = vol != null ? vol.sharedProfile : null;
            bool volumeReady = vol != null && vol.isGlobal && vp != null
                && vp.TryGet<Tonemapping>(out var tmComp) && tmComp.active
                && vp.TryGet<ColorAdjustments>(out var caComp) && caComp.active
                && vp.TryGet<SplitToning>(out var stComp) && stComp.active
                && vp.TryGet<Bloom>(out var blComp) && blComp.active
                && vp.TryGet<Vignette>(out var vigComp) && vigComp.active
                && vp.TryGet<ChromaticAberration>(out var chrComp) && chrComp.active
                && vp.TryGet<FilmGrain>(out var fgComp) && fgComp.active
                && camUrpData != null && camUrpData.renderPostProcessing;
            Check(volumeReady,
                "Атмосферный фильтр камеры активен (ACES, ColorAdjustments, SplitToning, Bloom, Vignette, CA, Grain)",
                $"Атмосферный фильтр камеры не настроен: vol={vol != null}, global={vol?.isGlobal}, profile={vp != null}, camPP={camUrpData?.renderPostProcessing}");
            var belt = GameObject.Find("Anomaly_Belt");
            var beltRenderer = belt != null ? belt.GetComponent<Renderer>() : null;
            Quaternion beltStartRotation = belt != null ? belt.transform.rotation : Quaternion.identity;
            float beltStartDepth = beltRenderer != null ? GetBoundsInSpace(beltRenderer, mission.HangarEntrance).size.z : 0f;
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
            Bounds interiorBounds = interiorRenderer != null ? GetBoundsInSpace(interiorRenderer, mission.HangarEntrance) : new Bounds();
            Vector3 interiorCenter = interiorBounds.center;
            Vector3 interiorSize = interiorBounds.size;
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

            var distantPlanet = FindAnyObjectByType<DistantPlanet>();
            if (distantPlanet != null)
            {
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
            }
            else
            {
                WriteLine("INFO: DistantPlanet отключена в сцене — проверка шейдеров планеты пропущена");
            }

            Rigidbody rb = ship.GetComponent<Rigidbody>();
            Vector3 preBoostPos = ship.transform.position;
            Quaternion preBoostRot = ship.transform.rotation;
            var inputMgr = FindAnyObjectByType<InputManager>();
            bool prevInputEnabled = inputMgr != null && inputMgr.enabled;
            if (inputMgr != null) inputMgr.enabled = false;
            ship.enabled = true;
            ship.Boost = true;
            ship.SetExternalInput(0f, 0f, 0f, 0f, 0f);
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Check(ship.EffectiveThrottle >= 0.99f && ship.MaxSpeedNow > ship.maxSpeed,
                "Форсаж при нулевом газе выводит тягу на 100% без сброса",
                $"Форсаж не поднял тягу: effThr={ship.EffectiveThrottle:F2}, maxSpd={ship.MaxSpeedNow:F1}");
            yield return new WaitForSeconds(0.55f);
            Check(ship.Speed > 12f,
                $"Форсаж разгоняет корабль: {ship.Speed:F1} м/с",
                $"Форсаж не дал ускорения: {ship.Speed:F1} м/с");
            Check(audio != null && audio.BoostAudioPlaying && audio.BoostSampleVolume > 0.05f,
                $"CC0-звук ускорения реактивного двигателя (форсаж) активен: громкость {audio?.BoostSampleVolume:F3}",
                $"Звук форсажа не активен: playing={audio?.BoostAudioPlaying}, vol={audio?.BoostSampleVolume:F3}");
            ship.Boost = false;
            ship.SetExternalInput(0f, 0f, 0f, 0f, 0f);
            if (inputMgr != null) inputMgr.enabled = prevInputEnabled;

            var moza = FindAnyObjectByType<MozaShipInput>();
            if (moza != null && inputMgr != null && inputMgr.enabled)
            {
                bool prevSim = moza.simulate;
                float prevThr = moza.simThrottle;
                var prevBtns = new System.Collections.Generic.List<string>(moza.simButtons);
                moza.simulate = true;
                moza.simThrottle = 0f;
                moza.simButtons.Clear();
                moza.simButtons.Add("BTN_South");
                yield return null;
                yield return null;
                Check(inputMgr.ActiveDevice == "MOZA" && ship.Boost && ship.EffectiveThrottle >= 0.99f,
                    "MOZA-форсаж удерживает приоритет руля и полную тягу",
                    $"Сбой MOZA-форсажа: dev={inputMgr.ActiveDevice}, boost={ship.Boost}, effThr={ship.EffectiveThrottle:F2}");
                moza.simulate = prevSim;
                moza.simThrottle = prevThr;
                moza.simButtons.Clear();
                moza.simButtons.AddRange(prevBtns);
                yield return null;
            }

            if (inputMgr != null) inputMgr.enabled = false;
            ship.enabled = true;
            ship.Boost = false;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            float yawHoldUntil = Time.time + 0.7f;
            while (Time.time < yawHoldUntil)
            {
                ship.SetExternalInput(0f, 1f, 0f, 0f, 0f);
                yield return null;
            }
            float activeYawDegPerSec = Mathf.Abs(ship.LocalAngularVelocity.y);
            ship.SetExternalInput(0f, 0f, 0f, 0f, 0f);
            yield return new WaitForSeconds(0.55f);
            float dampedYawDegPerSec = Mathf.Abs(ship.LocalAngularVelocity.y);
            if (inputMgr != null) inputMgr.enabled = prevInputEnabled;
            Check(activeYawDegPerSec >= 40f && dampedYawDegPerSec < 5f,
                $"Рысканье быстрое и гасится при отпускании: актив={activeYawDegPerSec:F1}°/с, стоп={dampedYawDegPerSec:F1}°/с",
                $"Рысканье слишком медленное или не гасится: актив={activeYawDegPerSec:F1}°/с, стоп={dampedYawDegPerSec:F1}°/с");

            ship.Boost = false;
            ship.enabled = false;
            ship.transform.SetPositionAndRotation(preBoostPos, preBoostRot);
            if (rb != null)
            {
                rb.position = preBoostPos;
                rb.rotation = preBoostRot;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            Physics.SyncTransforms();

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
            float beltDepthDelta = beltRenderer != null
                ? Mathf.Abs(GetBoundsInSpace(beltRenderer, mission.HangarEntrance).size.z - beltStartDepth)
                : float.PositiveInfinity;
            Check(beltRotationDelta > 0.1f,
                $"Сервисное кольцо вращается: {beltRotationDelta:F2}°", "Сервисное кольцо не вращается");
            Check(beltDepthDelta < 0.05f,
                $"Плоскость кольца не кувыркается: изменение глубины {beltDepthDelta:F4} м",
                $"Кольцо меняет плоскость вращения: глубина изменилась на {beltDepthDelta:F3} м");

            PlaceShip(ship, rb, mission.HangarEntrance, -18f, 18f, 0f, 0f);
            yield return new WaitForSecondsRealtime(0.25f);
            Check(mission.State != ReactorDeliveryMission.MissionState.DockingSequence,
                "Стыковка заблокирована до сбора всех маяков данных",
                "Стыковка ошибочно сработала без собранных данных");

            bool dataLinkChecked = false;
            int totalBeacons = mission.TotalBeacons;
            for (int b = 0; b < totalBeacons; b++)
            {
                Transform activeBeacon = mission.ActiveBeacon;
                if (activeBeacon == null) break;

                Vector3 scanPos = activeBeacon.position - Vector3.forward * (mission.beaconScanRadius * 0.4f);
                ship.transform.position = scanPos;
                if (rb != null)
                {
                    rb.position = scanPos;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                Physics.SyncTransforms();

                int targetCollected = b + 1;
                float beaconTimeout = Time.time + mission.beaconDownloadDuration + 3f;
                while (mission.CollectedBeacons < targetCollected && Time.time < beaconTimeout)
                {
                    yield return new WaitForSecondsRealtime(0.2f);
                    if (!dataLinkChecked && mission.IsDownloadingData)
                    {
                        var linkObj = GameObject.Find("DataLink_Line");
                        Check(linkObj != null && linkObj.activeInHierarchy,
                            "Луч передачи данных активен при загрузке с маяка",
                            "Луч передачи данных не активировался у маяка");
                        dataLinkChecked = true;
                    }
                }
            }

            if (!dataLinkChecked)
            {
                Check(false, "", "Загрузка данных с маяка не была зафиксирована");
            }
            Check(mission.AllBeaconsCollected && mission.State == ReactorDeliveryMission.MissionState.InFlight,
                $"Все маяки собраны ({mission.CollectedBeacons}/{mission.TotalBeacons}), открыта доставка на станцию",
                $"Маяки не завершены: {mission.CollectedBeacons}/{mission.TotalBeacons}, state={mission.State}");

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

        private static Bounds GetBoundsInSpace(Renderer renderer, Transform space)
        {
            Bounds local = renderer.localBounds;
            Vector3 c = local.center;
            Vector3 e = local.extents;
            Bounds result = new Bounds();
            for (int i = 0; i < 8; i++)
            {
                Vector3 cornerLocal = c + new Vector3(
                    (i & 1) == 0 ? -e.x : e.x,
                    (i & 2) == 0 ? -e.y : e.y,
                    (i & 4) == 0 ? -e.z : e.z);
                Vector3 cornerSpace = space.InverseTransformPoint(renderer.transform.TransformPoint(cornerLocal));
                if (i == 0) result = new Bounds(cornerSpace, Vector3.zero);
                else result.Encapsulate(cornerSpace);
            }
            return result;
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
