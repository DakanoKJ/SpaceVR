# SpaceVR — CC0-звуки и музыка

Добавлено: 29.11.2026 (базовые SFX Kenney), 04.12.2026 (фоновая sci-fi музыка и звук форсажа реактивного двигателя)  
Игровые клипы: `Assets/SpaceVR/Resources/SpaceVR/Audio/` (SFX) и `Assets/SpaceVR/Resources/SpaceVR/Audio/Music/` (BGM)  
Исходные архивы, треки и лицензии: `Build/Imports/CC0Audio/`

## Источники и лицензия

### Звуковые эффекты (13 клипов: 12 Kenney + 1 OpenGameArt)

Использованы два набора Kenney:

1. **Sci-Fi Sounds 1.0** — https://kenney.nl/assets/sci-fi-sounds
2. **Interface Sounds 1.0** — https://kenney.nl/assets/interface-sounds

Оба набора распространяются по **Creative Commons Zero (CC0 1.0)**:
https://creativecommons.org/publicdomain/zero/1.0/

Разрешено использование в личных, учебных и коммерческих проектах. Указание авторства необязательно, но Kenney просит по возможности указывать `Kenney / www.kenney.nl`.

Лицензии сохранены в исходном виде:

- `Build/Imports/CC0Audio/SciFi/License.txt`
- `Build/Imports/CC0Audio/Interface/License.txt`

Зеркала загрузки:

- https://opengameart.org/sites/default/files/sci-fi_sounds.zip
- https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip

SHA-256 скачанных архивов:

- `sci-fi_sounds.zip`: `119340f351a5098ad814f78719438c0da355a9ce8a4c8a3af6a8d48aa3d49e04`
- `kenney_interfaceSounds.zip`: `f2193d072726d6758a5f7871b2dcc54dcce0d5c35c6f0a62f92549b327c81232`

### Звук ускорения двигателя / форсаж (1 клип)

- **Название:** Warp Engine Engage Sound
- **Автор:** `greyK`
- **Страница на OpenGameArt:** https://opengameart.org/content/warp-engine-engage-sound
- **Прямая ссылка на оригинал:** https://opengameart.org/sites/default/files/warp%20engine%20engage_0-16bit.wav
- **Лицензия:** **Creative Commons Zero 1.0 Universal (CC0 1.0)** — https://creativecommons.org/publicdomain/zero/1.0/
- **Сохранено локально:** `Build/Imports/CC0Audio/Boost/warp_engine_engage_0-16bit.wav` и `Build/Imports/CC0Audio/Boost/License.txt`
- **Размер и хеш оригинала:** `1 512 044` байта, SHA-256 `8ab8c6ddb11cf982eedadcff41ae5bc6ba1b96a12703278f156386299ebfb1fe`
- **Бесшовный игровой цикл (`jet_afterburner_boost.wav`):** `354 242` байта (~4,02 с, 44 100 Гц Mono 16-bit WAV, фазово-согласованный equal-power кроссфейд `0.80` с, скачок на стыке `0.0014`), SHA-256 `8005ec2d99368b1aadc1099e0a3762e2b9451b2ec7b0a55719ca1793a3c499a6`

### Фоновая sci-fi музыка (1 трек)

- **Название:** Space Music: Out There
- **Автор:** `kripken`
- **Страница на OpenGameArt:** https://opengameart.org/content/space-music-out-there
- **Прямая ссылка на оригинал:** https://opengameart.org/sites/default/files/OutThere_0.ogg
- **Лицензия:** **Creative Commons Zero 1.0 Universal (CC0 1.0)** — https://creativecommons.org/publicdomain/zero/1.0/
- **Сохранено локально:** `Build/Imports/CC0Audio/Music/OutThere_0.ogg` и `Build/Imports/CC0Audio/Music/License.txt`
- **Размер:** `3 925 209` байт (около 3,74 МиБ, ~4 минуты Ogg Vorbis)
- **SHA-256:** `6e02a32d963b84061cdeec66cc852e731e367c93ef572aa169b1baadbcdc20ba`

## 14 игровых файлов (13 SFX + 1 BGM)

| Файл                             | Источник         | Назначение                         |
| ---                              | ---              | ---                                |
| `spaceEngineLow_000.ogg`         | Sci-Fi Sounds    | Основной цикл двигателя            |
| `jet_afterburner_boost.wav`      | OpenGameArt (`greyK`, бесшовный цикл) | Ускорение двигателя (форсаж) |
| `thrusterFire_004.ogg`           | Sci-Fi Sounds    | Продувка реактора                  |
| `impactMetal_002.ogg`            | Sci-Fi Sounds    | Столкновение                       |
| `lowFrequency_explosion_000.ogg` | Sci-Fi Sounds    | Сильный удар                       |
| `forceField_000.ogg`             | Sci-Fi Sounds    | Цикл захватного луча               |
| `doorClose_001.ogg`              | Sci-Fi Sounds    | Касание посадочного стенда         |
| `error_002.ogg`                  | Sci-Fi Sounds    | Аварийный сигнал                   |
| `confirmation_001.ogg`           | Interface Sounds | Прохождение тренировочного кольца  |
| `confirmation_004.ogg`           | Interface Sounds | Успешное завершение миссии         |
| `tick_001.ogg`                   | Interface Sounds | Навигация по меню и предупреждение |
| `click_001.ogg`                  | Interface Sounds | Нажатие кнопки меню                |
| `back_001.ogg`                   | Interface Sounds | Возврат или закрытие меню          |
| `Music/space_ambient_out_there.ogg` | Space Music: Out There (kripken) | Фоновая sci-fi музыка полёта и меню (2D-цикл) |

Общий размер игровых аудиофайлов: **4 707 906 байт** (782 697 байт SFX + 3 925 209 байт BGM, около 4,49 МиБ).

## Настройка в Unity

При запекании (`SpaceVRPrefabBaker.BakeAll()`) и при Windows-сборке (`SpaceVRBuild.ConfigureAudio()`) автоматически настраиваются все клипы в `Assets/SpaceVR/Resources/SpaceVR/Audio`:

- **13 SFX-клипов:** Mono, Vorbis (`0.7`), `Decompress On Load`, `Preload Audio Data`, фоновая загрузка выключена, исходная частота дискретизации сохраняется.
- **Фоновая музыка (`Music/space_ambient_out_there.ogg`):** Stereo (`forceToMono = false`), Vorbis (`0.7`), `Streaming`, `Preload Audio Data` выключен, фоновая загрузка выключена, исходная частота дискретизации сохраняется.

Файлы загружаются через `Resources.Load<AudioClip>()` в `EngineAudio`. Для двигателя, форсажа (`jet_afterburner_boost`, бесшовный цикл с плавным подъёмом pitch от `0.84` до `1.06 + speed01 * 0.14` и громкостью `sampleBoostVolume = 0.72` без щелчка при повторном нажатии), луча захвата и фоновой музыки (`Audio Music CC0`, приоритет канала `64`) используются отдельные зацикленные 2D `AudioSource`; остальные эффекты проигрываются как one-shot. При включении форсажа процедурный шум синтезатора снижен до `0.25`, чтобы доминировал сэмпл разгона. Пока открыто VR-меню или идёт стартовая инициализация (`GameMenuManager.IsMenuBlockingFlight` / `IntroTransitionController`), звук двигателя, синтезатора и форсажа полностью заглушён (`ShipAudioActive = false`), в меню звучит только фоновая sci-fi музыка и UI-эффекты. Фоновая музыка плавно нарастает при старте (`musicVolume = 0.28`, `musicFadeSpeed = 0.6`), приглушается в VR-меню (`menuMusicDucking = 0.72`) и при разрушении корабля (`0.35`), а общая громкость регулируется существующей настройкой `ГРОМКОСТЬ ЗВУКА` (`masterVolume`) в меню. Старый синтезированный двигатель и резервные клипы сохранены.

## Проверка

04.12.2026 выполнены `SpaceVRPrefabBaker.BakeAll`, пересборка Windows Release-билда `SpaceVRBuild.BuildWindowsVRRelease` (`ReleaseBuild/SpaceVR.exe`) и автономный smoke-тест готового билда `ReleaseBuild/SpaceVR.exe -batchmode -spacevr-smoke-test` (всё **EXIT_CODE=0**). Автотест `SpaceVRSmokeTest` подтвердил **SMOKE TEST: PASS** без единого отказа (**75 из 75 PASS**, 0 FAIL), включая:

- изоляцию рендера камеры в стартовом чёрном пространстве на UI-слой (планеты, кабина и метки скрыты), блокировку лётного ввода и заглушённый звук двигателя до инициализации;
- инициализацию режима, разлёт 680 белых частиц, открытие кабины и восстановление полного рендера сцены;
- загрузку всех **14 CC0-клипов** (`13 SFX + 1 BGM`);
- ненулевую громкость файлового цикла двигателя (`0.063`);
- загрузку и циклическое воспроизведение фоновой sci-fi музыки CC0 с активной громкостью (`0.224`);
- активный бесшовный CC0-звук разгона при форсаже (`0.437`);
- запуск цикла луча при захвате и остановку после касания.

Автотест подтверждает состояние воспроизведения, но не заменяет ручную проверку громкости и баланса микса в наушниках или VR-шлеме.
