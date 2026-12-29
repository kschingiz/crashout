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

Released stunt rounds finish after the driver’s pelvis/chest and event objects remain settled for 0.7 seconds. Head and limb joint wobble does not extend a stationary body’s round. Landing contact or elapsed flight time alone does not freeze a moving ragdoll.

## Roads and credits

`RoadBlockAuthoring` rebuilds the visible concrete boundaries for every stunt using the imported Road_block_v1 prefab. Approaches have 24 m of clear width, with matching downhill/kicker widths and launch fences. Side and reverse limits are physical road blocks rather than hidden position clamps. Football retains its wider goal area; Free Fall has barriers around its landing deck. Course builders call the same authoring helper.

The main menu opens `CreditsPopup`, backed by `Resources/Credits/ThirdParty.json`. Each entry has a creator, source, license link and modification notes. The full font license is bundled and shown at the bottom. `VoiceSources.json` records exact voice recordings, preview URLs and excerpt times. Each character has a separate ejection scream and three short mono 24 kHz impact reactions without immediate repetition. Impacts retain the shared voice cooldown and cannot interrupt the ejection scream.

## Ring of Fire

The charged vehicle ejection follows a high arc over open water: seven ascending hoops and seven laterally offset descending hoops, each oriented perpendicular to the nominal flight path. The full-charge reference reaches about 110 m and the bullseye is about 300 m past launch. A separate 140 m landing deck provides rollout space and uses the same visible concrete boundaries. Rebuild it with **Build → Rebuild Fire Ring Course**.

The shared air joystick (WASD/arrows on desktop) controls lateral speed and forward/backward trim throughout ascent and descent. Gravity stays ballistic. Air steering stops at landing or splash, and the flight-path camera transitions from looking up to looking down along the velocity. Ring passage remains one award per hoop; the existing target accuracy bonuses and three-round records remain in use.

## Shared air steering

Every stunt uses the same two-axis air joystick (WASD/arrows on desktop). Forward/up thrust is enabled only in Ring of Fire and Free Fall. In Bowling, High Jump, Long Jump, Darts and Football, top input remains available but adds no force; neutral input also cannot restore forward speed lost in flight. Sideways control and braking remain active. Touch anywhere in the left half of the safe area to place it, matching the car joystick; release and touch again to move its origin. `AirSteering` preserves launch forward speed only for the two aerial courses and applies the permitted lateral/forward trim as a mass-scaled force on the chest. Joints pull the remaining bodies along, preserving the visible torso/limb response of the former steering buttons. The duplicate button input and per-course steering forces are removed. Steering stops while paused, after landing, on splash, on results, and after Football has been judged. Free Fall retains its vertical terminal-speed handling.

## Camera clearance

Ring of Fire uses velocity-following framing only while airborne. Landing, splash and results return to the stable chase heading. Shared distance-course camera collision resolution runs after flight-camera smoothing, clears the entire near plane on wide screens, probes above surfaces when a sphere sweep starts overlapping the deck, and uses a raised view when obstacles would push the camera inside the ragdoll.

Ring structures are explicitly excluded from camera sweeps and ground-clearance probes, so passing a hoop cannot lift or push the camera. This exclusion only affects camera queries; all rim/support colliders remain solid for the ragdoll. Landing decks and other ground geometry remain part of camera collision resolution.

Ring of Fire adds fresh bounded offsets at the start of each round: lateral drift up to 9 m while keeping the ballistic heights and forward spacing unchanged. Lateral drift changes gradually over groups of hoops, the first hoop remains close to the launch line, and the last hoop moves back toward the unchanged bullseye. Hoops stay stationary after initialization, and supports/colliders move with them.

Ring of Fire automatic fence ejection uses zero charge. Holding charge at the fence preserves the actual accumulated charge; driving into it without charging no longer grants the full-height arc.

## Free Fall

**Build → Rebuild Free Fall** creates the 185 m driving runway and elevated car ramp at 2,280 m, seven introductory fire hoops, and a separate ground-level bullseye deck. Each round builds 18 descent targets (nine rings and nine dartboards), plus nine optional +100-point crates halfway between alternating target layers with bounded random horizontal offsets; only nearby targets are active, and the last 240 m stay clear for landing. The launch deck is ignored by the ejected ragdoll so returning toward it cannot end the drop early. Only landing surfaces end the descent.

At the apex, the shared chest-force steering resets its neutral forward speed and aligns with the downward camera. The camera blends into the descent view. The fall speed is capped at 38 m/s, the HUD shows actual height above the original ground level, independent of the recovery platform, and there is no timer that ends a still-airborne run. Full-flight checks currently measure about 66 seconds descending and 73 seconds from ejection to results.

Free Fall is the seventh normal stunt card, included in Android/Web release builds. It has local records; UGS boards remain limited to the six configured events. The separate demo shortcut/build command is removed.

At the start of descent, rings, dartboards, crates and the landing bullseye share one center aligned to the actual ejection and expected momentum. Targets have at most 12 m of offset per horizontal axis; offsets taper below 700 m and reach zero at the last target. Revealing a target never independently moves it away from the shared course. Ring contacts release after 0.08 seconds, and collision stabilization caps mass-center sideways speed at 18 m/s and upward rebounds during descent at 6 m/s without removing relative limb motion. Within two seconds of descent following an obstacle collision, if a fall is more than 55 m off the next encounter with at least 450 m to go, the remaining course and landing platform recenter horizontally. Ground always remains at altitude zero, all encounter heights stay unchanged, and the full descent is preserved. Scored or immediately adjacent encounters remain fixed so realignment cannot award phantom ring passes. The deck, bullseye and concrete boundaries move together and lock during the final approach. Each round explicitly restores the original platform pose and clears recovery, score, descent and obstacle state before generating a fresh course.

## Visual treatment

Style: sunlit industrial harbor, readable stunt targets, restrained camera effects. Palette: deep water #163746, cool haze #2E4757, worn steel #6D7378, asphalt #3F3D39, warm light #FFF2DC, fire accent #FF9B25. Mood: warm daylight against cool ocean shadows.

The Built-in renderer uses `CameraFinish` for quarter-resolution selective bloom, filmic highlight roll-off, mild color grading, FXAA and subtle edge shading. The high quality preset uses 4x MSAA for geometry alongside the finishing filter. Football net strands use integrated pixel coverage on four visual faces, keeping distant weave stable without altering goal collision planes. Camera effects leave the HUD untouched. Rings retain their physical dimensions but gain a red-orange premultiplied emissive core and camera-facing flames; hue-preserving roll-off for saturated HDR highlights prevents fire washing to yellow/white against bright skies. High-altitude water fades small wave normals and sharp glints to reduce the repetitive pattern. Free Fall's downward framing keeps upcoming targets inside the view. No rendering-pipeline replacement or extra package is required.

Visual review (gameplay, nearby target, character and score-feedback captures in `output/visual-polish`):

- Palette discipline: 3/5 → 4/5 — warm fire accents and cooler water are more distinct.
- Style uniformity: 3/5 → 3/5 — existing industrial assets and HUD retained; no model/art replacement.
- Lighting depth: 2/5 → 3/5 — warm key light, cool ambient, softer highlights.
- Silhouette: 3/5 → 3/5 — the existing character remains readable at the gameplay distance.
- UI intentionality: 4/5 → 4/5 — existing themed HUD remains outside the post-processing pass.
- Feedback visibility: 2/5 → 4/5 — rings have a continuous core and visible flame cards; the opening fits inside the downward view.

Verified: supported shaders and rendering across all seven stunt scenes, settings restored when the finish is disabled, unchanged particle cap and non-colliding glow geometry, two full Free Fall runs, ground/landing camera clearance and ring-camera stability. No packages or external assets were added. URP volume setup was skipped because the project uses the Built-in renderer. Phone GPU frame time, battery use and thermal behavior remain unmeasured; this is a first visual pass, with environment art and cloud depth still open work.

Android shimmer follow-up: the football net uses analytic pixel-area coverage rather than subpixel box strands; in a 16-position subpixel camera sweep with MSAA disabled, relative mean-net variation fell from 100% to 0.13%. This isolates the net filter and is not an on-phone measurement. The high quality preset restores geometry MSAA at 4x, and post-processing handles resolved-source UV orientation separately from the bloom texture. An attached Android device was unavailable; flicker and performance still need confirmation on the phone.
