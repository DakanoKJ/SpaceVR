using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SpaceVR
{
    /// <summary>
    /// Показания на экранах кабины (SCR_Main, SCR_Left, SCR_Right, SCR_Console).
    /// Футуристичный MFD-интерфейс в мировом пространстве (VR Single Pass Instanced).
    /// </summary>
    public partial class CockpitHUD : MonoBehaviour
    {
        public ShipFlightController ship;
        public Text main, left, right, console;
        [Tooltip("Обновлений в секунду")] public float rate = 15f;
        public Color color = new Color(0.22f, 0.91f, 1.00f);     // неоново-голубой (Cyan)
        public Color warn = new Color(1.00f, 0.70f, 0.14f);      // янтарный (Amber)
        public Color danger = new Color(1.00f, 0.23f, 0.30f);    // критический красный

        private static readonly Color BgGlass = new Color(0.015f, 0.038f, 0.068f, 0.88f);
        private static readonly Color BgPanel = new Color(0.03f, 0.08f, 0.14f, 0.78f);
        private static readonly Color TrackDark = new Color(0.06f, 0.13f, 0.21f, 0.90f);
        private static readonly Color TextLight = new Color(0.92f, 0.97f, 1.00f, 1f);
        private static readonly Color TextDim = new Color(0.48f, 0.68f, 0.82f, 1f);
        private static readonly Color GoodGreen = new Color(0.18f, 0.91f, 0.54f, 1f);

        private ShipDamage _dmg;
        private float _next;
        private bool _mfdsBuilt;
        private static TMP_FontAsset _cachedTmpFont;
        private TMP_FontAsset _tmpFont;
        private Sprite _whiteSprite;

        private const float PxPerM = 5000f;   // 1 px = 0,2 мм — текст чёткий в шлеме

        // --- Элементы улучшенных MFD ---
        private CanvasGroup _cgMain, _cgLeft, _cgRight, _cgConsole;

        // SCR_Main
        private TextMeshProUGUI _mainHeaderStatus, _mainSpeedVal, _mainSpeedLimit, _mainNavText, _mainFaultBanner;
        private TextMeshProUGUI _mainThrustPct, _mainReactorPct;
        private Image _mainStatusBadge, _mainThrustFill, _mainReactorFill, _mainHorizonLine, _mainNavDotImg;
        private Image[] _mainBeaconPips;
        private RectTransform _mainHorizonRt, _mainNavDotRt;

        // SCR_Left
        private TextMeshProUGUI _leftHullVal, _leftTempVal, _leftCoolantVal, _leftAssistVal, _leftHitBanner;
        private Image _leftHullFill, _leftTempFill, _leftAssistFill;

        // SCR_Right
        private TextMeshProUGUI _rightDeviceVal, _rightAxesVal, _rightSeatVal, _rightSeatStatus;
        private Image _rightDeviceBadge, _rightStickDot;
        private RectTransform _rightStickDotRt;
        private float _rightPadRadius;

        // SCR_Console
        private TextMeshProUGUI _consoleHeader, _consoleMissionVal, _consoleTimerVal, _consoleSubVal, _consoleBarTitle;
        private Image _consoleCoolantFill;

        public static void ClearFontCache() => _cachedTmpFont = null;

        public static TMP_FontAsset GetTMPFont()
        {
            if (_cachedTmpFont != null) return _cachedTmpFont;
            _cachedTmpFont = Resources.Load<TMP_FontAsset>("SpaceVR/Fonts/LiberationSans_SDF");
            if (_cachedTmpFont != null) return _cachedTmpFont;
            Font osFont = Resources.Load<Font>("SpaceVR/Fonts/LiberationSans");
            if (osFont == null)
            {
                try
                {
                    osFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Liberation Sans", "DejaVu Sans" }, 64);
                }
                catch { }
            }
            if (osFont == null) osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (osFont != null) _cachedTmpFont = TMP_FontAsset.CreateFontAsset(osFont);
            return _cachedTmpFont;
        }

        private void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipFlightController>();
            if (ship == null) ship = FindAnyObjectByType<ShipFlightController>();
            if (ship == null) { enabled = false; return; }
            if (main == null && left == null && right == null && console == null) Build(ship.transform);
            _dmg = ship.GetComponent<ShipDamage>();
        }

        private void Start()
        {
            EnsureMFDsBuilt();

            if (ship.GetComponent<HolographicCourseHUD>() == null)
                ship.gameObject.AddComponent<HolographicCourseHUD>();

            if (ship.GetComponent<CockpitEffects>() == null)
                ship.gameObject.AddComponent<CockpitEffects>();

            // Космос не имеет горизонта: не создаём планету/линию горизонта
            // автоматически. Звёздное поле остаётся единственным фоном.
            if (ship.GetComponent<CockpitSeatModel>() == null)
                ship.gameObject.AddComponent<CockpitSeatModel>();
        }

        private void EnsureMFDsBuilt()
        {
            if (_mfdsBuilt) return;
            _tmpFont = GetTMPFont();
            EnsureSprite();

            if (main != null) BuildMainMFD(main);
            if (left != null) BuildLeftMFD(left);
            if (right != null) BuildRightMFD(right);
            if (console != null) BuildConsoleMFD(console);
            _mfdsBuilt = _mainSpeedVal != null || _leftHullVal != null || _rightDeviceVal != null || _consoleMissionVal != null;
        }

        private void EnsureSprite()
        {
            if (_whiteSprite != null) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
        }

        // ---------- обновление ----------

        private void Update()
        {
            if (!_mfdsBuilt) EnsureMFDsBuilt();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f / Mathf.Max(1f, rate);

            bool dead = _dmg != null && _dmg.Destroyed;
            float power = 1f;
            if (_dmg != null && Time.time - _dmg.LastHitTime < 0.25f)
            {
                power *= Random.Range(0.25f, 0.9f); // лёгкий глитч-скачок питания экранов при ударе
            }

            ApplyPower(_cgMain, power);
            ApplyPower(_cgLeft, power);
            ApplyPower(_cgRight, power);
            ApplyPower(_cgConsole, power);

            UpdateMain(dead);
            UpdateLeft();
            UpdateRight();
            UpdateConsole();
        }

        private static void ApplyPower(CanvasGroup cg, float p)
        {
            if (cg == null) return;
            cg.alpha = p > 0.35f ? Mathf.Clamp01(0.35f + p * 0.65f) : 0.08f;
        }

        private void UpdateMain(bool dead)
        {
            if (_mainSpeedVal == null) return;

            _mainSpeedVal.text = dead ? "---" : $"{ship.Speed:000}";
            _mainSpeedVal.color = dead ? danger : (ship.Boost ? warn : TextLight);
            if (_mainSpeedLimit != null)
            {
                _mainSpeedLimit.text = ship.Boost ? $"MAX {ship.MaxSpeedNow:0} BOOST" : $"MAX {ship.maxSpeed:0}";
                _mainSpeedLimit.color = ship.Boost ? warn : TextDim;
            }

            // Статус шапки
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            bool approachState = rdm != null && rdm.AllBeaconsCollected && rdm.State == ReactorDeliveryMission.MissionState.Approach && rdm.DistanceToStation <= rdm.approachDistance;

            if (dead)
            {
                _mainHeaderStatus.text = "CRITICAL";
                _mainHeaderStatus.color = danger;
                _mainStatusBadge.color = new Color(danger.r, danger.g, danger.b, 0.25f);
                _mainFaultBanner.text = "КОРАБЛЬ РАЗРУШЕН — ВОССТАНОВЛЕНИЕ...";
            }
            else if (rdm != null && rdm.IsDownloadingData)
            {
                _mainHeaderStatus.text = "DATA LINK";
                _mainHeaderStatus.color = color;
                _mainStatusBadge.color = new Color(color.r, color.g, color.b, 0.25f);
                _mainFaultBanner.text = "";
            }
            else if (ship.Boost)
            {
                _mainHeaderStatus.text = "BOOST";
                _mainHeaderStatus.color = warn;
                _mainStatusBadge.color = new Color(warn.r, warn.g, warn.b, 0.25f);
                _mainFaultBanner.text = "";
            }
            else if (approachState)
            {
                _mainHeaderStatus.text = "APPROACH";
                _mainHeaderStatus.color = rdm.DockingCaptureAllowed ? GoodGreen : warn;
                _mainStatusBadge.color = new Color(warn.r, warn.g, warn.b, 0.22f);
                _mainFaultBanner.text = "";
            }
            else
            {
                _mainHeaderStatus.text = "NOMINAL";
                _mainHeaderStatus.color = GoodGreen;
                _mainStatusBadge.color = new Color(GoodGreen.r, GoodGreen.g, GoodGreen.b, 0.18f);
                _mainFaultBanner.text = "";
                _mainFaultBanner.color = warn;
            }

            // Тяга (учитывает форсаж)
            float thr = Mathf.Clamp01(ship.EffectiveThrottle);
            _mainThrustFill.fillAmount = thr;
            _mainThrustFill.color = ship.Boost ? warn : color;
            _mainThrustPct.text = ship.Boost ? $"{Mathf.RoundToInt(thr * 100f)}% BOOST" : $"{Mathf.RoundToInt(thr * 100f)}%";

            // Пипы маяков
            if (_mainBeaconPips != null)
            {
                int total = rdm != null ? rdm.TotalBeacons : 0;
                int collected = rdm != null ? rdm.CollectedBeacons : 0;
                for (int i = 0; i < _mainBeaconPips.Length; i++)
                {
                    bool visible = i < total;
                    _mainBeaconPips[i].gameObject.SetActive(visible);
                    if (!visible) continue;
                    _mainBeaconPips[i].color = i < collected
                        ? GoodGreen
                        : (i == collected ? (rdm.IsDownloadingData ? color : warn) : TrackDark);
                }
            }

            // Реактор и Навигация
            if (rdm != null)
            {
                float stab01 = Mathf.Clamp01(rdm.ReactorStability / 100f);
                var sc = rdm.ReactorStability > 60f ? GoodGreen : rdm.ReactorStability > 30f ? warn : danger;
                if (rdm.ReactorStability <= 30f && Mathf.Sin(Time.unscaledTime * 8f) > 0f)
                    sc = Color.Lerp(danger, TextLight, 0.35f);
                _mainReactorFill.fillAmount = stab01;
                _mainReactorFill.color = sc;
                _mainReactorPct.text = $"{rdm.ReactorStability:0}%";
                _mainReactorPct.color = sc;

                Transform navTarget = rdm.CurrentObjective;
                if (navTarget != null)
                {
                    var d = navTarget.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    bool aligned = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f;
                    string arrow = aligned ? "●" : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    bool approach = rdm.AllBeaconsCollected && rdm.State == ReactorDeliveryMission.MissionState.Approach && rdm.DistanceToStation <= rdm.approachDistance;
                    if (rdm.IsDownloadingData)
                    {
                        _mainNavText.text = $"ЗАГРУЗКА {rdm.CollectedBeacons + 1}/{rdm.TotalBeacons} ● {Mathf.RoundToInt(rdm.CurrentBeaconProgress * 100f)}%";
                        _mainNavText.color = GoodGreen;
                    }
                    else if (!rdm.AllBeaconsCollected)
                    {
                        _mainNavText.text = $"{rdm.CurrentObjectiveShortLabel}  {arrow}  {rdm.DistanceToCurrentObjective:0} м";
                        _mainNavText.color = aligned ? GoodGreen : warn;
                    }
                    else if (approach)
                    {
                        string metric = !rdm.DockingSpeedOk ? $"{ship.Speed:0}/{rdm.maxDockingSpeed:0} М/С"
                            : !rdm.DockingCourseOk ? $"{rdm.DockingAngleError:0}°"
                            : !rdm.DockingOffsetOk ? $"{rdm.DockingLateralOffset:0} М"
                            : $"{ship.Speed:0} М/С";
                        _mainNavText.text = $"{rdm.ApproachHint}  {metric}";
                        _mainNavText.color = rdm.DockingCaptureAllowed ? GoodGreen : warn;
                    }
                    else
                    {
                        _mainNavText.text = $"СТАНЦИЯ  {arrow}  {rdm.DistanceToStation:0} м";
                        _mainNavText.color = aligned ? GoodGreen : color;
                    }

                    if (_mainNavDotRt != null)
                    {
                        float nx = Mathf.Clamp(x / Mathf.Max(1f, Mathf.Abs(z)), -1f, 1f);
                        float ny = Mathf.Clamp(y / Mathf.Max(1f, Mathf.Abs(z)), -1f, 1f);
                        _mainNavDotRt.anchoredPosition = new Vector2(nx * 140f, ny * 90f);
                        _mainNavDotImg.color = aligned ? GoodGreen : (z < 0 ? danger : warn);
                    }
                }
            }
            else
            {
                _mainReactorFill.fillAmount = 1f;
                _mainReactorPct.text = "100%";
                var rc = RingCourse.Instance;
                if (rc != null && rc.NextRing != null)
                {
                    var d = rc.NextRing.position - ship.transform.position;
                    float x = Vector3.Dot(d, ship.RightWorld), y = Vector3.Dot(d, ship.UpWorld), z = Vector3.Dot(d, ship.ForwardWorld);
                    string arrow = z > 0 && Mathf.Abs(x) < z * 0.15f && Mathf.Abs(y) < z * 0.15f ? "●"
                        : Mathf.Abs(x) > Mathf.Abs(y) ? (x > 0 ? "►" : "◄") : (y > 0 ? "▲" : "▼");
                    _mainNavText.text = $"КОЛЬЦО {rc.Passed + 1}  {arrow}  {d.magnitude:0} м";
                }
            }

            // Авиагоризонт (реагирует на крен и тангаж корабля)
            if (_mainHorizonRt != null)
            {
                float bank = Vector3.SignedAngle(ship.UpWorld, Vector3.up, ship.ForwardWorld);
                float pitchAngle = Mathf.Asin(Mathf.Clamp(ship.ForwardWorld.y, -1f, 1f)) * Mathf.Rad2Deg;
                _mainHorizonRt.localRotation = Quaternion.Euler(0f, 0f, -bank);
                _mainHorizonRt.anchoredPosition = new Vector2(0f, Mathf.Clamp(-pitchAngle * 2.2f, -90f, 90f));
            }
        }

        private void UpdateLeft()
        {
            if (_leftHullVal == null) return;

            if (_dmg != null)
            {
                var hc = _dmg.Hull01 > 0.6f ? GoodGreen : _dmg.Hull01 > 0.3f ? warn : danger;
                _leftHullFill.fillAmount = _dmg.Hull01;
                _leftHullFill.color = hc;
                _leftHullVal.text = $"{_dmg.Hull:0}%";
                _leftHullVal.color = hc;

                bool hit = Time.time - _dmg.LastHitTime < 1.5f;
                _leftHitBanner.text = hit ? $"УДАР -{_dmg.LastHit:0}" : "";
            }

            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            if (rdm != null)
            {
                float t01 = Mathf.Clamp01((rdm.CoreTemperature - 200f) / 800f);
                var tc = t01 < 0.55f ? color : t01 < 0.8f ? warn : danger;
                _leftTempFill.fillAmount = t01;
                _leftTempFill.color = tc;
                _leftTempVal.text = $"{rdm.CoreTemperature:0}°C";
                _leftTempVal.color = tc;

                _leftCoolantVal.text = rdm.PurgeReady ? "ОХЛАДИТЕЛЬ: ГОТОВ [C / P / BTN2]" : $"ОХЛАЖДЕНИЕ: {rdm.PurgeCooldownLeft:0} с";
                _leftCoolantVal.color = rdm.PurgeReady ? GoodGreen : TextDim;
            }
            else
            {
                _leftTempFill.fillAmount = 0.25f;
                _leftTempVal.text = "NOMINAL";
                _leftCoolantVal.text = "СИСТЕМЫ В НОРМЕ";
            }

            _leftAssistFill.fillAmount = Mathf.Clamp01(ship.flightAssist / 3f);
            _leftAssistVal.text = $"{ship.flightAssist:0.0}";
        }

        private void UpdateRight()
        {
            if (_rightDeviceVal == null) return;

            string dev = InputManager.GetCurrentDevice();
            _rightDeviceVal.text = dev;
            var dc = dev == "THRUSTMASTER" ? GoodGreen : (dev == "MOZA" ? color : warn);
            _rightDeviceVal.color = dc;
            _rightDeviceBadge.color = new Color(dc.r, dc.g, dc.b, 0.18f);

            _rightAxesVal.text = $"ТАНГ  {ship.Pitch:+0.00;-0.00; 0.00}\nКРЕН  {ship.Roll:+0.00;-0.00; 0.00}\nРЫСК  {ship.Yaw:+0.00;-0.00; 0.00}";

            if (_rightStickDotRt != null)
            {
                // X = крен, Y = -тангаж (вперед = вверх на индикаторе)
                _rightStickDotRt.anchoredPosition = new Vector2(ship.Roll * _rightPadRadius, ship.Pitch * _rightPadRadius);
                _rightStickDot.color = ship.Boost ? warn : dc;
            }

            var pm = PlatformMotionCue.Instance;
            if (pm != null)
            {
                _rightSeatVal.text = $"Т: {pm.Pitch:+0;-0;0}°   К: {pm.Roll:+0;-0;0}°";
                _rightSeatStatus.text = pm.emergencyStop ? "АВАРИЙНЫЙ СТОП" : pm.Status;
                _rightSeatStatus.color = pm.emergencyStop ? danger : GoodGreen;
            }
            else
            {
                _rightSeatVal.text = "Т: 0°   К: 0°";
                _rightSeatStatus.text = "SIMULATION";
                _rightSeatStatus.color = TextDim;
            }
        }

        private void UpdateConsole()
        {
            if (_consoleMissionVal == null) return;

            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && !rdm.isActiveAndEnabled) rdm = null;
            if (rdm != null)
            {
                _consoleHeader.text = "MISSION // DATA LINK";
                string beaconTag = rdm.TotalBeacons > 0 ? $"\n<color=#26D6FF>МАЯКИ: {rdm.CollectedBeacons}/{rdm.TotalBeacons}</color>" : "";
                _consoleMissionVal.text = rdm.MissionStatusText + beaconTag;
                _consoleTimerVal.text = Fmt(rdm.ElapsedTime);
                if (rdm.IsDownloadingData)
                {
                    if (_consoleBarTitle != null) _consoleBarTitle.text = "ПЕРЕДАЧА ДАННЫХ";
                    _consoleCoolantFill.fillAmount = Mathf.Clamp01(rdm.CurrentBeaconProgress);
                    _consoleCoolantFill.color = color;
                    _consoleSubVal.text = $"{Mathf.RoundToInt(rdm.CurrentBeaconProgress * 100f)}%";
                    _consoleSubVal.color = color;
                }
                else if (rdm.PurgeReady)
                {
                    if (_consoleBarTitle != null) _consoleBarTitle.text = "ОХЛАДИТЕЛЬ";
                    _consoleCoolantFill.fillAmount = 1f;
                    _consoleCoolantFill.color = GoodGreen;
                    _consoleSubVal.text = "ГОТОВ [C]";
                    _consoleSubVal.color = GoodGreen;
                }
                else
                {
                    if (_consoleBarTitle != null) _consoleBarTitle.text = "ОХЛАДИТЕЛЬ";
                    _consoleCoolantFill.fillAmount = Mathf.Clamp01(1f - rdm.PurgeCooldownLeft / Mathf.Max(0.1f, rdm.purgeCooldown));
                    _consoleCoolantFill.color = warn;
                    _consoleSubVal.text = $"{rdm.PurgeCooldownLeft:0} с";
                    _consoleSubVal.color = warn;
                }
                return;
            }

            var rc = RingCourse.Instance;
            if (rc != null)
            {
                if (_consoleBarTitle != null) _consoleBarTitle.text = "ПРОГРЕСС";
                _consoleHeader.text = "COURSE // RINGS";
                _consoleMissionVal.text = rc.Finished ? "ФИНИШ!" : $"КОЛЬЦА {rc.Passed}/{rc.Total}";
                _consoleTimerVal.text = Fmt(rc.ElapsedTime);
                _consoleCoolantFill.fillAmount = rc.Total > 0 ? (float)rc.Passed / rc.Total : 0f;
                _consoleCoolantFill.color = color;
                _consoleSubVal.text = rc.BestTime > 0 ? $"ЛУЧШ. {Fmt(rc.BestTime)}" : "---";
            }
        }

        private static string Fmt(float t) => t <= 0 ? "--:--" : $"{(int)(t / 60):0}:{t % 60:00.0}";
    }
}
