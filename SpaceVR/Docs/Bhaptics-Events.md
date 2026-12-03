# bHaptics events for SpaceVR

The Flight scene initializes SDK2 through `HapticsRig` (`BhapticsSDK2` + `HapticVestVisualizer`) and loads the baked event library from `Assets/SpaceVR/Resources/SpaceVR/HapticEventLibrary.asset` (`Assets/SpaceVR/Config/Haptics/Events/*.asset`).

## Event Keys (8 Active Events)

| Event key | Method in `HapticFeedbackManager` | Use |
| --- | --- | --- |
| `collision_impact` | `PlayCollision(direction, deltaV)` | Directional hull impact (front/back/left/right/elevation) |
| `boost_ignition` | `PlayBoostIgnition(intensity)` | Afterburner / boost ignition wave across back motors |
| `reactor_overheat` | `PlayReactorOverheat(intensity)` | Pulsing chest/back alert when core temperature >= 700 °C |
| `coolant_purge` | `PlayCoolantPurge(intensity)` | Downward sweep when emergency coolant is purged |
| `tractor_beam_docking` | `PlayTractorBeamDocking(intensity)` | Spiral pull when station tractor beam captures the ship |
| `docking_touchdown` | `PlayDockingTouchdown(intensity)` | Bottom-up compression pulse on hangar pad touchdown |
| `ship_destroyed` | `PlayShipDestroyed(intensity)` | Full-vest shockwave on hull destruction |
| `data_collected` | `PlayDataCollected(intensity)` | Ascending pulse when a data beacon download reaches 100% |

## Direct Mode vs Developer Portal Mode

- **Works out of the box with a physical TactSuit & bHaptics Player:** Even with blank `appId`/`apiKey` in `BhapticsSettings.asset`, `HapticFeedbackManager` calls `BhapticsLibrary.Initialize("SpaceVR_Local", ...)` and sends 40-motor dot frames via `BhapticsLibrary.PlayMotors` using the baked `HapticEventLibrary`.
- **Optional Portal `.tact` deployment:** Create the 8 exact keys above in bHaptics Developer Portal / Designer, fill `App ID` and `API Key` in `Assets/Bhaptics/SDK2/Resources/BhapticsSettings.asset`, and click **Deploy / Refresh**. `HapticFeedbackManager` automatically switches any portal-registered key to `BhapticsLibrary.PlayParam`.
- **In-game visualizer:** Press `F9` (`Alt+1`..`Alt+8`) in Play Mode to test every haptic pattern live.
