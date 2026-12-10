using UnityEngine;

namespace SpaceVR
{
    /// <summary>
    /// Звук старого корабля — синтез в реальном времени, без аудиофайлов.
    ///  • двигатель: низкое «рычание» из гармоник с неровными тактами (не шум), суббас, тихий подвывающий подшипник турбины;
    ///  • дребезг обшивки на оборотах, скрипы и стоны корпуса (чаще при повреждениях);
    ///  • форсаж — низкий рёв с потрескиванием; маневровые — короткие пшики при движении рулём;
    ///  • поломки: двигатель чихает и хлопает, гудит электрика при сбое питания, тревога;
    ///  • удары — глухой удар + звон металла.
    /// </summary>
    [RequireComponent(typeof(ShipFlightController))]
    public class EngineAudio : MonoBehaviour
    {
        public static EngineAudio Instance { get; private set; }

        [Range(0f, 1f)] public float masterVolume = 0.8f;
        [Range(0f, 1f)] public float engineVolume = 0.9f;
        [Range(0f, 1f)] public float turbineWhine = 0.25f;
        [Range(0f, 1f)] public float hullCreaks = 0.6f;
        [Range(0f, 1f)] public float thrusterPuffs = 0.5f;
        [Header("CC0-сэмплы Kenney и OpenGameArt")]
        [Range(0f, 1f)] public float sampleEngineVolume = 0.35f;
        [Range(0f, 1f)] public float sampleBoostVolume = 0.72f;
        [Range(0f, 1f)] public float tractorVolume = 0.65f;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
        [Header("Фоновая sci-fi музыка (CC0)")]
        [Range(0f, 1f)] public float musicVolume = 0.28f;
        [Range(0f, 1f)] public float menuMusicDucking = 0.72f;
        public float musicFadeSpeed = 0.6f;
        public int LoadedClipCount { get; private set; }
        public bool TractorAudioPlaying => _tractorSrc != null && _tractorSrc.isPlaying;
        public float EngineSampleVolume => _engineSampleSrc != null ? _engineSampleSrc.volume : 0f;
        public bool BoostAudioPlaying => _boostSampleSrc != null && _boostSampleSrc.isPlaying;
        public float BoostSampleVolume => _boostSampleSrc != null ? _boostSampleSrc.volume : 0f;
        public bool MusicClipLoaded => _musicClip != null;
        public bool MusicAudioPlaying => _musicSrc != null && _musicSrc.isPlaying;
        public float MusicCurrentVolume => _musicSrc != null ? _musicSrc.volume : 0f;
        public bool ShipAudioActive { get; private set; }

        private ShipFlightController _ship;
        private ShipDamage _damage;
        private AudioSource _synthSrc, _sfx, _engineSampleSrc, _boostSampleSrc, _tractorSrc, _musicSrc;
        private AudioClip _hit, _heavyHit, _ring, _alarm, _beep, _purge, _tractor;
        private AudioClip _engineLoop, _boostLoop, _dockLock, _success, _uiClick, _uiBack, _musicClip;
        private EngineSynth _synth;
        private float _alarmNext;
        private float _boostEngageT;
        private Vector3 _prevInput;
        private bool _prevBoost;

        private void Awake()
        {
            Instance = this;
            _ship = GetComponent<ShipFlightController>();
            _damage = GetComponent<ShipDamage>();

            var go = new GameObject("Audio Engine Synth");
            go.transform.SetParent(transform, false);
            _synthSrc = go.AddComponent<AudioSource>();
            _synthSrc.clip = AudioClip.Create("Silence", 1024, 1, AudioSettings.outputSampleRate, false);   // нули: звук целиком из синтезатора
            _synthSrc.loop = true; _synthSrc.spatialBlend = 0f; _synthSrc.playOnAwake = false;
            _synth = go.AddComponent<EngineSynth>();
            _synth.master = 0f;
            _synth.engineOn = 0f;
            _synthSrc.Play();

            var sfxGo = new GameObject("Audio SFX");
            sfxGo.transform.SetParent(transform, false);
            _sfx = sfxGo.AddComponent<AudioSource>();
            _sfx.spatialBlend = 0f; _sfx.playOnAwake = false;

            _engineLoop = LoadClip("spaceEngineLow_000");
            _boostLoop = LoadClip("jet_afterburner_boost");
            _hit = LoadClip("impactMetal_002") ?? MakeHit();
            _heavyHit = LoadClip("lowFrequency_explosion_000");
            _ring = LoadClip("confirmation_001") ?? MakeChime();
            _alarm = LoadClip("error_002") ?? MakeAlarm();
            _beep = LoadClip("tick_001") ?? MakeBeep();
            _purge = LoadClip("thrusterFire_004") ?? MakePurge();
            _tractor = LoadClip("forceField_000") ?? MakeTractor();
            _dockLock = LoadClip("doorClose_001");
            _success = LoadClip("confirmation_004");
            _uiClick = LoadClip("click_001");
            _uiBack = LoadClip("back_001");
            _musicClip = LoadClip("Music/space_ambient_out_there");

            _engineSampleSrc = MakeLoop("Audio Engine CC0", _engineLoop);
            _boostSampleSrc = MakeLoop("Audio Boost CC0", _boostLoop);
            if (_boostSampleSrc != null) _boostSampleSrc.Stop();
            _tractorSrc = MakeLoop("Audio Tractor CC0", _tractor);
            _musicSrc = MakeLoop("Audio Music CC0", _musicClip);
            if (_musicSrc != null) _musicSrc.priority = 64;
        }

        private AudioClip LoadClip(string clipName)
        {
            var clip = Resources.Load<AudioClip>("SpaceVR/Audio/" + clipName);
            if (clip != null)
            {
                LoadedClipCount++;
                return clip;
            }
            Debug.LogWarning("[SpaceVR Audio] Не найден CC0-клип: " + clipName);
            return null;
        }

        private AudioSource MakeLoop(string objectName, AudioClip clip)
        {
            if (clip == null) return null;
            var go = new GameObject(objectName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.Play();
            return source;
        }

        private void OnEnable()
        {
            _ship.Collided += OnHit;
        }

        private void OnDisable()
        {
            _ship.Collided -= OnHit;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            bool dead = _damage != null && _damage.Destroyed;
            float dmg = _damage != null ? 1f - _damage.Hull01 : 0f;
            float engine = 1f;
            if (dead) engine = 0f;
            bool controllable = _ship != null && _ship.enabled && !dead;
            bool menuOpen = GameMenuManager.IsMenuBlockingFlight;
            bool inIntroVoid = IntroTransitionController.Instance != null &&
                (IntroTransitionController.Instance.IsInBlackVoid || IntroTransitionController.Instance.IsInitializing);
            bool shipAudioActive = controllable && !menuOpen && !inIntroVoid;
            ShipAudioActive = shipAudioActive;

            float throttle = shipAudioActive ? _ship.EffectiveThrottle : 0f;
            float speed01 = _ship != null ? Mathf.Clamp01(_ship.Speed / Mathf.Max(1f, _ship.maxSpeed)) : 0f;
            bool boost = shipAudioActive && _ship.Boost && throttle > 0.1f;

            var s = _synth;
            if (shipAudioActive)
            {
                s.master = masterVolume;
                s.engineVol = engineVolume;
                s.whineVol = turbineWhine;
                s.creakVol = hullCreaks;
                s.throttle = throttle;
                s.speed01 = speed01;
                s.boost = boost ? 0.25f : 0f;
                s.engineOn = engine;
                s.damage = dmg;
                s.shake = 0.15f + 0.35f * throttle + 0.4f * dmg;
                s.buzz = 0f;
            }
            else
            {
                s.master = 0f;
                s.engineVol = 0f;
                s.whineVol = 0f;
                s.creakVol = 0f;
                s.throttle = 0f;
                s.speed01 = 0f;
                s.boost = 0f;
                s.engineOn = 0f;
                s.damage = 0f;
                s.shake = 0f;
                s.buzz = 0f;
            }

            // CC0-сэмплы дополняют синтезированный звук и не заменяют старые системные эффекты.
            if (_engineSampleSrc != null)
            {
                float target = shipAudioActive ? masterVolume * engineVolume * sampleEngineVolume * (0.25f + 0.75f * throttle) * engine : 0f;
                float fadeRate = shipAudioActive ? 0.8f : 3.0f;
                _engineSampleSrc.volume = Mathf.MoveTowards(_engineSampleSrc.volume, target, Time.unscaledDeltaTime * fadeRate);
                _engineSampleSrc.pitch = 0.78f + throttle * 0.32f + speed01 * 0.18f;
            }
            if (_boostSampleSrc != null)
            {
                if (boost && !_boostSampleSrc.isPlaying)
                {
                    _boostSampleSrc.time = 0f;
                    _boostSampleSrc.Play();
                }
                _boostEngageT = Mathf.MoveTowards(_boostEngageT, boost ? 1f : 0f, Time.unscaledDeltaTime * (boost ? 1.4f : 2.0f));
                float target = boost ? Mathf.Clamp01(masterVolume * engineVolume * sampleBoostVolume) : 0f;
                float fadeRate = boost ? 2.2f : (shipAudioActive ? 1.6f : 3.0f);
                _boostSampleSrc.volume = Mathf.MoveTowards(_boostSampleSrc.volume, target, Time.unscaledDeltaTime * fadeRate);
                _boostSampleSrc.pitch = Mathf.Lerp(0.84f, 1.06f, _boostEngageT) + speed01 * 0.14f;
                if (!boost && _boostSampleSrc.isPlaying && _boostSampleSrc.volume <= 0.001f)
                    _boostSampleSrc.Stop();
            }
            _prevBoost = boost;

            if (_musicSrc != null)
            {
                float contextScale = dead ? 0.35f : (menuOpen ? menuMusicDucking : 1f);
                float targetMusic = Mathf.Clamp01(masterVolume * musicVolume * contextScale);
                _musicSrc.volume = Mathf.MoveTowards(_musicSrc.volume, targetMusic, Time.unscaledDeltaTime * musicFadeSpeed);
            }

            if (shipAudioActive)
            {
                // маневровые: пшик при начале движения рулём по любой оси
                var input = new Vector3(_ship.Pitch, _ship.Yaw, _ship.Roll);
                for (int i = 0; i < 3; i++)
                    if (Mathf.Abs(input[i]) > 0.25f && Mathf.Abs(_prevInput[i]) <= 0.25f) s.Puff(thrusterPuffs * (0.6f + 0.4f * Mathf.Abs(input[i])));
                _prevInput = input;

                // тревога: поломка или низкая прочность
                bool low = _damage != null && !dead && _damage.Hull01 < 0.3f;
                if (low && Time.time >= _alarmNext)
                {
                    _alarmNext = Time.time + 2.4f;
                    PlaySound(_beep, masterVolume * sfxVolume * 0.3f);
                }
            }
            else
            {
                _prevInput = Vector3.zero;
            }
        }

        private void OnHit(float dv, Vector3 dir)
        {
            float v = Mathf.Clamp01(dv / 15f);
            PlaySound(_hit, masterVolume * sfxVolume * (0.3f + 0.7f * v), Random.Range(0.85f, 1.1f));
            if (v > 0.55f) PlaySound(_heavyHit, masterVolume * sfxVolume * v * 0.7f);
            _synth.Creak(0.6f + 0.4f * v);
        }

        private void OnBackfire() => _synth.Bang(0.8f);

        private void PlaySound(AudioClip clip, float volume, float pitch = 1f)
        {
            if (_sfx == null || clip == null || volume <= 0f) return;
            _sfx.pitch = pitch;
            _sfx.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void PlayRing() => PlaySound(_ring, masterVolume * sfxVolume * 0.6f);
        public void PlayDataTick(float progress01) => PlaySound(_beep, masterVolume * sfxVolume * 0.32f, Mathf.Lerp(0.85f, 1.35f, Mathf.Clamp01(progress01)));
        public void PlayCoolantPurge() => PlaySound(_purge, masterVolume * sfxVolume * 0.65f);
        public void PlayBrakeBurst(float intensity = 0.8f)
        {
            if (!ShipAudioActive) return;
            float k = Mathf.Clamp01(intensity);
            PlaySound(_purge, masterVolume * sfxVolume * (0.35f + 0.4f * k), Mathf.Lerp(0.68f, 0.84f, k));
            if (_synth != null) _synth.Puff(0.75f * k);
        }
        public void PlayDockingTouchdown() => PlaySound(_dockLock, masterVolume * sfxVolume * 0.8f);
        public void PlayMissionSuccess() => PlaySound(_success, masterVolume * sfxVolume * 0.85f);
        public void PlayUiClick() => PlaySound(_uiClick, masterVolume * sfxVolume * 0.55f);
        public void PlayUiMove() => PlaySound(_beep, masterVolume * sfxVolume * 0.25f);
        public void PlayUiBack() => PlaySound(_uiBack, masterVolume * sfxVolume * 0.55f);

        public void PlayTractorHum()
        {
            if (_tractorSrc == null) return;
            if (!_tractorSrc.isPlaying) _tractorSrc.Play();
            _tractorSrc.volume = Mathf.Clamp01(masterVolume * tractorVolume);
        }

        public void StopTractorHum()
        {
            if (_tractorSrc == null) return;
            _tractorSrc.volume = 0f;
            _tractorSrc.Stop();
        }

        // ---------- готовые клипы ----------
        private static int Rate => AudioSettings.outputSampleRate;

        private static AudioClip MakeHit()
        {
            int r = Rate, n = (int)(r * 1.4f);
            var d = new float[n];
            var rnd = new System.Random(3);
            float lp = 0f;
            float[] f = { 173f, 411f, 687f, 1129f, 1660f };
            float[] a = { 0.5f, 0.35f, 0.25f, 0.15f, 0.1f };
            float[] dec = { 2.5f, 3.5f, 5f, 7f, 9f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                lp += (((float)rnd.NextDouble() * 2f - 1f) - lp) * 0.08f;
                float thud = Mathf.Sin(2 * Mathf.PI * (65f - 25f * t) * t) * Mathf.Exp(-t * 7f);
                float metal = 0f;
                for (int k = 0; k < f.Length; k++) metal += a[k] * Mathf.Sin(2 * Mathf.PI * f[k] * t) * Mathf.Exp(-t * dec[k]);
                d[i] = (0.9f * thud + 0.6f * lp * Mathf.Exp(-t * 12f) + 0.45f * metal) * 0.8f;
            }
            var c = AudioClip.Create("Hit", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeAlarm()
        {
            // двухтональный «клаксон» старого корабля
            int r = Rate, n = (int)(r * 0.7f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                float f = t < 0.35f ? 587f : 440f;
                float env = Mathf.Clamp01(t * 80f) * Mathf.Clamp01((0.7f - t) * 40f) * (t % 0.35f < 0.3f ? 1f : 0.2f);
                float s = Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * 2 * f * t) + 0.15f * Mathf.Sin(2 * Mathf.PI * 3 * f * t);
                d[i] = s * env * 0.35f;
            }
            var c = AudioClip.Create("Alarm", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeBeep()
        {
            int r = Rate, n = (int)(r * 0.25f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                d[i] = 0.3f * Mathf.Sin(2 * Mathf.PI * 880f * t) * Mathf.Clamp01(t * 200f) * Mathf.Exp(-t * 10f);
            }
            var c = AudioClip.Create("Beep", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeChime()
        {
            int r = Rate, n = (int)(r * 0.6f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                float f = t < 0.12f ? 660f : 990f;
                d[i] = 0.4f * Mathf.Sin(2 * Mathf.PI * f * t) * Mathf.Exp(-t * 5f) * Mathf.Clamp01(t * 300f);
            }
            var c = AudioClip.Create("Chime", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakePurge()
        {
            // криогенный сброс давления: шипящий поток + короткий щелчок клапана
            int r = Rate, n = (int)(r * 1.1f);
            var d = new float[n];
            var rnd = new System.Random(17);
            float lp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                float noise = (float)rnd.NextDouble() * 2f - 1f;
                lp += (noise - lp) * 0.25f;
                float hp = lp - prev;
                prev = lp;
                float env = Mathf.Clamp01(t * 25f) * Mathf.Exp(-t * 2.4f);
                float click = Mathf.Sin(2 * Mathf.PI * 240f * t) * Mathf.Exp(-t * 45f);
                d[i] = (hp * 0.75f + click * 0.35f) * env * 0.65f;
            }
            var c = AudioClip.Create("Purge", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }

        private static AudioClip MakeTractor()
        {
            // нарастающий низкочастотный резонанс втягивающего луча
            int r = Rate, n = (int)(r * 1.6f);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / r;
                float f = Mathf.Lerp(72f, 144f, t / 1.6f);
                float s = Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 1.5f * t) * 0.25f;
                float env = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((1.6f - t) * 2.5f);
                d[i] = s * env * 0.45f;
            }
            var c = AudioClip.Create("Tractor", n, 1, r, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
