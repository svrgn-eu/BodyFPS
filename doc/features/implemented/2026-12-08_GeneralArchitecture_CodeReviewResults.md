# Feature & Code Review: BodyFPS Runtime & Core Services (`./src/**`)
- **Status:** Implemented (All Findings Closed in `v1.0.0`)
- **Date:** 2026-12-08
- **Reviewed Scope:** `./src/**` at commit `66263a9` (`v0.1.1+1000`)
  - **GDScript Files (`.gd`):** None present under `./src/**` (`100%` C# / `.NET 10` implementation).
  - **Project, Solution & Build Config:** `src/.fgvm-version`, `src/nuget.config`, `src/Runtime.sln`, `src/Runtime/Runtime.csproj`, `src/Runtime/project.godot`, `src/Runtime/export_presets.cfg`, `src/Runtime/log4net.config`, `src/Runtime.Tests/Runtime.Tests.csproj`, `src/Runtime.Tests/MSTestSettings.cs`.
  - **Godot Scenes (`.tscn`):** `src/Runtime/Core/MainWindow/SysMainGameWindow.tscn`, `src/Runtime/Levels/Lvl01Showcase/Lvl01Showcase.tscn`, `src/Runtime/Entities/Player/EntPlayer.tscn`, `src/Runtime/UI/Crosshair/UiCrosshair.tscn`, `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenu.tscn`.
  - **Godot Resources & Asset Metadata (`.tres`, `.glb`, `.import`):** `src/Runtime/FeatureConfig.tres`, `src/Runtime/UI/Themes/Default.tres`, `src/Runtime/assets/models/MdlFemaleBase.glb` (+ `.import`), `src/Runtime/assets/models/MdlMaleBase.glb` (+ `.import`), `src/Runtime/assets/ui/IcnCrosshair.png` (+ `.import`).
  - **Runtime C# Scripts (`src/Runtime/**/*.cs`):** `Core/InputActions.cs`, `Core/MainWindow/SysMainGameWindow.cs`, `Core/Services/GameBootstrapper.cs`, `Core/Services/ServiceLocator.cs`, `Core/Services/Contracts/ICharacterSelectionService.cs`, `Core/Services/Contracts/IFeatureService.cs`, `Core/Services/Contracts/IGameVersionService.cs`, `Core/Services/Contracts/ILogService.cs`, `Core/Services/Contracts/IPauseService.cs`, `Core/Services/Implementations/CharacterSelectionService.cs`, `Core/Services/Implementations/FeatureConfig.cs`, `Core/Services/Implementations/FeatureService.cs`, `Core/Services/Implementations/GameVersionService.cs`, `Core/Services/Implementations/GodotAppender.cs`, `Core/Services/Implementations/GodotEngineHelper.cs`, `Core/Services/Implementations/Log4NetLogService.cs`, `Core/Services/Implementations/PauseService.cs`, `Entities/Player/EntPlayerController.cs`, `Scripts/Core/CrosshairLayout.cs`, `Scripts/Core/FirstPersonKinematics.cs`, `Scripts/Core/PauseMenuState.cs`, `UI/Crosshair/UiCrosshair.cs`, `UI/Menus/PauseMenu/ScrPauseMenuController.cs`.
  - **Unit Test Suite (`src/Runtime.Tests/*.cs`):** `CoreServicesTests.cs`, `CrosshairLayoutTests.cs`, `FirstPersonKinematicsTests.cs`, `PauseMenuTests.cs`, `SmokeTests.cs`.
- **Overall Health Score:** Solid

## 1. Executive Summary
`BodyFPS` exhibits a disciplined, modular Godot 4.x C# (`.NET 10`) architecture that compiles with `0` warnings and `0` errors (`dotnet build src/Runtime.sln -c Debug`) and passes all `42` unit tests (`dotnet test`). Its strongest architectural asset is the strict simulation boundary between pure C# domain logic (`src/Runtime/Scripts/Core/`—zero `using Godot;` dependencies, comprehensive `NaN`/`Infinity` sanitization, and immutable value structs) and thin Godot scene controllers wired through a split `ServiceLocator` + `GameBootstrapper` `Microsoft.Extensions.DependencyInjection` container. Signal/event hygiene in `_ExitTree()`, synchronous `RemoveChild()` detachment prior to `QueueFree()`, centralized `StringName` input actions (`InputActions.cs`), PascalCase resource role prefixes (`Sys`, `Lvl`, `Ent`, `Ui`, `Scr`, `Mdl`, `Icn`), and centralized `Default.tres` UI styling without inline `theme_override_*` clutter are consistently enforced.

The primary bottlenecks and risks lie in **state synchronization edge cases** and **per-frame interop overhead** that should be resolved before adding weapons, crouching/jumping, or multi-level transitions:
1. **Startup & Re-Entrant State Desynchronization:** If `EntPlayerController._Ready()` rejects a persisted `Male` character variant (e.g., low spawn headroom or missing scene), it exits early before binding `_animationPlayer` or setting `HeadMesh` to `ShadowsOnly`, leaving the player in a head-clipping rest pose (`[CRIT-01]`). Furthermore, rejecting a runtime `Female -> Male` swap triggers a re-entrant `SetVariant(Female, false)` call inside `CharacterSelectionService.VariantChanged`, causing C# `MulticastDelegate` invocation to deliver events out of chronological order (`Female` first, stale `Male` second) to downstream subscribers (`[CRIT-02]`).
2. **Focus-Loss Input Soft-Lock:** Losing OS window focus (`Alt-Tab`) releases mouse capture in `EntPlayerController` without pausing `SysMainGameWindow` or handling mouse-click recapture, leaving look and WASD movement unresponsive when clicking back into the window (`[CRIT-03]`).
3. **Shared SubResource Mutation & Per-Tick Interop Allocations:** `EntPlayerController` mutates a non-local `CapsuleShape3D` sub-resource in place (`[MAJ-01]`), allocates ~120 implicit `StringName` native-finalizer wrappers per second in `_PhysicsProcess` (`[MAJ-02]`), and relies on upward parent-name string walking (`"SysMainGameWindow"`) and deep hardcoded UI paths (`[MAJ-03]`).

## 2. Unverified Dependencies & Assumptions
All scenes, resources, C# scripts, project configuration files, and glTF 2.0 JSON headers (`BodyMesh`, `HeadMesh`, and animations `Idle`, `Jump`, `Run`, `StrafeLeft`, `StrafeRight`, `Walk`, `WalkBack` in `MdlFemaleBase.glb` and `MdlMaleBase.glb`) within `./src/**` were directly inspected. The following external or runtime conditions remain unverified:
1. **Godot 4.8 vs. Pinned `4.7.2-stable-mono` Toolchain:** The review request metadata specifies **Godot 4.8**, whereas `src/.fgvm-version` (`4.7.2-stable-mono`), `src/Runtime/Runtime.csproj` (`Godot.NET.Sdk/4.7.2`), and `src/Runtime/project.godot` (`config/features = PackedStringArray("4.7", "C#", "Forward Plus")`) are locked to **Godot 4.7.2**. Behavior under a Godot 4.8 binary/SDK was not verified empirically.
2. **Interactive Windowed GPU Session:** Headless `.NET 10` compilation and `MSTest` execution were verified directly, whereas OS window focus transitions (`NotificationApplicationFocusOut`) and Forward+ `ShadowsOnly` rendering were analyzed statically from source and resource files.
3. **Out-of-Scope Tier-1 Tooling (`./helpers/**`, `.gitlab-ci.yml`):** Offline Blender Python scripts, E2E harnesses (`helpers/e2e/godot/e2e_probe.gd`), and CI pipeline definitions outside `./src/**` were excluded per the `./src/**` target scope.

## 3. Categorized Findings

### 🔴 Critical (Bugs/Leaks/Crashes)

#### `[CRIT-01]` Unhandled Startup Variant Rejection Leaves Player Rig Unconfigured (Camera Head-Clipping & Rest-Pose Freeze)
- **Location:** `src/Runtime/Entities/Player/EntPlayerController.cs` (`res://Entities/Player/EntPlayerController.cs`, lines 167–191 in `_Ready()` and lines 454–567 in `ApplyCharacterVariant()`)
- **Issue:** In `_Ready()`, `this.ApplyCharacterVariant(initialVariant)` is called at line 181 and its `bool` return value is discarded. If `user://settings.cfg` persisted `Male` from a prior session and `EntPlayer` spawns in a space with `< 1.87 m` overhead clearance (or `MaleModelScene` fails to resolve), `ApplyCharacterVariant(CharacterModelVariant.Male)` rejects the swap at lines 466–470 and returns `false` **before** executing lines 543–559. Consequently, for the pre-instanced `MdlFemaleBase` child in `EntPlayer.tscn`:
  1. `this._animationPlayer` remains `null` (character stays frozen in rest pose).
  2. `this.ConfigureMeshShadows(...)` never executes (`HeadMesh` retains `ShadowCastingSetting.On`, blocking the first-person `Camera3D` from inside the head).
  3. `ICharacterSelectionService.CurrentVariant` remains `Male` while `EntPlayerController.ActiveCharacterVariant` stays `Female`, desynchronizing the Pause Menu label from the active body.
- **Proposed Fix:** Check the return value of `ApplyCharacterVariant(initialVariant)` in `_Ready()`, fall back deterministically to `CharacterModelVariant.Female`, and synchronize `ICharacterSelectionService` when startup fallback occurs.

```csharp
// Before (src/Runtime/Entities/Player/EntPlayerController.cs, lines 181-190)
this.ApplyCharacterVariant(initialVariant);

if (this._characterSelectionService != null)
{
    this._characterSelectionService.VariantChanged += this.OnCharacterVariantChanged;
}
else
{
    //Do nothing
}
```

```csharp
// After
bool appliedInitial = this.ApplyCharacterVariant(initialVariant);
if (!appliedInitial)
{
    this.ApplyCharacterVariant(CharacterModelVariant.Female);

    if (this._characterSelectionService != null &&
        this._characterSelectionService.CurrentVariant != this.ActiveCharacterVariant)
    {
        this._characterSelectionService.SetVariant(this.ActiveCharacterVariant, false);
    }
    else
    {
        //Do nothing
    }
}
else
{
    //Do nothing
}

if (this._characterSelectionService != null)
{
    this._characterSelectionService.VariantChanged += this.OnCharacterVariantChanged;
}
else
{
    //Do nothing
}
```

---

#### `[CRIT-02]` Re-Entrant `VariantChanged` Multicast Invocation Delivers Out-of-Order Events on Swap Rejection
- **Location:** `src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs` (`res://Core/Services/Implementations/CharacterSelectionService.cs`, lines 148–172 in `SetVariant()`), `src/Runtime/Entities/Player/EntPlayerController.cs` (lines 358–372 in `OnCharacterVariantChanged()`), and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` (lines 105–109 & 227–230)
- **Issue:** `CharacterSelectionService.SetVariant` optimistically mutates `this.CurrentVariant = targetVariant` (`Male`) at line 150 and invokes `this.VariantChanged?.Invoke(this.CurrentVariant)` at line 153. Because Godot executes `_Ready()` bottom-up, `EntPlayerController` subscribes to `VariantChanged` first (`EntPlayerController.cs:185`), `ScrPauseMenuController` second (`ScrPauseMenuController.cs:201`), and `SysMainGameWindow` third (`SysMainGameWindow.cs:108`). When `EntPlayerController.OnCharacterVariantChanged(Male)` rejects the swap due to insufficient headroom, it calls `this._characterSelectionService.SetVariant(Female, false)` **re-entrantly** (`EntPlayerController.cs:366`). The inner call broadcasts `Female` to all three subscribers and returns—whereupon the **outer** C# `MulticastDelegate` invocation loop continues to subscribers 2 and 3 with the **stale** `Male` argument evaluated before subscriber 1 ran. As a result, `SysMainGameWindow._pauseMenuState.SelectedCharacterVariant` is overwritten back to `Male` while the actual active variant is `Female` (and `ScrPauseMenuController` also displays `"Character: Male"` whenever `SetVariant` is invoked outside `OnCharacterButtonPressed`).
- **Proposed Fix:** Validate variant transitions **before** mutating `CurrentVariant` or firing `VariantChanged` by registering a clearance predicate (`RegisterTransitionValidator` / `UnregisterTransitionValidator`) on `ICharacterSelectionService`, eliminating optimistic mutation and re-entrant rollback events.

```csharp
// Before (src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs, lines 148-172)
else if (this.CurrentVariant != targetVariant)
{
    this.CurrentVariant = targetVariant;
    this._logService?.Info<CharacterSelectionService>(
        $"Character variant changed: CurrentVariant={this.CurrentVariant}.");
    this.VariantChanged?.Invoke(this.CurrentVariant);

    if (this.CurrentVariant == targetVariant)
    {
        result = true;

        if (persist)
        {
            this.WritePersistedVariant(this.CurrentVariant);
        }
        else
        {
            //Do nothing
        }
    }
    else
    {
        result = false;
    }
}
```

```csharp
// After (pre-validate via registered Func<CharacterModelVariant, bool> validators before mutating state)
else if (this.CurrentVariant != targetVariant)
{
    if (this.CanTransitionToVariant(targetVariant))
    {
        this.CurrentVariant = targetVariant;
        this._logService?.Info<CharacterSelectionService>(
            $"Character variant changed: CurrentVariant={this.CurrentVariant}.");

        if (persist)
        {
            this.WritePersistedVariant(this.CurrentVariant);
        }
        else
        {
            //Do nothing
        }

        this.VariantChanged?.Invoke(this.CurrentVariant);
        result = true;
    }
    else
    {
        this._logService?.Info<CharacterSelectionService>(
            $"Character variant transition to {targetVariant} rejected by active validator.");
        result = false;
    }
}
```

---

#### `[CRIT-03]` Application Focus Loss (`Alt-Tab`) Strands Player Input Without Opening Pause Menu or Supporting Click-to-Recapture
- **Location:** `src/Runtime/Entities/Player/EntPlayerController.cs` (`res://Entities/Player/EntPlayerController.cs`, lines 235–248 in `_Notification()`, lines 256–295 in `_UnhandledInput()`, and lines 311–322 in `_PhysicsProcess()`) and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` (`res://Core/MainWindow/SysMainGameWindow.cs`, lines 184–220)
- **Issue:** When the OS window loses focus (`NotificationApplicationFocusOut`), `EntPlayerController._Notification` sets `this._isMouseCaptured = false` and `Input.MouseMode = Input.MouseModeEnum.Visible` (`lines 241–242`). However, `SysMainGameWindow` does not open `ScrPauseMenu` on focus loss, and neither `SysMainGameWindow` nor `EntPlayerController` handles `InputEventMouseButton` when the user clicks back into the game window. Because `EntPlayerController` blocks mouse look (`lines 269–271`) and WASD locomotion (`line 311`) whenever `Input.MouseMode != Captured`, and `UiCrosshair` hides automatically, clicking back into the unpaused window leaves the player completely immobile with a visible OS cursor and no menu on screen until they press `Escape` twice.
- **Proposed Fix:** Override `_Notification` in `SysMainGameWindow` to open the modal Pause Menu automatically when focus is lost during active gameplay (`!this._pauseMenuState.IsOpen`), and allow primary left-click (`InputEventMouseButton`) to re-capture the cursor when `EntPlayer` runs standalone without `SysMainGameWindow`.

```csharp
// Before (src/Runtime/Core/MainWindow/SysMainGameWindow.cs — missing _Notification focus-loss guard)
// SysMainGameWindow currently has no _Notification override; focus loss leaves gameplay unpaused with visible cursor.
```

```csharp
// After (add to src/Runtime/Core/MainWindow/SysMainGameWindow.cs)
#region _Notification
/// <summary>
/// Automatically opens the modal Pause Menu when the application window loses OS focus during active gameplay.
/// </summary>
/// <param name="what">The Godot engine notification code.</param>
public override void _Notification(int what)
{
    base._Notification(what);

    if (!Engine.IsEditorHint() && what == (int)Node.NotificationApplicationFocusOut)
    {
        if (!this._pauseMenuState.IsOpen && !this._pauseMenuState.IsQuitRequested)
        {
            bool isMenuOpen = this._pauseMenuState.Open();
            this.ApplyPauseMenuState(isMenuOpen);
        }
        else
        {
            //Do nothing
        }
    }
    else
    {
        //Do nothing
    }
}
#endregion _Notification
```

---

### 🟠 Major (Architecture/Performance)

#### `[MAJ-01]` Runtime In-Place Mutation of Shared Non-Local `CapsuleShape3D` SubResource
- **Location:** `src/Runtime/Entities/Player/EntPlayer.tscn` (`res://Entities/Player/EntPlayer.tscn`, lines 7–9 & 17–19) and `src/Runtime/Entities/Player/EntPlayerController.cs` (`res://Entities/Player/EntPlayerController.cs`, lines 637–644 in `SnapCameraAndCapsuleGeometry()`)
- **Issue:** `CapsuleShape3D_Player` in `EntPlayer.tscn` does not set `resource_local_to_scene = true`, yet `SnapCameraAndCapsuleGeometry()` mutates `capsuleShape.Height = profile.StandingCapsuleHeightMeters` (`1.70f` vs. `1.85f`) directly on `this._collisionShape.Shape`. In Godot 4.x, `SubResource` instances are shared across all instantiations of a cached `PackedScene`. Mutating `Height` in place alters the cached resource for future scene reloads and silently resizes any sibling `EntPlayer`-based actor without updating its `CollisionShape3D.Position.Y`, driving sibling colliders `0.075 m` into the floor.
- **Proposed Fix:** Mark `CapsuleShape3D_Player` with `resource_local_to_scene = true` in `EntPlayer.tscn` and duplicate the `CapsuleShape3D` once in `EntPlayerController._Ready()` so each entity owns an isolated collider instance.

```csharp
// Before (src/Runtime/Entities/Player/EntPlayerController.cs, lines 154 & 637-644)
this._collisionShape = this.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
// ...
if (this._collisionShape.Shape is CapsuleShape3D capsuleShape)
{
    capsuleShape.Height = profile.StandingCapsuleHeightMeters;
}
```

```csharp
// After (isolate CapsuleShape3D in _Ready before any runtime Height mutation)
this._collisionShape = this.GetNodeOrNull<CollisionShape3D>("CollisionShape3D");
if (this._collisionShape != null && this._collisionShape.Shape is CapsuleShape3D sharedCapsule)
{
    if (sharedCapsule.Duplicate() is CapsuleShape3D uniqueCapsule)
    {
        this._collisionShape.Shape = uniqueCapsule;
    }
    else
    {
        //Do nothing
    }
}
else
{
    //Do nothing
}
```

---

#### `[MAJ-02]` Per-Tick `StringName` Native Interop Allocations in `_PhysicsProcess` and Per-Frame `_Process` Dictionary Polling in `UiCrosshair` / `FeatureService`
- **Location:** `src/Runtime/Entities/Player/EntPlayerController.cs` (`res://Entities/Player/EntPlayerController.cs`, lines 878–912 in `UpdateLocomotionAnimation()`), `src/Runtime/UI/Crosshair/UiCrosshair.cs` (`res://UI/Crosshair/UiCrosshair.cs`, lines 136–152 & 207–234), and `src/Runtime/Core/Services/Implementations/FeatureService.cs` (`res://Core/Services/Implementations/FeatureService.cs`, lines 40–115)
- **Issue:**
  1. `EntPlayerController.UpdateLocomotionAnimation()` runs every physics tick (`60 Hz`), passing C# `string` instances to `this._animationPlayer.HasAnimation(targetAnimation)` twice per frame (`lines 888 & 898`) and reading `this._animationPlayer.CurrentAnimation` (`line 899`). In Godot 4 C#, `AnimationMixer.HasAnimation(StringName)` implicitly allocates a managed `StringName` wrapper queued for native finalization on every call (~120 `StringName` finalizer allocations/sec), while `CurrentAnimation` marshals a fresh managed `string` across the C++ bridge every tick even while standing idle.
  2. `UiCrosshair._Process(double delta)` executes on every rendered frame (including while paused because `process_mode = 3`) and queries `this._featureService.IsCrosshairEnabled`, which hashes `"ShowCrosshair"` into `Dictionary<string, bool>.TryGetValue` every frame even though `FeatureService` flags are immutable after construction and `IPauseService.PauseStateChanged` already exists.
- **Proposed Fix:** Pre-allocate `static readonly StringName` animation identifiers and cache `_activeAnimationClip` in `EntPlayerController` (reset on model swap); cache typed boolean fields on `FeatureService`; and drive `UiCrosshair` visibility via `IPauseService.PauseStateChanged` + `_Notification` rather than per-frame polling when `IPauseService` is bound.

```csharp
// Before (src/Runtime/Entities/Player/EntPlayerController.cs, lines 888-905)
if (!this._animationPlayer.HasAnimation(targetAnimation) &&
    !string.Equals(targetAnimation, FirstPersonKinematics.IdleAnimationName, StringComparison.Ordinal))
{
    targetAnimation = FirstPersonKinematics.WalkAnimationName;
}
else
{
    //Do nothing
}

if (this._animationPlayer.HasAnimation(targetAnimation) &&
    this._animationPlayer.CurrentAnimation != targetAnimation)
{
    this._animationPlayer.Play(targetAnimation, 0.15);
}
```

```csharp
// After (cache active clip name and resolve pre-allocated StringName without per-tick interop marshaling)
if (!string.Equals(this._lastRequestedAnimation, targetAnimation, StringComparison.Ordinal))
{
    StringName targetClipName = EntPlayerController.ResolveCachedAnimationStringName(targetAnimation);

    if (!this._animationPlayer.HasAnimation(targetClipName) &&
        !string.Equals(targetAnimation, FirstPersonKinematics.IdleAnimationName, StringComparison.Ordinal))
    {
        targetAnimation = FirstPersonKinematics.WalkAnimationName;
        targetClipName = EntPlayerController.WalkClipStringName;
    }
    else
    {
        //Do nothing
    }

    if (this._animationPlayer.HasAnimation(targetClipName))
    {
        this._animationPlayer.Play(targetClipName, 0.15);
        this._lastRequestedAnimation = targetAnimation;
    }
    else
    {
        //Do nothing
    }
}
else
{
    //Do nothing
}
```

---

#### `[MAJ-03]` Upward Parent-Name String Coupling, Fragile Deep UI Paths, Concrete Service Fallback in `SysMainGameWindow`, and Unscoped Mesh Shadow Traversal
- **Location:** `src/Runtime/Entities/Player/EntPlayerController.cs` (lines 406–430 `HasAncestorMainWindow()`, line 552 & lines 721–754 `ConfigureMeshShadows()`), `src/Runtime/UI/Menus/PauseMenu/ScrPauseMenuController.cs` (lines 41–56 & 125–165), and `src/Runtime/Core/MainWindow/SysMainGameWindow.cs` (lines 4 & 101–102)
- **Issue:** Four structural coupling hazards violate decoupled composition and "Call down, signal up":
  1. **Upward Parent Walk (`EntPlayerController.cs:411–429`):** `HasAncestorMainWindow()` walks `GetParent()` comparing `current.Name.ToString() == "SysMainGameWindow"`. Renaming the host node or mounting `Lvl01Showcase` under an intermediate `LevelContainer` inside another host scene silently breaks pause input routing.
  2. **Deep Hardcoded UI Paths (`ScrPauseMenuController.cs:41–56`):** Four 4-level paths (`"CenterContainer/ModalPanel/ContentLayout/..."`) fail silently with zero `Warn` diagnostics if a designer inserts a `MarginContainer` or `Panel`.
  3. **Concrete Service Instantiation (`SysMainGameWindow.cs:4, 101–102`):** `SysMainGameWindow` imports `Core.Services.Implementations` and executes `?? new PauseService(this.GetTree(), this._logService)`, creating a private `PauseService` instance that `EntPlayerController` and `UiCrosshair` cannot observe via `ServiceLocator.Provider`.
  4. **Unscoped Shadow Rewrite (`EntPlayerController.cs:552`):** `this.ConfigureMeshShadows(this)` traverses the entire `EntPlayer` hierarchy instead of `activeModel`, which will overwrite `CastShadow` on any future weapon, hand augmentation, or VFX `MeshInstance3D` mounted under `CameraPivot`.
- **Proposed Fix:** Track modal pause coordinator ownership on `IPauseService` (eliminating `HasAncestorMainWindow()` and the private `new PauseService(...)` fallback), scope `ConfigureMeshShadows(activeModel)` strictly to the instanced character model subtree, and replace deep UI paths in `ScrPauseMenuController` with `[Export]` node references (or `%UniqueName` lookups) backed by warning logs when missing.

```csharp
// Before (src/Runtime/Entities/Player/EntPlayerController.cs, lines 548-553)
Node animationSearchRoot = activeModel ?? this;
this._animationPlayer = this.FindFirstChildOfType<AnimationPlayer>(animationSearchRoot)
    ?? this.FindFirstChildOfType<AnimationPlayer>(this);

this.ConfigureMeshShadows(this);
```

```csharp
// After (scope AnimationPlayer lookup and shadow configuration strictly to activeModel)
if (activeModel != null)
{
    this._animationPlayer = this.FindFirstChildOfType<AnimationPlayer>(activeModel);
    this.ConfigureMeshShadows(activeModel);
}
else
{
    this._animationPlayer = null;
}
```

---

#### `[MAJ-04]` Unimplemented Tactical Pause Simulation Freeze and Unconditional `Engine.TimeScale = 1.0` Overwrite
- **Location:** `src/Runtime/Core/Services/Implementations/PauseService.cs` (`res://Core/Services/Implementations/PauseService.cs`, lines 146–161 & 198–240) and `src/Runtime/Entities/Player/EntPlayerController.cs` (lines 304–350)
- **Issue:** `PauseService` exposes `SetTacticalPause(bool)`, `ToggleTacticalPause()`, and `GameplayTimeScale` (`0.0f` when `IsTacticalPaused == true`), while `FeatureConfig` defines `CombatPause`. However:
  1. `PauseService.SetTacticalPause` never checks `IFeatureService.IsCombatPauseEnabled`.
  2. `PauseService.ApplyEnginePauseState` unconditionally sets `Engine.TimeScale = 1.0` on every pause change (`line 203`), clobbering any custom slow-motion or diagnostic `Engine.TimeScale` value, while leaving `SceneTree.Paused = false` during tactical pause.
  3. `EntPlayerController._PhysicsProcess` ignores `this._pauseService.IsTacticalPaused` and `GameplayTimeScale`, so activating tactical pause has zero effect on player physics or animation playback.
- **Proposed Fix:** Inject `IFeatureService?` into `PauseService` to gate `SetTacticalPause` on `IsCombatPauseEnabled`, remove the hardcoded `Engine.TimeScale = 1.0` overwrite unless restoring a `PauseService`-owned scale modification, and scale or halt locomotion/animations in `EntPlayerController._PhysicsProcess` when `GameplayTimeScale <= 0.0f`.

```csharp
// Before (src/Runtime/Core/Services/Implementations/PauseService.cs, lines 148-160 & 202-204)
public void SetTacticalPause(bool paused)
{
    if (this.IsTacticalPaused != paused)
    {
        this.IsTacticalPaused = paused;
        this.ApplyEnginePauseState(false);
        this._logService?.Info<PauseService>($"Tactical pause state changed: IsTacticalPaused={this.IsTacticalPaused}.");
        this.PauseStateChanged?.Invoke(this.IsSystemPaused, this.IsTacticalPaused);
    }
    else
    {
        //Do nothing
    }
}
```

```csharp
// After
public void SetTacticalPause(bool paused)
{
    bool isAllowed = !paused || this._featureService == null || this._featureService.IsCombatPauseEnabled;

    if (isAllowed && this.IsTacticalPaused != paused)
    {
        this.IsTacticalPaused = paused;
        this.ApplyEnginePauseState(false);
        this._logService?.Info<PauseService>($"Tactical pause state changed: IsTacticalPaused={this.IsTacticalPaused}.");
        this.PauseStateChanged?.Invoke(this.IsSystemPaused, this.IsTacticalPaused);
    }
    else
    {
        //Do nothing
    }
}
```

---

#### `[MAJ-05]` Fragmented `user://settings.cfg` File I/O Across Services and Overly Broad User CLI Argument Persistence Block
- **Location:** `src/Runtime/Core/Services/Implementations/FeatureService.cs` (lines 22 & 249–280) and `src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs` (lines 30, 291–350, & 358–460)
- **Issue:**
  1. Both `FeatureService` and `CharacterSelectionService` independently define `"user://settings.cfg"` and execute separate `ConfigFile.Load` / `ConfigFile.Save` operations without a shared `ISettingsService`. As audio volume, mouse sensitivity, and keybind remapping are added, uncoordinated read-modify-write passes across services risk overwriting sibling INI sections or duplicating I/O error handling.
  2. `CharacterSelectionService.IsInteractivePersistenceActive()` sets `bool isAutomatedInvocation = userArgs.Length > 0;` (`line 303`). If an end user or storefront launcher (Steam/GOG/shortcut) passes **any** custom user argument after `--`, character selection persistence is silently disabled for the entire session.
- **Proposed Fix:** Extract a centralized `ISettingsService` (`SettingsService`) owning `ConfigFile` load/save synchronization for `user://settings.cfg`, and restrict `userArgs` automation detection to explicit test flags (such as `--e2e` or `--no-persist`) rather than rejecting all non-empty `OS.GetCmdlineUserArgs()`.

```csharp
// Before (src/Runtime/Core/Services/Implementations/CharacterSelectionService.cs, lines 301-304)
string[] userArgs = OS.GetCmdlineUserArgs();
string[] engineArgs = OS.GetCmdlineArgs();
bool isAutomatedInvocation = userArgs.Length > 0;
```

```csharp
// After (only disable persistence for explicit automation flags in userArgs or engineArgs)
string[] userArgs = OS.GetCmdlineUserArgs();
string[] engineArgs = OS.GetCmdlineArgs();
bool isAutomatedInvocation = CharacterSelectionService.ContainsAutomationFlag(userArgs) ||
                             CharacterSelectionService.ContainsAutomationFlag(engineArgs);
```

---

#### `[MAJ-06]` Concurrent `log4net` Repository Reconfiguration Race in Parallel Tests and `O(N)` `GodotAppender` Ring-Buffer Eviction
- **Location:** `src/Runtime/Core/Services/Implementations/Log4NetLogService.cs` (lines 85–104 & 227–321), `src/Runtime/Core/Services/Implementations/GodotAppender.cs` (lines 34 & 86–98), and `src/Runtime.Tests/PauseMenuTests.cs` (lines 18–20, 116, 162–163, & 250)
- **Issue:** `MSTestSettings.cs` configures `[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]`. Unlike `CoreServicesTests`, `PauseMenuTests` omits `[DoNotParallelize]` while two of its test methods concurrently instantiate `new Log4NetLogService(...)` and assert against the static `GodotAppender.GetRecentLogs(20)` buffer. Because `Log4NetLogService` mutates global `GlobalContext.Properties["LogFilePath"]` and calls `XmlConfigurator.Configure(repository, ...)` without synchronization on every constructor invocation, parallel test threads reset the shared `log4net` `Hierarchy` appenders concurrently (observed taking `368 ms` of lock contention vs. `4 ms` sequential, and risking dropped log lines mid-reconfiguration). Additionally, `GodotAppender.Append` calls `List<string>.RemoveAt(0)` (`line 90`), shifting 63 array elements on every log statement after 64 messages.
- **Proposed Fix:** Synchronize one-time `ILoggerRepository` configuration in `Log4NetLogService` behind a static lock (skipping re-configuration when already configured unless explicitly requested), replace `List<string>` in `GodotAppender` with an `O(1)` circular array buffer, and annotate `PauseMenuTests` (or any test asserting static `GodotAppender` state) with `[DoNotParallelize]`.

```csharp
// Before (src/Runtime/Core/Services/Implementations/GodotAppender.cs, lines 86-98)
lock (GodotAppender._syncRoot)
{
    if (GodotAppender._recentLogs.Count >= GodotAppender.MaxBufferedLogs)
    {
        GodotAppender._recentLogs.RemoveAt(0);
    }
    else
    {
        //Do nothing
    }

    GodotAppender._recentLogs.Add(message);
}
```

```csharp
// After (O(1) fixed-capacity circular ring buffer using _ringBuffer, _writeIndex, and _count)
lock (GodotAppender._syncRoot)
{
    GodotAppender._ringBuffer[GodotAppender._writeIndex] = message;
    GodotAppender._writeIndex = (GodotAppender._writeIndex + 1) % GodotAppender.MaxBufferedLogs;

    if (GodotAppender._count < GodotAppender.MaxBufferedLogs)
    {
        GodotAppender._count++;
    }
    else
    {
        //Do nothing
    }
}
```

---

### 🟡 Minor (Style/Typing/Readability)

#### `[MIN-01]` Single-Contact `TestMove` Normal Check in `HasExpansionHeadroom` Can Miss Wall-Ceiling Corner Contacts
- **Location:** `src/Runtime/Entities/Player/EntPlayerController.cs` (`res://Entities/Player/EntPlayerController.cs`, lines 578–605 in `HasExpansionHeadroom()`)
- **Issue:** `this.TestMove(this.GlobalTransform, upwardSweep, collision)` uses default `maxCollisions = 1` and only evaluates `collision.GetNormal().Y < -0.1f` (contact index `0`). If the player capsule simultaneously touches a vertical wall (`Normal.Y == 0.0f`) as contact `0` while sweeping `+0.17 m` upward into a low ceiling overhang (`Normal.Y == -1.0f`) as contact `1`, `GetNormal().Y < -0.1f` evaluates to `false` and allows the taller `1.85 m` male capsule to clip into the overhang.
- **Proposed Fix:** Pass `maxCollisions: 4` to `TestMove` and iterate `0 .. collision.GetCollisionCount() - 1` checking whether any contact normal satisfies `GetNormal(contactIndex).Y < -0.1f`.

```csharp
// Before (src/Runtime/Entities/Player/EntPlayerController.cs, lines 588-597)
bool hit = this.TestMove(this.GlobalTransform, upwardSweep, collision);

if (hit && collision.GetNormal().Y < -0.1f)
{
    result = false;
}
else
{
    //Do nothing
}
```

```csharp
// After
bool hit = this.TestMove(this.GlobalTransform, upwardSweep, collision, 0.001f, false, 4);

if (hit)
{
    int contactCount = collision.GetCollisionCount();
    int contactIndex = 0;

    while (contactIndex < contactCount && result)
    {
        if (collision.GetNormal(contactIndex).Y < -0.1f)
        {
            result = false;
        }
        else
        {
            //Do nothing
        }

        contactIndex++;
    }
}
else
{
    //Do nothing
}
```

---

#### `[MIN-02]` Missing Project-Wide `<Nullable>enable</Nullable>` in `Runtime.csproj` and Missing Global Custom Theme in `project.godot`
- **Location:** `src/Runtime/Runtime.csproj` (lines 2–8) and `src/Runtime/project.godot` (`res://project.godot`, lines 24–35)
- **Issue:**
  1. `Runtime.csproj` omits `<Nullable>enable</Nullable>` (unlike `Runtime.Tests.csproj` line 10), relying on manual `#nullable enable` directives at the top of each `.cs` file. Any newly added file without `#nullable enable` silently loses nullable reference type checking.
  2. `project.godot` omits `[gui] theme/custom="res://UI/Themes/Default.tres"`, forcing individual UI scenes (`ScrPauseMenu.tscn`) to assign `Default.tres` manually and leaving future UI screens or engine popups unstyled if omitted.
- **Proposed Fix:** Add `<Nullable>enable</Nullable>` to `src/Runtime/Runtime.csproj` and register `theme/custom="res://UI/Themes/Default.tres"` under `[gui]` in `src/Runtime/project.godot`.

```xml
<!-- Before (src/Runtime/Runtime.csproj, lines 2-8) -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Configurations>Debug;Release;ExportDebug;ExportRelease</Configurations>
    <Version>0.1.1</Version>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <GenerateDocumentationFile>True</GenerateDocumentationFile>
  </PropertyGroup>

<!-- After -->
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Configurations>Debug;Release;ExportDebug;ExportRelease</Configurations>
    <Version>0.1.1</Version>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <GenerateDocumentationFile>True</GenerateDocumentationFile>
  </PropertyGroup>
```

---

#### `[MIN-03]` Missing Inner Constructor `#region` Wrappers and Multi-Type File Consolidation in `Scripts.Core`
- **Location:** `src/Runtime/Scripts/Core/FirstPersonKinematics.cs` (lines 9–178, 27–37, & 62–72), `src/Runtime/Scripts/Core/CrosshairLayout.cs` (lines 8–74), `src/Runtime/Core/Services/Implementations/GameVersionService.cs` (lines 40–61), `src/Runtime/Core/Services/Implementations/Log4NetLogService.cs` (lines 80–105), and `src/Runtime.Tests/` (`CoreServicesTests.cs:25`, `FirstPersonKinematicsTests.cs:30`, `SmokeTests.cs:26`)
- **Issue:** Repository C# coding standards mandate wrapping every individual constructor and method inside `#region <MemberName>` / `#endregion <MemberName>` within `#region Construction` / `#region Methods`. Six constructors (`LookAngles`, `HorizontalVelocity`, `GameVersionService`, `Log4NetLogService`, and three test classes) omit their inner `#region <ClassName>` wrapper. Additionally, `FirstPersonKinematics.cs` packs five public types (`LookAngles`, `HorizontalVelocity`, `CharacterModelVariant`, `CharacterRigProfile`, and `FirstPersonKinematics`) into one 765-line file.
- **Proposed Fix:** Add inner `#region <ConstructorName>` / `#endregion <ConstructorName>` blocks around each constructor and split value types/enums (`LookAngles.cs`, `HorizontalVelocity.cs`, `CharacterModelVariant.cs`, `CharacterRigProfile.cs`, `CrosshairBounds.cs`) into dedicated files under `src/Runtime/Scripts/Core/` (updating `<Compile Include=... />` links in `Runtime.Tests.csproj`).

```csharp
// Before (src/Runtime/Core/Services/Implementations/GameVersionService.cs, lines 38-62)
        #region Construction

        /// <summary>
        /// Initializes a new instance of the <see cref="GameVersionService"/> class.
        /// </summary>
        public GameVersionService(string? versionOverride = null, string? buildNumberOverride = null)
        {
            // ...
        }

        #endregion Construction
```

```csharp
// After
        #region Construction

        #region GameVersionService
        /// <summary>
        /// Initializes a new instance of the <see cref="GameVersionService"/> class.
        /// </summary>
        public GameVersionService(string? versionOverride = null, string? buildNumberOverride = null)
        {
            // ...
        }
        #endregion GameVersionService

        #endregion Construction
```

## 4. Proposed Feature Refactoring Plan (Actionable Tasks)
- [x] **Phase 1: Immediate Stabilization (Critical Fixes)**
  - [x] **`[CRIT-01]` Startup Variant Fallback:** Handle `ApplyCharacterVariant(initialVariant) == false` in `EntPlayerController._Ready()` by falling back to `CharacterModelVariant.Female` and syncing `ICharacterSelectionService`.
  - [x] **`[CRIT-02]` Pre-Validated Variant Switching:** Replace optimistic mutation + re-entrant rollback in `CharacterSelectionService.SetVariant` with pre-transition validation predicates (`RegisterTransitionValidator`) and add an `MSTest` regression test verifying downstream subscriber event ordering on rejected `Female -> Male` swaps.
  - [x] **`[CRIT-03]` Focus-Loss Pause & Recapture:** Override `_Notification(NotificationApplicationFocusOut)` in `SysMainGameWindow` to auto-open `ScrPauseMenu` during unpaused gameplay, and add primary mouse-click recapture fallback in `EntPlayerController` when running standalone.
- [x] **Phase 2: Architectural Decoupling & Performance**
  - [x] **`[MAJ-01]` Localize Player Collider Resource:** Set `resource_local_to_scene = true` on `CapsuleShape3D_Player` in `EntPlayer.tscn` and duplicate `CapsuleShape3D` per `EntPlayerController` instance in `_Ready()`.
  - [x] **`[MAJ-02]` Eliminate Per-Frame Interop & Polling Overhead:** Pre-allocate `StringName` animation clip constants and cache `_lastRequestedAnimation` in `EntPlayerController`; cache boolean fields in `FeatureService`; make `UiCrosshair` event-driven via `IPauseService.PauseStateChanged`.
  - [x] **`[MAJ-03]` Decouple Scene Hierarchy & Shadow Scope:** Remove `HasAncestorMainWindow()` upward parent-name walking in favor of `IPauseService` coordinator state, remove concrete `new PauseService(...)` from `SysMainGameWindow`, bind `ScrPauseMenuController` controls via `[Export]` or `%UniqueNames` with missing-node warnings, and restrict `ConfigureMeshShadows` to `activeModel`.
  - [x] **`[MAJ-04]` Complete Tactical Pause Contract:** Gate `PauseService.SetTacticalPause` via `IFeatureService.IsCombatPauseEnabled`, stop clobbering global `Engine.TimeScale = 1.0`, and honor `GameplayTimeScale` in `EntPlayerController._PhysicsProcess`.
  - [x] **`[MAJ-05]` Centralize `ISettingsService`:** Consolidate `user://settings.cfg` `ConfigFile` I/O from `FeatureService` and `CharacterSelectionService` into a singleton `ISettingsService`, and narrow `OS.GetCmdlineUserArgs()` persistence suppression to explicit automation flags.
  - [x] **`[MAJ-06]` Thread-Safe Logger & O(1) Ring Buffer:** Guard `Log4NetLogService` repository configuration with a static lock, convert `GodotAppender._recentLogs` to an `O(1)` circular array, and add `[DoNotParallelize]` to `PauseMenuTests`.
- [x] **Phase 3: Polish & Static Typing**
  - [x] **`[MIN-01]` Multi-Contact Headroom Sweep:** Upgrade `EntPlayerController.HasExpansionHeadroom` to inspect `maxCollisions: 4` contacts via `collision.GetNormal(i)`.
  - [x] **`[MIN-02]` Project-Level Nullable & Global Theme:** Enable `<Nullable>enable</Nullable>` in `src/Runtime/Runtime.csproj` and set `[gui] theme/custom="res://UI/Themes/Default.tres"` in `src/Runtime/project.godot`.
  - [x] **`[MIN-03]` C# Standards & File Modularity Cleanup:** Add missing inner `#region <ConstructorName>` wrappers across runtime/test constructors and split `FirstPersonKinematics.cs` / `CrosshairLayout.cs` value structs and enums into dedicated files under `src/Runtime/Scripts/Core/`.

## 5. Open Questions for the Developer
1. **Target Engine Version (`Godot 4.7.2` vs. `Godot 4.8`):** The review prompt specifies `Godot 4.8`, whereas `src/.fgvm-version`, `src/Runtime/Runtime.csproj`, and `src/Runtime/project.godot` are pinned to `4.7.2-stable-mono`. Should the repository remain locked on `4.7.2-stable-mono` for current milestones, or is an engine upgrade to `4.8` planned next?
2. **Tactical Pause (`CombatPause` / `IsTacticalPaused`) Scope in `BodyFPS`:** `PauseService` and `FeatureConfig.tres` include `IsTacticalPaused` and `CombatPause = true` inherited from the tactical template. Is active gameplay tactical pause (freezing world entities while keeping free-look or HUD active) planned for `BodyFPS`, or should tactical pause APIs be trimmed/deferred in favor of modal system pause only?
3. **Dynamic Level Mounting (`LevelContainer` & `ISceneManagementService`):** `SysMainGameWindow.tscn` currently instances `Lvl01Showcase.tscn` directly as a static child node per `ADR-0001`. Will upcoming milestones (`JumpingAndCrouching`, `FirstPersonStagedWeapons`) remain inside `Lvl01Showcase`, or should `SysMainGameWindow` introduce a `LevelContainer` node and `ISceneManagementService` now to support level reloads and multi-arena testing?
4. **Unused Template Feature Flags in `FeatureConfig.tres`:** `ChromaticAberration`, `GlitchEffect`, and `EnableMusic` are serialized in `FeatureConfig.tres` with no active runtime consumers in `src/Runtime/`. Should these remain reserved for upcoming audio/post-processing milestones, or be pruned to keep `FeatureConfig` strictly aligned with the untextured showcase scope?

## 6. `v1.0.0` Closure & Empirical Verification Summary (2026-12-11)
- **Toolchain Pin:** Confirmed locked on Godot `4.7.2-stable-mono` (`src/.fgvm-version`) and `.NET 10` (`Godot.NET.Sdk/4.7.2`).
- **Closure Verification:** All `12` findings (`[CRIT-01..03]`, `[MAJ-01..06]`, `[MIN-01..03]`) are implemented and verified across `src/Runtime/` and `src/Runtime.Tests/` (`dotnet build src/Runtime.sln -c Debug -warnaserror` -> `0` warnings, `0` errors; `dotnet test src/Runtime.sln -c Release` -> `69/69` tests passing) as part of [`2026-12-09_CharacterSelectionWithPreview.md`](./2026-12-09_CharacterSelectionWithPreview.md) and [`2026-12-10_GitHubShowcaseReadiness.md`](./2026-12-10_GitHubShowcaseReadiness.md).
