# Game scripts

| Folder | What belongs here |
| --- | --- |
| Stunts | Shared event lifecycle, event rules and stable stunt catalog |
| Courses | Course geometry, obstacles and scoring targets, grouped by event |
| Hud | HUD drawing, display snapshots and result leaderboard popup |
| Menus | Main menu, loadout selection and account screens |
| Audio | Music, game sounds, shared collision callbacks and impact surfaces |
| Effects | Vehicle particles, breakage and water splashes |
| BoneCracking | Bone hit detection and fracture presentation state |
| Records | Local records, online sessions, leaderboard models and UGS access |
| Player | Driver ragdoll rig and landing detection |
| Vehicles | Vehicle loadout and model setup |
| Camera | Gameplay camera framing and collision avoidance |
| Input | Shared desktop and touch input |
| Editor | Build commands, course builders, audio authoring and test helpers |

`Stunt` prefixes identify event logic in `Stunts`. Shared systems use names such as `VehicleEffects`, `GameAudio`, `BoneDamage`, `Records` and `GameHud`. The imported car controller package remains in `Assets/CarController`.

## Impact sounds

Add **Impact Surface** to a collider object or a parent and select Concrete, Metal, Net, Pins, Wood or Glass. The nearest label controls the sound. Children can override a parent; unlabelled objects fall back to Concrete. Runtime-generated ring colliders inherit Metal from their ring root.

Every event attaches the shared impact callback through `StuntEvent.OnLaunched`. `GameAudio` selects the clip, scales volume with speed and limits all material hits to one per quarter second. Hit voices have a separate two-second real-time cooldown, ignore weak contacts and never interrupt a playing voice clip. Scoring and landing detection do not play extra impact sounds. Wood and Glass currently share the generic impact clip; distinct Metal, Net and Pins clips already exist.

**Tools → Audio → Label Missing Impact Surfaces** fills missing labels in the active scene using renderer materials as authoring defaults. It preserves existing labels. Review unusual or mixed-material objects in the Inspector and save the scene. Course builders also call this utility, so rebuilding does not silently remove sound coverage. Runtime playback does not inspect object or material names.

Script `.meta` GUIDs, resource paths, record IDs and preference keys are preserved during folder/name changes. Resources retain their existing asset names, including `StuntOnlineSettings` and `StuntMenu/Loadout`.

Run `AgentScripts/CheckStuntScenes.cs` in Edit Mode for scene references and impact label coverage. Gameplay checks, including `CheckImpactAudio.cs`, run in Play Mode. See the individual check entry points; Free Fall needs its prototype scene enabled in the test build list before Play Mode starts.

Released stunt rounds finish after the driver and event objects remain settled for 0.7 seconds. Landing contact or elapsed flight time alone does not freeze a moving ragdoll.
