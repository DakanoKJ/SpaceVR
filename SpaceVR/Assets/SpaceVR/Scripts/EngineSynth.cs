using UnityEngine;

namespace SpaceVR
{
    // =====================================================================
    // Синтезатор (аудиопоток). Параметры пишутся из Update, читаются в OnAudioFilterRead.
    // =====================================================================
    /// <summary>Синтезатор звука корабля (аудиопоток). Параметры задаёт EngineAudio.</summary>
    public class EngineSynth : MonoBehaviour
    {
        public int rate = 48000;
        public volatile float master = 0.8f, engineVol = 0.9f, whineVol = 0.25f, creakVol = 0.6f;
        public volatile float throttle, speed01, boost, engineOn = 1f, damage, shake, buzz;
        private volatile float _puffReq, _bangReq, _creakReq;

        public void Puff(float a) => _puffReq = Mathf.Max(_puffReq, a);
        public void Bang(float a) => _bangReq = Mathf.Max(_bangReq, a);
        public void Creak(float a) => _creakReq = Mathf.Max(_creakReq, a);

        // состояние
        private uint _rng = 0x9E3779B9u;
        private float _rpm = 0.15f, _on = 1f, _boost;
        private double _ph0, _phSub, _phW1, _phW2, _phVib, _phBuzz, _phLfo;
        private float _cycleAmp = 1f;
        private float _lpEng, _lpEng2, _lpRoar, _lpRoar2, _brown, _hpPuff, _lpPuff, _lpBuzz;
        private Reso _rattle, _clank, _bangR, _crackle;
        private float _puffEnv, _bangEnv;
        private float _creakT = -1f, _creakLen, _creakF, _creakAmp, _creakNext = 4f, _time;
        private double _phCreak, _phCreak2;

        private struct Reso   // двухполюсный резонатор: импульс → затухающий «звон»
        {
            private float _y1, _y2, _a1, _a2;
            public void Set(float f, float decay, int rate)
            {
                float r = Mathf.Exp(-1f / (decay * rate));
                _a1 = 2f * r * Mathf.Cos(2f * Mathf.PI * f / rate);
                _a2 = -r * r;
            }
            public float Tick(float x) { float y = x + _a1 * _y1 + _a2 * _y2; _y2 = _y1; _y1 = y; return y; }
        }

        private void Awake()
        {
            rate = AudioSettings.outputSampleRate;
            _rattle.Set(930f, 0.025f, rate);
            _clank.Set(1730f, 0.04f, rate);
            _bangR.Set(70f, 0.09f, rate);
            _crackle.Set(260f, 0.02f, rate);
        }

        private float Rnd() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / 16777216f; }
        private float Rnd2() => Rnd() * 2f - 1f;
        private static float Lp(ref float s, float x, float k) { s += (x - s) * k; return s; }
        private float K(float hz) => 1f - Mathf.Exp(-2f * Mathf.PI * hz / rate);

        private void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / rate;
            int n = data.Length / channels;

            // запросы событий
            if (_puffReq > 0f) { _puffEnv = Mathf.Max(_puffEnv, _puffReq); _puffReq = 0f; }
            if (_bangReq > 0f) { _bangEnv = _bangReq; _bangReq = 0f; _bangKick = true; }
            if (_creakReq > 0f) { StartCreak(_creakReq); _creakReq = 0f; }

            float thr = throttle, sp = speed01, on = engineOn, dmg = damage, sh = shake, bz = buzz;
            float targetRpm = Mathf.Clamp01(0.18f + 0.72f * thr + 0.1f * sp) + 0.2f * boost;

            for (int i = 0; i < n; i++)
            {
                _time += dt;
                _rpm += (targetRpm - _rpm) * 1.6f * dt;          // инерция оборотов
                _on += (on - _on) * (on > _on ? 25f : 60f) * dt;  // глохнет резко, подхватывает чуть мягче
                _boost += (boost - _boost) * 3f * dt;

                // ---------- двигатель: гармоники неровных тактов ----------
                float f0 = 26f + 42f * _rpm;
                _ph0 += f0 * dt;
                if (_ph0 >= 1.0) { _ph0 -= 1.0; _cycleAmp = 1f + Rnd2() * (0.18f + 0.35f * dmg); }   // «хромающий» такт старого мотора
                float p = (float)(_ph0 * 2.0 * System.Math.PI);
                float eng = Mathf.Sin(p) + 0.65f * Mathf.Sin(2f * p + 0.3f) + 0.42f * Mathf.Sin(3f * p + 1.1f)
                          + 0.25f * Mathf.Sin(4f * p + 0.5f) + 0.14f * Mathf.Sin(6f * p);
                eng *= _cycleAmp;
                eng = Lp(ref _lpEng, eng, K(180f + 520f * _rpm));
                eng = Lp(ref _lpEng2, eng, K(220f + 600f * _rpm));
                _phSub += f0 * 0.5f * dt; if (_phSub >= 1.0) _phSub -= 1.0;
                float sub = Mathf.Sin((float)(_phSub * 2.0 * System.Math.PI));
                // низкий «грохот»: коричневый шум, срезанный ниже 120 Гц (не шипит)
                _brown = Mathf.Clamp(_brown + Rnd2() * 0.02f, -1f, 1f) * 0.998f;
                float rumble = Lp(ref _lpRoar2, _brown, K(90f + 60f * _rpm));
                float engOut = (0.55f * eng + 0.45f * sub + 1.6f * rumble) * (0.35f + 0.65f * _rpm) * _on;

                // ---------- турбина: тихий подвывающий подшипник ----------
                _phVib += 4.3f * dt; if (_phVib >= 1.0) _phVib -= 1.0;
                float vib = 1f + (0.004f + 0.01f * dmg) * Mathf.Sin((float)(_phVib * 6.283));
                float fw = (380f + 950f * _rpm) * vib;
                _phW1 += fw * dt; if (_phW1 >= 1.0) _phW1 -= 1.0;
                _phW2 += fw * 1.012f * dt; if (_phW2 >= 1.0) _phW2 -= 1.0;
                float whine = (Mathf.Sin((float)(_phW1 * 6.283)) + 0.6f * Mathf.Sin((float)(_phW2 * 6.283))) * 0.5f;
                whine *= whineVol * 0.12f * (0.3f + 0.7f * _rpm) * _on;

                // ---------- дребезг обшивки ----------
                float rattleRate = (6f + 30f * _rpm) * (0.3f + sh + dmg);
                float imp = Rnd() < rattleRate * dt ? Rnd2() : 0f;
                float rat = (_rattle.Tick(imp) * 0.06f + _clank.Tick(Rnd() < rattleRate * 0.3f * dt ? Rnd2() : 0f) * 0.03f) * (0.4f + _rpm);

                // ---------- форсаж: низкий рёв + треск ----------
                float roar = Lp(ref _lpRoar, Rnd2(), K(320f));
                float crack = _crackle.Tick(Rnd() < 40f * dt ? Rnd2() : 0f) * 0.15f;
                float boostOut = (roar * 0.9f + crack) * _boost * _on;

                // ---------- пшик маневрового ----------
                float puff = 0f;
                if (_puffEnv > 0.001f)
                {
                    float w = Rnd2();
                    float hp = w - Lp(ref _hpPuff, w, K(900f));          // убрать низ
                    puff = Lp(ref _lpPuff, hp, K(3500f)) * _puffEnv * 0.5f;
                    _puffEnv *= 1f - 9f * dt;
                }

                // ---------- хлопок (двигатель схватился после провала) ----------
                float bang = _bangR.Tick(_bangKick ? 1.5f : 0f) * 0.25f * _bangEnv;
                if (_bangKick) _bangKick = false;
                bang += Lp(ref _lpBuzz, Rnd2(), K(600f)) * _bangEnv * 0.4f;
                _bangEnv *= 1f - 14f * dt;

                // ---------- гудение электрики при сбое питания ----------
                _phBuzz += 100f * dt; if (_phBuzz >= 1.0) _phBuzz -= 1.0;
                float bzz = (_phBuzz < 0.5 ? 1f : -1f) * 0.035f * bz;

                // ---------- стоны корпуса ----------
                if (_creakT < 0f && _time >= _creakNext) StartCreak(0.4f + 0.4f * dmg);
                float creak = 0f;
                if (_creakT >= 0f)
                {
                    _creakT += dt;
                    float u = _creakT / _creakLen;
                    if (u >= 1f) { _creakT = -1f; _creakNext = _time + Mathf.Lerp(14f, 5f, dmg) + Rnd() * 10f; }
                    else
                    {
                        float env = Mathf.Sin(Mathf.PI * u) * (0.7f + 0.3f * Mathf.Sin(_time * 37f));
                        float f = _creakF * (1f - 0.25f * u);
                        _phCreak += f * dt; _phCreak2 += f * 2.71f * dt;
                        float c = Mathf.Sin((float)(_phCreak * 6.283)) + 0.5f * Mathf.Sin((float)(_phCreak2 * 6.283));
                        c += (Rnd() < 60f * dt ? Rnd2() : 0f);           // трение — мелкие щелчки
                        creak = c * env * _creakAmp * creakVol * 0.12f;
                    }
                }

                float mix = engOut * engineVol * 0.5f + whine + rat + boostOut * 0.3f + puff + bang + bzz + creak;
                mix = (float)System.Math.Tanh(mix * 1.2f) * master;

                int o = i * channels;
                for (int c = 0; c < channels; c++) data[o + c] += mix;
            }
        }

        private bool _bangKick;

        private void StartCreak(float amp)
        {
            _creakT = 0f;
            _creakLen = 0.8f + Rnd() * 1.4f;
            _creakF = 45f + Rnd() * 70f;
            _creakAmp = amp;
        }
    }
}
