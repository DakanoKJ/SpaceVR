# bHaptics events for SpaceVR

The Flight scene initializes SDK2 through the root `[bhaptics]` prefab. Keep this
object at the scene root: the SDK marks it `DontDestroyOnLoad`.

Create and deploy these event keys in the bHaptics app before building on the
machine that has access to the bHaptics account:

| Event key | Use |
| --- | --- |
| `CollisionFront` | Forward impact |
| `CollisionBack` | Rear impact |
| `CollisionLeft` | Left-side impact |
| `CollisionRight` | Right-side impact |
| `ReactorOverheat` | Reactor overheating warning |
| `EngineSurge` | Engine surge |
| `CoolantPurge` | Coolant purge |
| `TractorBeamDocking` | Tractor-beam capture and docking |

The gameplay calls use these exact, case-sensitive keys from
`HapticFeedbackManager`. Assign vest patterns to the events in bHaptics Designer
or Portal, then deploy the app and refresh it in the Unity Developer Window.
The imported SDK settings currently contain only the cached `ship` event; the
other event patterns must be created and deployed from the account-owning PC.

App ID and API key are intentionally blank in `BhapticsSettings.asset`. Link the
app in the Unity Editor on the authorized machine, then build there. Do not
commit the credentials. The Windows target also needs bHaptics Player installed,
running, and paired with the vest.
