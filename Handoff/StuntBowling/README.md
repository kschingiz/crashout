# Stunt Bowling art handoff

Use Reference/StuntBowling.png as the visual target. It is the user's 1672 × 941 daytime dockyard frame. The requested look is grounded arcade racing: sun-faded materials, readable silhouettes, a battered car and an oversized bowling rack. Start by matching the moment just after ejection.

## Package map

- Reference contains the untouched frame and close-ups. Crop rectangles are left, top, right, bottom in source pixels, measured from the upper left. These flattened image excerpts include scenery behind the subject.
- Sprites contains three transparent UI elements redrawn for this brief (EventPlate, TouchDisc and WheelGlyph) plus four existing project textures (ControlIcons, Dial, GraphitePlate and Needle). The redraws are approximations. Composite labels and numbers as live text.
- Scene/Bowling.unity is a snapshot of the existing scene. Open Assets/Bowling.unity in the original crashout_game checkout to resolve its asset GUIDs and scripts. The ZIP alone is a visual handoff, not a standalone runnable Unity project.
- Models contains portable OBJ/MTL blockouts of the pin and kicker. These are new silhouettes built to approximate the frame. The car, driver and environment use the existing project assets identified below.
- Render-spec.md defines the camera, materials, lighting and review shot.

## Scene and models

Use Unity 6000.3.28f1 with the project's Built-in Render Pipeline. Work in a duplicate of the bowling scene. The lane runs toward positive Z. Use the existing Launch Zone and Pin Rack as gameplay anchors.

| Element | Starting asset or object | Art and assembly notes |
|---|---|---|
| Car | Bowling.unity → Stunt Car, Assets/Scripts/Vehicles/VehicleLoadout.cs | Keep wheel contacts, seat and launch origin aligned. Match the reference with faded red bodywork, twin charcoal stripes, rubber bumpers and restrained edge wear. |
| Airborne driver | Driver Seat, serialized driverModels in StuntManager, Assets/Scripts/Player/DriverRig.cs | Use the existing articulated rig. Target a pale striped helmet, dark jacket and denim. Match the spread arms and trailing boots during flight. |
| Kicker | Models/Kicker.obj and Reference/model-car-ramp.png | Proxy is 4 m wide × 5 m long × 1.15 m high. Fit the visual mesh to the playable launch geometry before detailing. Add plank seams, two pale chevrons and dark side rails. |
| Bowling rack | Bowling.unity → Pin Rack → Pin 01 through Pin 10 | Preserve the existing rigidbodies, spacing and collision centers. Pin.obj is a 1.76 m modeling proxy with ivory and stripe material slots. Scale only the visual child to the existing pin bounds. |
| Quay | Assets/BowlingMaterials/Dry quay slabs.png and Quay pavement.png | Concrete joints, a few tire marks down the lane, barriers and tires along its edges. Keep the flight path clear. |
| Harbor | Assets/BowlingMaterials/Quayside crane.prefab and scene object Moored cargo freighter | Place the crane and ship to the left. Frame the rack with a corrugated shed and dark open bay. Put the checker banner above the target sightline. |

## HUD assembly

Use Assets/Scripts/Hud/GameHud.cs as the integration point. The reference crops give exact visual placement at 1672 × 941. Anchor the event and attempt plates top left, score top right, steering bottom left, speed bottom center and action bottom right. Keep touch controls inside the device safe area. Stack WheelGlyph on TouchDisc for steering. Use TouchDisc plus live text for the right control. Use off-white condensed bold italic lettering with amber score digits and a narrow amber rule below the event name.

The artwork reads ATTEMPT 1 / 3, 94 KM/H, SCORE 0000 and NUDGE. These are sample frame values. The current game uses three rounds and phase-dependent controls in StuntManager.cs. Bind the actual round count, speed, score and available action. A new flight-control mechanic would be a separate gameplay decision.

## Stunt code ownership

Each stunt scene has one `StuntManager` and one `StuntEvent` component. The manager owns round transitions, player identity, records, shared driver/vehicle orchestration and HUD actions. `GameplayCamera`, `GameplayInput` and `VehicleEffects` handle shared presentation and controls.

`StuntBowling`, `StuntHighJump`, `StuntLongJump`, `StuntRingOfFire`, `StuntDarts`, `StuntFootball` and `StuntFreeFall` own their course references, launch calculations, scoring and event rules. `StuntJumpEvent` shares distance/height score accounting. Put a new event's rules in its own `StuntEvent` component; the manager does not select rules by event kind. `StuntCatalog` keeps stable menu, save and leaderboard identities.

Run `AgentScripts/CheckStuntScenes.cs` in Edit Mode to validate scene wiring and `CheckStuntArchitecture.cs` for launch and identity baselines. The gameplay regression scripts run in Play Mode; `CheckFreeFall` requires the prototype scene in the test build list before entering Play Mode. Free Fall stays excluded from release builds.
