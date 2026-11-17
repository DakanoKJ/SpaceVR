# SpaceVR

VR-симулятор космического корабля для Unity: кабина под руль MOZA и платформу 4DOF (X-DOF).

## Структура репозитория

```
SpaceVR/
├─ Art/
│  ├─ Blender/CosmicShipCabine.blend   — исходник (кабина, корабль, астероиды)
│  └─ Export/                          — FBX, выгруженные из Blender
│     ├─ Ship.fbx
│     └─ Asteroids/AST_*.fbx
├─ UnityPackages/
│  └─ SpaceVR_Assets.unitypackage      — модели + скрипты для импорта в Unity
└─ SpaceVR/                            — Unity-проект (создаётся по инструкции ниже)
```

## Создание Unity-проекта

1. **Unity Hub → Installs → Install Editor** → последняя **Unity 6 LTS** (6000.x).
   Модули: *Windows Build Support (IL2CPP)*; для автономного Quest — ещё *Android Build Support* (с OpenJDK и SDK/NDK).
2. **Unity Hub → Projects → New project** → шаблон **Universal 3D** (URP).
   - Project name: `SpaceVR`
   - Location: `D:\GitHub\SpaceVR`
   
   Проект появится в `...\SpaceVR\SpaceVR\` — внутри репозитория, `.gitignore` уже настроен.
3. **Edit → Project Settings → XR Plug-in Management** → *Install XR Plugin Management* → вкладка Windows → включить **OpenXR**.
   В *OpenXR → Enabled Interaction Profiles* добавить профиль своего шлема (Oculus Touch, Valve Index, HTC Vive и т.п.).
4. **Window → Package Manager → Unity Registry** → установить **XR Interaction Toolkit**
   (подтянет Input System; на вопрос о перезапуске редактора — Yes). Во вкладке *Samples* импортировать **Starter Assets**.
5. **Edit → Project Settings → Player → Other Settings**:
   - *Active Input Handling* → **Both** или **Input System Package (New)**.
6. Импорт пакетов (**Assets → Import Package → Custom Package…**):
   1. `UnityPackages/SpaceVR_Assets.unitypackage` — после импорта сам создаст материалы URP и префабы
      (`Assets/SpaceVR/Materials`, `Assets/SpaceVR/Prefabs`). Повторно — меню **SpaceVR → Настроить материалы и префабы**.
   2. Плагины стенда: `4DOF.unitypackage` (платформа X-DOF) и `MOZA.unitypackage` (руль MOZA).
7. Постобработка для неона: на *Global Volume* сцены добавить **Bloom** (Threshold ≈ 1, Intensity ≈ 0.5–1).

## Первая сцена

1. Перетащить в сцену `Assets/SpaceVR/Prefabs/Ship.prefab`.
2. Добавить **XR Origin (XR Rig)** (*GameObject → XR → XR Origin*) и сделать его дочерним к `Ship_Root`;
   поставить в позицию `PILOT_EyePoint` (минус высота глаз, если Tracking Origin = Floor).
3. На `Ship_Root`: `PlatformMotionCue` — телеметрия для платформы 4DOF (приложение X-DOF читает общую память).
   Для работы руля должен быть запущен MOZA Pit House.
4. На любой объект: `CockpitCalibrator` — поля `CTRL_Wheel`, `CTRL_Clutch`, `CTRL_Brake`, `CTRL_Throttle`, `CTRL_Shifter`, `Cockpit_Root`, контроллер.
5. Астероиды: `Assets/SpaceVR/Prefabs/AST_*.prefab` — у каждого выпуклый коллайдер и скрипт медленного вращения `AsteroidSpin`.

## Git

```
git add -A
git commit -m "Initial: models, Unity asset package"
```
Если Git для Windows ругается на *dubious ownership*:
`git config --global --add safe.directory D:/GitHub/SpaceVR`
