using UnityEngine;

namespace SpaceVR
{
    public partial class GameMenuManager
    {
        // =========================================================================
        // ПЕРЕКЛЮЧАТЕЛИ НАСТРОЕК И КАЛИБРОВКА (С СОХРАНЕНИЕМ В PLAYERPREFS)
        // =========================================================================

        public void ToggleInvertPitch()
        {
            if (_thrustmaster != null) _thrustmaster.invertPitch = !_thrustmaster.invertPitch;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ToggleInvertRoll()
        {
            if (_thrustmaster != null) _thrustmaster.invertRoll = !_thrustmaster.invertRoll;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ToggleInvertYaw()
        {
            if (_thrustmaster != null) _thrustmaster.invertYaw = !_thrustmaster.invertYaw;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleSensitivity()
        {
            if (_thrustmaster == null) return;
            if (_thrustmaster.pitchSensitivity < 0.85f) _thrustmaster.pitchSensitivity = 1.0f;
            else if (_thrustmaster.pitchSensitivity < 1.2f) _thrustmaster.pitchSensitivity = 1.3f;
            else if (_thrustmaster.pitchSensitivity < 1.5f) _thrustmaster.pitchSensitivity = 1.6f;
            else _thrustmaster.pitchSensitivity = 0.7f;
            _thrustmaster.rollSensitivity = _thrustmaster.pitchSensitivity;
            _thrustmaster.yawSensitivity = _thrustmaster.pitchSensitivity;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleDeadzone()
        {
            if (_thrustmaster == null) return;
            if (_thrustmaster.deadzone < 0.03f) _thrustmaster.deadzone = 0.04f;
            else if (_thrustmaster.deadzone < 0.06f) _thrustmaster.deadzone = 0.08f;
            else if (_thrustmaster.deadzone < 0.10f) _thrustmaster.deadzone = 0.12f;
            else _thrustmaster.deadzone = 0.02f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Cycle4DofIntensity()
        {
            if (_platform == null) return;
            if (_platform.intensity < 0.1f) _platform.intensity = 0.35f;
            else if (_platform.intensity < 0.55f) _platform.intensity = 0.70f;
            else if (_platform.intensity < 0.85f) _platform.intensity = 1.00f;
            else _platform.intensity = 0.0f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Toggle4DofInvertPitch()
        {
            if (_platform != null) _platform.invertPitch = !_platform.invertPitch;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void Toggle4DofInvertRoll()
        {
            if (_platform != null) _platform.invertRoll = !_platform.invertRoll;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleAudioVolume()
        {
            if (_audio == null) return;
            if (_audio.masterVolume < 0.1f) _audio.masterVolume = 0.4f;
            else if (_audio.masterVolume < 0.6f) _audio.masterVolume = 0.8f;
            else if (_audio.masterVolume < 0.9f) _audio.masterVolume = 1.0f;
            else _audio.masterVolume = 0.0f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void CycleBrightness()
        {
            if (_lighting == null) return;
            if (_lighting.brightness < 0.7f) _lighting.brightness = 1.0f;
            else if (_lighting.brightness < 1.3f) _lighting.brightness = 1.6f;
            else _lighting.brightness = 0.5f;
            SaveSettings(); UpdateSettingsLabels();
        }

        public void ResetCalibrationDefaults()
        {
            if (_thrustmaster != null)
            {
                _thrustmaster.invertPitch = false;
                _thrustmaster.invertRoll = false;
                _thrustmaster.invertYaw = false;
                _thrustmaster.pitchSensitivity = 1.0f;
                _thrustmaster.rollSensitivity = 1.0f;
                _thrustmaster.yawSensitivity = 1.0f;
                _thrustmaster.deadzone = 0.04f;
            }
            if (_platform != null)
            {
                _platform.intensity = 0.7f;
                _platform.invertPitch = false;
                _platform.invertRoll = false;
            }
            if (_audio != null) _audio.masterVolume = 0.8f;
            if (_lighting != null) _lighting.brightness = 1.0f;
            SaveSettings();
            UpdateSettingsLabels();
        }

        private void LoadSettings()
        {
            if (_thrustmaster != null)
            {
                _thrustmaster.invertPitch = PlayerPrefs.GetInt("SV_InvertPitch", _thrustmaster.invertPitch ? 1 : 0) == 1;
                _thrustmaster.invertRoll = PlayerPrefs.GetInt("SV_InvertRoll", _thrustmaster.invertRoll ? 1 : 0) == 1;
                _thrustmaster.invertYaw = PlayerPrefs.GetInt("SV_InvertYaw", _thrustmaster.invertYaw ? 1 : 0) == 1;
                float s = PlayerPrefs.GetFloat("SV_TmSens", _thrustmaster.pitchSensitivity);
                _thrustmaster.pitchSensitivity = _thrustmaster.rollSensitivity = _thrustmaster.yawSensitivity = s;
                _thrustmaster.deadzone = PlayerPrefs.GetFloat("SV_TmDeadzone", _thrustmaster.deadzone);
            }
            if (_platform != null)
            {
                _platform.intensity = PlayerPrefs.GetFloat("SV_4DofIntensity", _platform.intensity);
                _platform.invertPitch = PlayerPrefs.GetInt("SV_4DofInvertPitch", _platform.invertPitch ? 1 : 0) == 1;
                _platform.invertRoll = PlayerPrefs.GetInt("SV_4DofInvertRoll", _platform.invertRoll ? 1 : 0) == 1;
            }
            if (_audio != null)
                _audio.masterVolume = PlayerPrefs.GetFloat("SV_MasterVol", _audio.masterVolume);
            if (_lighting != null)
                _lighting.brightness = PlayerPrefs.GetFloat("SV_Brightness", _lighting.brightness);
        }

        private void SaveSettings()
        {
            if (_thrustmaster != null)
            {
                PlayerPrefs.SetInt("SV_InvertPitch", _thrustmaster.invertPitch ? 1 : 0);
                PlayerPrefs.SetInt("SV_InvertRoll", _thrustmaster.invertRoll ? 1 : 0);
                PlayerPrefs.SetInt("SV_InvertYaw", _thrustmaster.invertYaw ? 1 : 0);
                PlayerPrefs.SetFloat("SV_TmSens", _thrustmaster.pitchSensitivity);
                PlayerPrefs.SetFloat("SV_TmDeadzone", _thrustmaster.deadzone);
            }
            if (_platform != null)
            {
                PlayerPrefs.SetFloat("SV_4DofIntensity", _platform.intensity);
                PlayerPrefs.SetInt("SV_4DofInvertPitch", _platform.invertPitch ? 1 : 0);
                PlayerPrefs.SetInt("SV_4DofInvertRoll", _platform.invertRoll ? 1 : 0);
            }
            if (_audio != null) PlayerPrefs.SetFloat("SV_MasterVol", _audio.masterVolume);
            if (_lighting != null) PlayerPrefs.SetFloat("SV_Brightness", _lighting.brightness);
            PlayerPrefs.Save();
        }

        public void RecenterVR()
        {
            MozaShipInput.RecenterHeadset();
            if (ship != null) ship.ResetOrientation();
        }

        private void UpdateLiveMonitor()
        {
            string dev = InputManager.GetCurrentDevice();
            float p = 0f, r = 0f, y = 0f, thr = 0f;
            if (dev == "THRUSTMASTER" && _thrustmaster != null)
            {
                p = _thrustmaster.pitch; r = _thrustmaster.roll; y = _thrustmaster.yaw; thr = _thrustmaster.ThrottlePedal;
            }
            else if (dev == "MOZA" && _moza != null)
            {
                p = _moza.pitch; r = _moza.roll; y = _moza.yaw; thr = _moza.ThrottlePedal;
            }
            else if (ship != null)
            {
                p = ship.Pitch; r = ship.Roll; y = ship.Yaw; thr = ship.EffectiveThrottle;
            }
            _txtLiveMonitor.text = $"УСТРОЙСТВО: <color=#26D6FF><b>{dev}</b></color>   |   ТАНГ {p:+0.00;-0.00; 0.00}   КРЕН {r:+0.00;-0.00; 0.00}   РЫСК {y:+0.00;-0.00; 0.00}   ТЯГА {Mathf.RoundToInt(thr * 100f)}%";
        }

        private void UpdateSettingsLabels()
        {
            if (_btnInvertPitch != null && _thrustmaster != null)
                _btnInvertPitch.baseLabel = $"ИНВ. ТАНГАЖА: {(_thrustmaster.invertPitch ? "<color=#FFCC00>ВКЛ</color>" : "<color=#7C95A8>ВЫКЛ</color>")}";
            if (_btnInvertRoll != null && _thrustmaster != null)
                _btnInvertRoll.baseLabel = $"ИНВ. КРЕНА: {(_thrustmaster.invertRoll ? "<color=#FFCC00>ВКЛ</color>" : "<color=#7C95A8>ВЫКЛ</color>")}";
            if (_btnInvertYaw != null && _thrustmaster != null)
                _btnInvertYaw.baseLabel = $"ИНВ. РЫСКАНИЯ: {(_thrustmaster.invertYaw ? "<color=#FFCC00>ВКЛ</color>" : "<color=#7C95A8>ВЫКЛ</color>")}";
            if (_btnSens != null && _thrustmaster != null)
                _btnSens.baseLabel = $"ЧУВСТВИТЕЛЬНОСТЬ: <color=#26D6FF>{_thrustmaster.pitchSensitivity:0.0}x</color>";
            if (_btnDeadzone != null && _thrustmaster != null)
                _btnDeadzone.baseLabel = $"МЁРТВАЯ ЗОНА: <color=#26D6FF>{_thrustmaster.deadzone:0.00}</color>";

            if (_btn4DofInt != null && _platform != null)
                _btn4DofInt.baseLabel = $"4DOF КРЕСЛО: {(_platform.intensity <= 0.01f ? "<color=#7C95A8>ВЫКЛ</color>" : $"<color=#32FF7A>{Mathf.RoundToInt(_platform.intensity * 100f)}%</color>")}";
            if (_btn4DofInvP != null && _platform != null)
                _btn4DofInvP.baseLabel = $"4DOF ИНВ. ТАНГ: {(_platform.invertPitch ? "<color=#FFCC00>ВКЛ</color>" : "<color=#7C95A8>ВЫКЛ</color>")}";
            if (_btn4DofInvR != null && _platform != null)
                _btn4DofInvR.baseLabel = $"4DOF ИНВ. КРЕН: {(_platform.invertRoll ? "<color=#FFCC00>ВКЛ</color>" : "<color=#7C95A8>ВЫКЛ</color>")}";
            if (_btnAudioVol != null && _audio != null)
                _btnAudioVol.baseLabel = $"ГРОМКОСТЬ ЗВУКА: <color=#26D6FF>{Mathf.RoundToInt(_audio.masterVolume * 100f)}%</color>";
            if (_btnBrightness != null && _lighting != null)
                _btnBrightness.baseLabel = $"ЯРКОСТЬ КАБИНЫ: <color=#26D6FF>{_lighting.brightness:0.0}x</color>";

            RefreshButtonVisuals();
        }

        private void UpdateResumeButtonText()
        {
            if (_btnResumeEntry == null) return;
            bool completed = _reactorMission != null && _reactorMission.enabled &&
                (_reactorMission.State == ReactorDeliveryMission.MissionState.Docked ||
                 _reactorMission.State == ReactorDeliveryMission.MissionState.Failed);
            _btnResumeEntry.baseLabel = completed ? "НОВЫЙ ПОЛЁТ (ESC)" : "ПРОДОЛЖИТЬ ПОЛЁТ (ESC)";
            RefreshButtonVisuals();
        }

        private void UpdateTopBarStatus()
        {
            if (_topBarStatus == null) return;
            string dev = InputManager.GetCurrentDevice();
            string seat = _platform == null ? "SIM" : (_platform.emergencyStop ? "<color=#FF4D55>4DOF СТОП</color>" : $"<color=#32FF7A>4DOF {Mathf.RoundToInt(_platform.intensity * 100f)}%</color>");
            _topBarStatus.text = $"ВВОД: <color=#26D6FF>{dev}</color>   •   {seat}";
        }

        private void UpdateMainBriefingCard()
        {
            if (_briefingHeader == null || _briefingBody == null || _briefingMeta == null) return;

            int idx = _navIndex >= 0 ? _navIndex : 0;
            float hull = _damage != null ? _damage.Hull : 100f;
            float stab = _reactorMission != null ? _reactorMission.ReactorStability : 100f;
            int got = _reactorMission != null ? _reactorMission.CollectedBeacons : 0;
            int tot = _reactorMission != null ? _reactorMission.TotalBeacons : 3;

            switch (idx)
            {
                case 0:
                    _briefingHeader.text = "ОПЕРАЦИЯ: ДОСТАВКА ДАННЫХ";
                    _briefingBody.text =
                        "<b>1.</b> Пройдите ломаный маршрут через <color=#26D6FF>3 маяка данных</color>.\n" +
                        "<b>2.</b> Задержитесь у каждого маяка для скачивания фрагмента.\n" +
                        "<b>3.</b> Доставьте пакет на станцию «Орион-7» и войдите в луч захвата.";
                    _briefingMeta.text =
                        $"ПРОГРЕСС: <color=#26D6FF>{got}/{tot} МАЯКОВ</color>   •   ЯДРО: <b>{stab:0}%</b>\n" +
                        "ФОРСАЖ: <b>A / КУРОК / SHIFT</b>   •   ОХЛАДИТЕЛЬ: <b>C / P</b>";
                    break;
                case 1:
                    _briefingHeader.text = "ТРЕНИРОВКА: ПОЛЁТ СКВОЗЬ КОЛЬЦА";
                    _briefingBody.text =
                        "Скоростная трасса из 10 навигационных колец среди астероидного поля.\n\n" +
                        "Голубое кольцо — следующая цель. Пролёт ремонтирует обшивку корабля на +5%.";
                    string best = _ringCourse != null && _ringCourse.BestTime > 0f
                        ? $"{(int)(_ringCourse.BestTime / 60):0}:{_ringCourse.BestTime % 60:00.0}"
                        : "НЕТ РЕКОРДА";
                    _briefingMeta.text =
                        $"ЛУЧШЕЕ ВРЕМЯ: <color=#32FF7A>{best}</color>\n" +
                        "АВТОВОЗВРАТ КОРПУСА ПРИ РАЗРУШЕНИИ ВКЛЮЧЁН";
                    break;
                case 2:
                    _briefingHeader.text = "НАСТРОЙКИ УПРАВЛЕНИЯ И VR";
                    _briefingBody.text =
                        "Калибровка осей штурвала, чувствительности, мёртвой зоны и интенсивности 4DOF-платформы.\n\n" +
                        "Доступны центровка VR-шлема и живой монитор телеметрии осей.";
                    string vol = _audio != null ? $"{Mathf.RoundToInt(_audio.masterVolume * 100f)}%" : "---";
                    string br = _lighting != null ? $"{_lighting.brightness:0.0}x" : "---";
                    _briefingMeta.text =
                        $"ЗВУК: <b>{vol}</b>   •   ЯРКОСТЬ КАБИНЫ: <b>{br}</b>\n" +
                        "НАСТРОЙКИ АВТОМАТИЧЕСКИ СОХРАНЯЮТСЯ";
                    break;
                case 3:
                    _briefingHeader.text = "ВОЗВРАТ В КАБИНУ";
                    _briefingBody.text =
                        "Закрыть голографическое меню и продолжить текущий полёт с сохранённой позиции.\n\n" +
                        "Если миссия уже завершена, запустит новый вылет.";
                    _briefingMeta.text =
                        $"КОРПУС: <b>{hull:0}%</b>   •   ЯДРО: <b>{stab:0}%</b>\n" +
                        "БЫСТРЫЙ ВЫЗОВ МЕНЮ В ПОЛЁТЕ: <b>ESC / B</b>";
                    break;
                default:
                    _briefingHeader.text = "ЗАВЕРШЕНИЕ СЕАНСА";
                    _briefingBody.text =
                        "Безопасное отключение систем телеметрии и выход из симулятора SpaceVR.";
                    _briefingMeta.text = "ВСЕ НАСТРОЙКИ КАЛИБРОВКИ СОХРАНЕНЫ";
                    break;
            }
        }
    }
}
