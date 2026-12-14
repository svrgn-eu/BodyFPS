# 71 Game Scene Setup — BodyFPS

* **Main Scene (`run/main_scene`):** `res://Core/MainWindow/SysMainGameWindow.tscn` (`src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`)
* **Showcase World Scene:** `res://Levels/Lvl01Showcase/Lvl01Showcase.tscn` (`src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`)
* **Player Prefab Scene:** `res://Entities/Player/EntPlayer.tscn` (`src/Runtime/Entities/Player/EntPlayer.tscn`)
* **HUD Scenes:** `res://UI/Crosshair/UiCrosshair.tscn` (`src/Runtime/UI/Crosshair/UiCrosshair.tscn`), `res://UI/ShowcaseOverlay/UiShowcaseOverlay.tscn` (`src/Runtime/UI/ShowcaseOverlay/UiShowcaseOverlay.tscn`)
* **Modal Menu Scenes:** `res://UI/Menus/PauseMenu/ScrPauseMenu.tscn` (`src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`), `res://UI/Menus/CharacterSelect/ScrCharacterSelect.tscn` (`src/Runtime/UI/Menus/CharacterSelect/ScrCharacterSelect.tscn`)

---

## 1. Runtime Scene Tree Hierarchy

At runtime, Godot mounts the `ServiceLocator` autoload sibling alongside the composite `SysMainGameWindow` root node, isolating pausable 3D world simulation (`Lvl01Showcase`, `process_mode = 1`) from always-responsive 2D HUD and modal layers (`UILayer`, `process_mode = 3`, `layer = 10`):

```text
/root (Window — 1280x720, stretch/mode="canvas_items", stretch/aspect="expand", theme="Default.tres")
├── ServiceLocator (Node — Autoload: res://Core/Services/ServiceLocator.cs)
└── SysMainGameWindow (Node3D — process_mode=3 / Always, res://Core/MainWindow/SysMainGameWindow.cs)
    ├── Lvl01Showcase (Node3D — process_mode=1 / Pausable, instanced Lvl01Showcase.tscn)
    │   ├── WorldEnvironment (Environment_Showcase — flat sky & ambient fill, zero textures)
    │   ├── DirectionalLight3D (pos=(0, 6, 0), shadow_enabled=true, energy=1.15)
    │   ├── Floor (StaticBody3D -> CollisionShape3D + MeshInstance3D, 20x0.2x20 m, top Y=0.00 m)
    │   ├── WallNorth / WallSouth / WallWest / WallEast (4x StaticBody3D, 4.0 m tall perimeter)
    │   ├── BlockLowStep / BlockWaistCube / BlockChestPlatform (3x StaticBody3D scale obstacles)
    │   ├── BlockTallPillarLeft / BlockTallPillarRight / BlockRearAnchor (3x StaticBody3D landmarks)
    │   ├── BlockCrouchPostLeft / BlockCrouchPostRight / BlockCrouchLintel (3x StaticBody3D portal, 1.30 m clearance)
    │   └── EntPlayer (CharacterBody3D — instanced EntPlayer.tscn at (0.0, 0.0, 3.5))
    │       ├── CollisionShape3D (per-instance CapsuleShape3D: r=0.30 m, h=1.70/1.85 m stand | 1.15/1.22 m crouch)
    │       ├── CeilingCheck (ShapeCast3D: SphereShape3D r=0.28 m, on-demand standing headroom guard)
    │       ├── MdlFemaleBase | MdlMaleBase (Node3D — active instanced Mdl*.glb from CharacterCatalog)
    │       │   ├── Armature
    │       │   │   └── Skeleton3D (51 humanoid deform bones)
    │       │   │       ├── BodyMesh (MeshInstance3D — ShadowCastingSetting.On)
    │       │   │       └── HeadMesh (MeshInstance3D — ShadowCastingSetting.ShadowsOnly)
    │       │   └── AnimationPlayer (9 linear-loop clips: Idle, Walk, WalkBack, StrafeLeft/Right, Run, CrouchIdle/Walk, Jump)
    │       └── CameraPivot (Node3D — local Y=1.57/1.72 m stand, 1.555/1.705 m sprint, 1.02/1.14 m crouch)
    │           └── Camera3D (current=true, fov=80.0..84.0, near=0.04, far=200.0)
    └── UILayer (CanvasLayer — process_mode=3 / Always, layer=10)
        ├── UiCrosshair (TextureRect — instanced UiCrosshair.tscn, 32x32 centered, Ignore mouse)
        ├── UiShowcaseOverlay (Control — instanced UiShowcaseOverlay.tscn, F1 Guide/Pill + F3 Telemetry, Ignore mouse)
        ├── ScrPauseMenu (Control — visible=false, instanced ScrPauseMenu.tscn: Resume, Character, Sensitivity, Invert-Y, Display, Reset, Quit)
        └── ScrCharacterSelect (Control — visible=false, instanced ScrCharacterSelect.tscn)
            └── ... -> PreviewViewportContainer (SubViewportContainer — 300x340, stretch=true)
                       └── PreviewViewport (SubViewport — own_world_3d=true, transparent_bg=true, msaa_3d=Msaa4X, WhenVisible)
                           └── PreviewStage3D (PreviewEnvironment + Key/Fill/RimLight + PedestalMesh + TurntablePivot + PreviewCamera3D)
```

---

## 2. Deterministic Node Initialization Sequence

Godot's scene-tree lifecycle guarantees DI services are constructed before any gameplay or UI controller resolves them:

1. **`ServiceLocator._EnterTree()` & `SysMainGameWindow._EnterTree()`:**
   * `ServiceLocator._EnterTree()` registers fallback `InputActions` and constructs `ServiceLocator.Provider` (`ILogService`, `IGameVersionService`, `ISettingsService`, `IFeatureService`, `IPauseService`, `ICharacterSelectionService`).
   * `SysMainGameWindow._EnterTree()` invokes `ServiceLocator.EnsureFallbackProvider(this, this.GetTree())` to guarantee DI availability even if `SysMainGameWindow.tscn` is launched in isolation without autoloads.
2. **Child `_Ready()` Pass (Bottom-Up):**
   * `EntPlayerController._Ready()` resolves `ILogService`, `IPauseService`, `IFeatureService`, `ISettingsService`, and `ICharacterSelectionService`, duplicates `CapsuleShape3D` per instance, registers its overhead headroom validator on `ICharacterSelectionService`, applies the startup `CharacterRigProfile` (falling back deterministically to `Female` if obstructed), scopes `HeadMesh` -> `ShadowsOnly` on the active model, caches `StringName` animation identifiers, and captures the mouse cursor.
   * `UiCrosshair._Ready()` and `UiShowcaseOverlay._Ready()` subscribe to `IPauseService` / `ISettingsService`, apply `MouseFilterEnum.Ignore`, and synchronize initial visibility (auto-suppressing `UiShowcaseOverlay` when `--e2e` is active).
   * `ScrPauseMenuController._Ready()` and `ScrCharacterSelectController._Ready()` enforce `ProcessModeEnum.Always` and bind exported UI controls.
3. **Host `_Ready()` Completion:**
   * `SysMainGameWindow._Ready()` registers as the modal coordinator on `IPauseService`, applies persisted fullscreen display mode from `ISettingsService`, subscribes to `ScrPauseMenu` and `ScrCharacterSelect` navigation events, ensures both modals start hidden (`PauseModalView.Hidden`), and logs `SysMainGameWindow ready (v1.0.0+1000).`.

---

## 3. Camera & Capsule Clearance Geometry

### 3.1 First-Person Main World (`EntPlayer`)

| Stance / Mode | `CapsuleShape3D` `(R, H)` | `CameraPivot` `(X, Y, Z)` (Female / Male) | Near Plane Front `Z` | Wall Safety Margin (`R - \|Z_near\|`) | `Camera3D.Fov` |
|---|---|---|---|---|---|
| **Standing Idle / Walk** | `(0.30 m, 1.70 / 1.85 m)` | `(0.00, 1.570 / 1.720, -0.10)` | `-0.14 m` | `0.16 m` | `80.0°` |
| **Pure-Forward Sprint** | `(0.30 m, 1.70 / 1.85 m)` | `(0.00, 1.555 / 1.705, -0.12)` | `-0.16 m` | `0.14 m` | `84.0°` |
| **Crouched Idle / Walk** | `(0.30 m, 1.15 / 1.22 m)` | `(0.00, 1.020 / 1.140, -0.14)` | `-0.18 m` | `0.12 m` | `80.0°` |

Because `CapsuleShape3D.Radius = 0.30 m` exceeds `|CameraPivot.Z| + Camera3D.Near` across every stance by `0.12 m–0.16 m`, solid `StaticBody3D` walls and obstacle blocks can never intersect the camera near plane even when walking or sprinting flush against geometry.

### 3.2 Isolated 3D Turntable Preview (`ScrCharacterSelect`)

Inside `ScrCharacterSelect.tscn`, `PreviewCamera3D` sits at `(0.00, 0.98, 4.10)` with `fov = 32.0°` inside an isolated `OwnWorld3D` (`TransparentBg = true`), framing a fixed vertical window `Y in [-0.05 m, 2.05 m]` so `1.70 m` Female and `1.85 m` Male rigs render with both `HeadMesh` and `BodyMesh` visible at true comparative scale while incurring `0.00 ms` GPU cost when closed.
