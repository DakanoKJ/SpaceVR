using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace SpaceVR
{
    /// <summary>
    /// Встроенный визуализатор и тестовый пульт для жилета bHaptics TactSuit (40 моторов) без наличия устройства.
    /// Также автоматически отслеживает события корабля: включение форсажа, разрушение корпуса и столкновения вне сюжетной миссии.
    /// Управление: F9 — открыть/скрыть окно, Alt + 1..9 / 0 — тест каждого из 10 ивентов.
    /// </summary>
    public class HapticVestVisualizer : MonoBehaviour
    {
        public bool showVisualizer = false;
        [Header("Библиотека тактильных ивентов")]
        public HapticEventLibrary eventLibrary;

        private ShipFlightController _ship;
        private ShipDamage _damage;
        private bool _prevBoost;
        private float _nextBoostTime;
        private float _nextStatusRefresh;
        private Coroutine _playCoroutine;
        private Texture2D _whiteTex;
        private GUIStyle _boxStyle, _labelStyle, _smallStyle, _cellStyle, _btnStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindAnyObjectByType<HapticVestVisualizer>() != null) return;
            var go = new GameObject("SpaceVR_HapticVestVisualizer");
            DontDestroyOnLoad(go);
            go.AddComponent<HapticVestVisualizer>();
        }

        private void Awake()
        {
            if (eventLibrary != null) HapticFeedbackManager.SetLibrary(eventLibrary);
        }

        private void OnEnable()
        {
            if (eventLibrary != null) HapticFeedbackManager.SetLibrary(eventLibrary);
            HapticFeedbackManager.RegisterRunner(this);
            HapticFeedbackManager.EnsureInitialized();
            SceneManager.sceneLoaded += OnSceneLoaded;
            BindShip();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindShip();
        }

        private void OnDestroy()
        {
            if (_whiteTex != null) Destroy(_whiteTex);
        }

        private void OnSceneLoaded(Scene s, LoadSceneMode m) => BindShip();

        private void BindShip()
        {
            UnbindShip();
            _ship = FindAnyObjectByType<ShipFlightController>();
            if (_ship != null)
            {
                _ship.Collided += OnShipCollided;
                _damage = _ship.GetComponent<ShipDamage>();
                if (_damage != null) _damage.OnDestroyed += OnShipDestroyed;
            }
        }

        private void UnbindShip()
        {
            if (_ship != null) _ship.Collided -= OnShipCollided;
            if (_damage != null) _damage.OnDestroyed -= OnShipDestroyed;
            _ship = null;
            _damage = null;
        }

        private void OnShipCollided(float dv, Vector3 dir)
        {
            // В сюжетной миссии ReactorDeliveryMission.OnShipCollided уже вызывает PlayCollision
            var rdm = ReactorDeliveryMission.Instance;
            if (rdm != null && rdm.isActiveAndEnabled) return;
            HapticFeedbackManager.PlayCollision(dir, dv);
        }

        private void OnShipDestroyed()
        {
            HapticFeedbackManager.PlayShipDestroyed(1f);
        }

        internal void PlayPattern(HapticFeedbackManager.MotorStep[] steps, float intensityMul, bool sendToSdk)
        {
            if (steps == null || steps.Length == 0) return;
            if (_playCoroutine != null) StopCoroutine(_playCoroutine);
            _playCoroutine = StartCoroutine(RunPattern(steps, intensityMul, sendToSdk));
        }

        private IEnumerator RunPattern(HapticFeedbackManager.MotorStep[] steps, float intensityMul, bool sendToSdk)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                HapticFeedbackManager.SendMotorsFrame(steps[i].Motors, steps[i].DurationMs, intensityMul, sendToSdk);
                float waitSec = Mathf.Max(0.05f, steps[i].DurationMs * 0.00085f);
                yield return new WaitForSecondsRealtime(waitSec);
            }
            _playCoroutine = null;
        }

        private void Update()
        {
            if (_ship == null) BindShip();

            // Плавное затухание индикации 40 моторов
            float decay = 140f * Time.unscaledDeltaTime;
            for (int i = 0; i < HapticFeedbackManager.VestMotorCount; i++)
            {
                if (HapticFeedbackManager.CurrentMotors[i] > 0f)
                    HapticFeedbackManager.CurrentMotors[i] = Mathf.Max(0f, HapticFeedbackManager.CurrentMotors[i] - decay);
            }

            // Ивент 2: Включение и непрерывная вибрация форсажа на жилете
            if (_ship != null)
            {
                bool boostNow = _ship.Boost && _ship.EffectiveThrottle > 0.05f && _ship.enabled && !GameMenuManager.IsMenuBlockingFlight;
                if (boostNow && Time.unscaledTime >= _nextBoostTime)
                {
                    float power = !_prevBoost ? 1f : 0.65f;
                    _nextBoostTime = Time.unscaledTime + 0.55f;
                    HapticFeedbackManager.PlayBoostIgnition(power);
                }
                _prevBoost = boostNow;
            }

            // Периодический опрос статуса bHaptics Player при открытом окне
            if (showVisualizer && Time.unscaledTime >= _nextStatusRefresh)
            {
                _nextStatusRefresh = Time.unscaledTime + 1.5f;
                HapticFeedbackManager.RefreshConnectionStatus();
            }

            // Горячие клавиши через New Input System
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f9Key.wasPressedThisFrame) showVisualizer = !showVisualizer;

            bool alt = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
            if (alt)
            {
                if (kb.digit1Key.wasPressedThisFrame) HapticFeedbackManager.PlayCollisionFront(1f);
                else if (kb.digit2Key.wasPressedThisFrame) HapticFeedbackManager.PlayBoostIgnition(1f);
                else if (kb.digit3Key.wasPressedThisFrame) HapticFeedbackManager.PlayReactorOverheat(1f);
                else if (kb.digit4Key.wasPressedThisFrame) HapticFeedbackManager.PlayCoolantPurge(1f);
                else if (kb.digit5Key.wasPressedThisFrame) HapticFeedbackManager.PlayTractorBeamDocking(1f);
                else if (kb.digit6Key.wasPressedThisFrame) HapticFeedbackManager.PlayDockingTouchdown(1f);
                else if (kb.digit7Key.wasPressedThisFrame) HapticFeedbackManager.PlayShipDestroyed(1f);
                else if (kb.digit8Key.wasPressedThisFrame) HapticFeedbackManager.PlayDataCollected(1f);
                else if (kb.digit9Key.wasPressedThisFrame) HapticFeedbackManager.PlayHardBrake(1f);
                else if (kb.digit0Key.wasPressedThisFrame) HapticFeedbackManager.PlayRingPass(1f);
            }
        }

        private void EnsureStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_boxStyle != null) return;

            _boxStyle = new GUIStyle(GUI.skin.box);
            _boxStyle.normal.background = _whiteTex;

            _labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true };
            _labelStyle.normal.textColor = new Color(0.92f, 0.96f, 1f);

            _smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, richText = true };
            _smallStyle.normal.textColor = new Color(0.75f, 0.85f, 0.95f);

            _cellStyle = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _cellStyle.normal.textColor = Color.white;

            _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, fontStyle = FontStyle.Bold };
        }

        private void OnGUI()
        {
            if (!showVisualizer) return;
            EnsureStyles();

            const float w = 470f;
            const float h = 580f;
            float x0 = Screen.width - w - 16f;
            float y0 = 16f;

            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.04f, 0.07f, 0.11f, 0.92f);
            GUI.Box(new Rect(x0, y0, w, h), GUIContent.none, _boxStyle);
            GUI.backgroundColor = prevBg;

            GUILayout.BeginArea(new Rect(x0 + 10f, y0 + 8f, w - 20f, h - 16f));

            // Шапка
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b><color=#38E8FF>bHaptics TactSuit Visualizer</color></b>  <color=#88AABB>(F9 — скрыть)</color>", _labelStyle);
            if (GUILayout.Button("X", _btnStyle, GUILayout.Width(26f))) showVisualizer = false;
            GUILayout.EndHorizontal();

            string playerState = HapticFeedbackManager.PlayerAvailable
                ? "<color=#32FF7E>CONNECTED</color>"
                : "<color=#FF5555>OFFLINE</color>";
            string modeState = HapticFeedbackManager.PortalConfigured
                ? "<color=#38E8FF>Portal Events</color>"
                : "<color=#FFCC44>Direct 40-Motor (без AppId)</color>";
            int libCount = HapticFeedbackManager.Library != null && HapticFeedbackManager.Library.events != null
                ? HapticFeedbackManager.Library.events.Count : 0;

            GUILayout.Label($"Player: {playerState} | Устройств: <b>{HapticFeedbackManager.ConnectedDeviceCount}</b> | Библ.: <b>{libCount}</b>", _smallStyle);
            GUILayout.Label($"Режим: {modeState} | Ивент: <b>{HapticFeedbackManager.LastEventName}</b> ({HapticFeedbackManager.LastIntensity:0.00})", _smallStyle);

            GUILayout.Space(6f);

            // Сетки 4x5: Перед и Спина
            GUILayout.BeginHorizontal();
            DrawVestGrid("FRONT (0..19)", 0);
            GUILayout.Space(16f);
            DrawVestGrid("BACK (20..39)", 20);
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label("<b>Тест 10 ивентов</b> <color=#88AABB>(или Alt + 1..9, 0)</color>:", _smallStyle);

            // 1. Удары с 4 сторон
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1. Удар Перед", _btnStyle)) HapticFeedbackManager.PlayCollisionFront(1f);
            if (GUILayout.Button("Спина", _btnStyle, GUILayout.Width(64f))) HapticFeedbackManager.PlayCollisionBack(1f);
            if (GUILayout.Button("Лево", _btnStyle, GUILayout.Width(60f))) HapticFeedbackManager.PlayCollisionLeft(1f);
            if (GUILayout.Button("Право", _btnStyle, GUILayout.Width(60f))) HapticFeedbackManager.PlayCollisionRight(1f);
            GUILayout.EndHorizontal();

            // 2..3
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("2. Форсаж (Boost)", _btnStyle)) HapticFeedbackManager.PlayBoostIgnition(1f);
            if (GUILayout.Button("3. Перегрев реактора", _btnStyle)) HapticFeedbackManager.PlayReactorOverheat(1f);
            GUILayout.EndHorizontal();

            // 4..5
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("4. Продувка хладагента", _btnStyle)) HapticFeedbackManager.PlayCoolantPurge(1f);
            if (GUILayout.Button("5. Луч стыковки", _btnStyle)) HapticFeedbackManager.PlayTractorBeamDocking(1f);
            GUILayout.EndHorizontal();

            // 6..7
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("6. Касание палубы", _btnStyle)) HapticFeedbackManager.PlayDockingTouchdown(1f);
            if (GUILayout.Button("7. Разрушение корабля", _btnStyle)) HapticFeedbackManager.PlayShipDestroyed(1f);
            GUILayout.EndHorizontal();

            // 8..10
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("8. Сбор маяка данных", _btnStyle)) HapticFeedbackManager.PlayDataCollected(1f);
            if (GUILayout.Button("9. Резкое торможение", _btnStyle)) HapticFeedbackManager.PlayHardBrake(1f);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("0. Пролёт кольца / Материализация кабины", _btnStyle)) HapticFeedbackManager.PlayRingPass(1f);

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            HapticFeedbackManager.LogEventsToConsole = GUILayout.Toggle(HapticFeedbackManager.LogEventsToConsole, " Лог в Console");
            if (GUILayout.Button("Обновить Player", _btnStyle, GUILayout.Width(130f))) HapticFeedbackManager.RefreshConnectionStatus();
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.Label("<b>Последние события:</b>", _smallStyle);
            int maxLog = Mathf.Min(4, HapticFeedbackManager.EventHistory.Count);
            for (int i = 0; i < maxLog; i++)
            {
                GUILayout.Label(HapticFeedbackManager.EventHistory[i], _smallStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawVestGrid(string title, int offset)
        {
            GUILayout.BeginVertical(GUILayout.Width(212f));
            GUILayout.Label($"<b>{title}</b>", _smallStyle);
            for (int r = 0; r < 5; r++)
            {
                GUILayout.BeginHorizontal();
                for (int c = 0; c < 4; c++)
                {
                    int idx = offset + r * 4 + c;
                    float v = HapticFeedbackManager.CurrentMotors[idx];
                    float t = Mathf.Clamp01(v / 100f);

                    Color col = t < 0.02f
                        ? new Color(0.11f, 0.16f, 0.23f, 1f)
                        : t < 0.5f
                            ? Color.Lerp(new Color(0.12f, 0.65f, 0.85f), new Color(1f, 0.72f, 0.14f), t * 2f)
                            : Color.Lerp(new Color(1f, 0.72f, 0.14f), new Color(1f, 0.22f, 0.25f), (t - 0.5f) * 2f);

                    Color oldBg = GUI.backgroundColor;
                    GUI.backgroundColor = col;
                    GUILayout.Box(v >= 1f ? $"{Mathf.RoundToInt(v)}" : "", _cellStyle, GUILayout.Width(48f), GUILayout.Height(28f));
                    GUI.backgroundColor = oldBg;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
    }
}
