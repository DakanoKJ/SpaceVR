# SpaceVR — CC0-звуки

Добавлено: 29.11.2026  
Игровые клипы: `Assets/SpaceVR/Resources/SpaceVR/Audio/`  
Исходные архивы и лицензии: `Build/Imports/CC0Audio/`

## Источники и лицензия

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

## 14 игровых файлов

| Файл                             | Набор            | Назначение                         |
| ---                              | ---              | ---                                |
| `spaceEngineLow_000.ogg`         | Sci-Fi Sounds    | Основной цикл двигателя            |
| `spaceEngineLarge_000.ogg`       | Sci-Fi Sounds    | Цикл форсажа                       |
| `thrusterFire_001.ogg`           | Sci-Fi Sounds    | Включение форсажа                  |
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
|                                  |                  |                                    |

Общий размер игровых OGG-файлов: **822 573 байта** (около 803 КиБ).

## Настройка в Unity

При Windows-сборке `SpaceVRBuild.ConfigureAudio()` автоматически применяет ко всем 14 клипам:

- Mono;
- Vorbis, качество `0.7`;
- `Decompress On Load`;
- `Preload Audio Data`;
- фоновая загрузка выключена;
- исходная частота дискретизации сохраняется.

Файлы загружаются через `Resources.Load<AudioClip>()`. Для двигателя, форсажа и луча используются отдельные зацикленные `AudioSource`; остальные эффекты проигрываются как one-shot. Общая громкость регулируется существующей настройкой в меню. Старый синтезированный двигатель и резервные клипы сохранены.

## Проверка

Windows Development build собран успешно. Автотест готового билда: **39 из 39 PASS**, включая:

- загрузку всех 14 клипов;
- ненулевую громкость файлового цикла двигателя;
- запуск цикла луча при захвате;
- остановку цикла луча после касания.

Автотест подтверждает состояние воспроизведения, но не заменяет ручную проверку громкости и тембра в наушниках или VR-шлеме.
