# Game Features Extension Base & Monument 30-Worker Requirement Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a reusable C# Game Features extension base for `CropoutSampleProject` (UE 5.9 + UnrealSharp) and deliver `GF_MonumentRequirement`, requiring ≥ 30 village workers to unlock/place the Strange Monument (`AEndGameBuilding`), auto-rallying 30 workers on placement, and requiring ≥ 30 simultaneous on-site builders over ~12 seconds with live UI feedback and clean runtime hot-toggle rollback.

**Architecture:** A thin, gameplay-agnostic C++ bridge in `CropoutSampleProject` exposes `UGameFeaturesSubsystem` state control, a `WorldActionBase`-style `UGameFeatureAction_ManagedWorldAction` (`AddToWorld`/`RemoveFromWorld` C# virtuals), and `UWidgetTree` helpers. `ManagedCropoutSampleProject` wires `UGameFrameworkComponentManager` receivers and a generic `UCropoutBuildingExtensionSubsystem` (`UCSWorldSubsystem`), while `Plugins/GameFeatures/GF_MonumentRequirement/` implements all Monument-specific rules, UI, and cheats in an isolated one-way-dependent C# assembly plus a standard `UGameFeatureData` asset.

**Tech Stack:** Unreal Engine 5.9 (`E:/Games/UE_5.9`), UnrealSharp (`.NET 10.0`), `GameFeatures` & `ModularGameplay` plugins, UMG/CommonUI, Editor Python headless PIE verification.

**Spec:** `docs/superpowers/specs/2026-12-27-game-features-monument-requirement-design.md`

## Global Constraints

- Engine & target framework: UE `5.9` (`E:/Games/UE_5.9`), C# `TargetFramework` `net10.0`.
- Zero feature coupling in base project: `Source/CropoutSampleProject` and `Script/ManagedCropoutSampleProject` MUST NOT contain `GF_MonumentRequirement`, `AEndGameBuilding` special-casing, or hardcoded `30`.
- Strict one-way dependency: `GF_MonumentRequirement.csproj` references `CropoutSampleProject.Glue.csproj` and `ManagedCropoutSampleProject.csproj`; `ManagedCropoutSampleProject.csproj` and `/Game/` assets MUST NEVER reference `GF_MonumentRequirement`.
- UnrealSharp `BlueprintNativeEvent` export rule: `K2_AddToWorld` and `K2_RemoveFromWorld` on `UGameFeatureAction_ManagedWorldAction` MUST NOT have `BlueprintCallable` (otherwise `FunctionExporter.cs` omits `virtual`), and UnrealSharp's `NameMapper.cs` strips `K2_` so C# overrides are named `AddToWorld(UWorld world)` and `RemoveFromWorld(UWorld world)`.
- Global reflection package rule: `bEnableNamespaceSupport` remains `false`; all C# `[UClass]`/`[UStruct]`/`[UEnum]` types in the GFP live in `/Script/UnrealSharp` and MUST use the `GFMonument_` prefix.
- No runtime `.dll` unloading: Do not call `UCSManagedAssembly::UnloadAssembly()` at runtime; assemblies stay loaded while GFP lifecycle activates/deactivates actions and components.
- Cook & discovery rules: `Config/DefaultGame.ini` keeps `bCookMapsOnly=True` and MUST register `GameFeatureData` with `CookRule=AlwaysCook` in `AssetManagerSettings`; `GF_MonumentRequirement.uplugin` MUST set `"ExplicitlyLoaded": true`, `"EnabledByDefault": true`, `"BuiltInInitialFeatureState": "Active"`, and be enabled in `CropoutSampleProject.uproject`.
- Relative MSBuild import depth: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GF_MonumentRequirement.csproj` MUST import `..\..\..\..\UnrealSharp\UnrealSharp.Shared.props`.

## Review Focus

1. **Placement preview ghost (`PlacementMode`) spawns floating status UI prematurely:** `ACropoutPlayer.BeginBuild` calls `SpawnActor` (firing `BeginPlay`) one line *before* `BuildPreview.PlacementMode()` adds the `"PlacementMode"` tag; `UGFMonument_SiteComponent` must lazily create its `UWidgetComponent` only when `Owner.ActorHasTag("Build") && !Owner.ActorHasTag("PlacementMode")` (tested in Task 4).
2. **`UBuildItemWidget` async `TargetClass.LoadAsync()` race leaves Monument unlocked on first menu open:** `InitializeFrom` calls `CheckIfItemEnabled()` before `InteractableClass = await TableData.TargetClass.LoadAsync()` completes; `UpdateVisuals()` must call `CheckIfItemEnabled()` immediately after `await` (tested in Task 2 & Task 4).
3. **Dragging 1 worker away mid-construction (`30 -> 29`) fails to pause progress or kicks remaining 29 workers to `Idle`:** `UProgressConstructionTask` must notify `NotifyBuilderStopped` on `ReceiveAbortAI`/exit, and `ABuilding.ProgressConstruct` must return remaining progress `> 0` without incrementing `ProgressionState` when `< 30` builders are active (tested in Task 3 & Task 4).
4. **Deactivating `GF_MonumentRequirement` while Build Menu is open or Monument is partially built leaves stale UI/locks:** `RemoveFromWorld` and component `EndPlay` must destroy the floating `UWidgetComponent`, restore `Txt_Title.Text = TableData.Title`, re-evaluate `SetIsInteractionEnabled`, and let 1 worker finish construction at vanilla speed (tested in Task 4).
5. **Re-activating `GF_MonumentRequirement` mid-session in an active `Village` world misses existing `UWorld` or existing `AEndGameBuilding`:** `UGameFeatureAction_ManagedWorldAction` must iterate already-running `GEngine->GetWorldContexts()` game worlds on activation, and `AInteractable.BeginPlay` must register `AddReceiver(this)` unconditionally so `AddComponents` attaches `UGFMonument_SiteComponent` to already-spawned buildings (tested in Task 1 & Task 4).

---

### Task 1: Project Configuration & Thin C++ GameFeatures / UMG Bridge

**Files:**
- Modify: `CropoutSampleProject.uproject`
- Modify: `Config/DefaultGame.ini`
- Modify: `Source/CropoutSampleProject/CropoutSampleProject.Build.cs`
- Create: `Source/CropoutSampleProject/Public/CropoutGameFeaturesLibrary.h`
- Create: `Source/CropoutSampleProject/Private/CropoutGameFeaturesLibrary.cpp`
- Create: `Source/CropoutSampleProject/Public/GameFeatureAction_ManagedWorldAction.h`
- Create: `Source/CropoutSampleProject/Private/GameFeatureAction_ManagedWorldAction.cpp`
- Create: `Source/CropoutSampleProject/Public/CropoutWidgetTreeLibrary.h`
- Create: `Source/CropoutSampleProject/Private/CropoutWidgetTreeLibrary.cpp`

**Interfaces:**
- Consumes: UE 5.9 `GameFeatures` (`UGameFeaturesSubsystem`, `UGameFeatureData`, `UGameFeatureAction`, `UGameFeatureAction_AddComponents`, `UGameFeatureAction_AddCheats`), `ModularGameplay`, `UMG` (`UUserWidget`, `UWidgetTree`, `UWidget`).
- Produces (exported via `CropoutSampleProject.Glue` into `UnrealSharp.CropoutSampleProject`):
  - `UCropoutGameFeaturesLibrary`:
    - `public static bool ActivateGameFeature(string pluginName)`
    - `public static bool DeactivateGameFeature(string pluginName)`
    - `public static bool IsGameFeatureActive(string pluginName)`
    - (Editor-only) `public static bool ConfigureGameFeatureDataAsset(string assetPackagePath, TSubclassOf<UGameFeatureAction> worldActionClass, TSoftClassPtr<AActor> targetActorClass, TSoftClassPtr<UActorComponent> componentClass, TSoftClassPtr<UCheatManagerExtension> cheatClass)`
  - `UGameFeatureAction_ManagedWorldAction : UGameFeatureAction`:
    - `protected virtual void AddToWorld(UWorld world)` (from C++ `K2_AddToWorld(UWorld* World)`)
    - `protected virtual void RemoveFromWorld(UWorld world)` (from C++ `K2_RemoveFromWorld(UWorld* World)`)
  - `UCropoutWidgetTreeLibrary`:
    - `public static UWidget ConstructWidgetInTree(UUserWidget ownerWidget, TSubclassOf<UWidget> widgetClass, FName widgetName)`
    - `public static bool SetWidgetTreeRoot(UUserWidget ownerWidget, UWidget rootWidget)`

- [ ] **Step 1: Enable `GameFeatures` and `ModularGameplay` in project config and module build rules**

1. In `CropoutSampleProject.uproject`, add `{"Name": "GameFeatures", "Enabled": true}` and `{"Name": "ModularGameplay", "Enabled": true}` to `"Plugins"`.
2. In `Config/DefaultGame.ini` under `[/Script/Engine.AssetManagerSettings]`, add:
   ```ini
   +PrimaryAssetTypesToScan=(PrimaryAssetType="GameFeatureData",AssetBaseClass="/Script/GameFeatures.GameFeatureData",bHasBlueprintClasses=False,bIsEditorOnly=False,Directories=((Path="/Game")),SpecificAssets=,Rules=(Priority=-1,ChunkId=-1,bApplyRecursively=True,CookRule=AlwaysCook))
   ```
3. In `Source/CropoutSampleProject/CropoutSampleProject.Build.cs`, add `"GameFeatures"`, `"ModularGameplay"`, `"UMG"`, `"Slate"`, `"SlateCore"` to `PublicDependencyModuleNames`, and under `if (Target.bBuildEditor)` add `"UnrealEd"`, `"AssetRegistry"` to `PrivateDependencyModuleNames`.

- [ ] **Step 2: Implement `UGameFeatureAction_ManagedWorldAction` (`WorldActionBase` pattern)**

Create `Public/GameFeatureAction_ManagedWorldAction.h` and `Private/GameFeatureAction_ManagedWorldAction.cpp`:
- Mark class `UCLASS(Abstract, Blueprintable, EditInlineNew, DefaultToInstanced)` with `CROPOUTSAMPLEPROJECT_API`.
- Track per `FGameFeatureStateChangeContext`: `FDelegateHandle GameInstanceStartHandle`, `FDelegateHandle WorldCleanupHandle`, and `TSet<TWeakObjectPtr<UWorld>> ActiveWorlds`.
- In `OnGameFeatureActivating(FGameFeatureActivatingContext& Context)`: bind `FWorldDelegates::OnStartGameInstance` and `FWorldDelegates::OnWorldCleanup`; iterate `GEngine->GetWorldContexts()` and for each `WorldContext` where `Context.ShouldApplyToWorldContext(WorldContext)` and `WorldContext.World()` is a valid `IsGameWorld()` with a valid `GetGameInstance()`, insert into `ActiveWorlds` and call `K2_AddToWorld(World)`.
- In `OnGameFeatureDeactivating(FGameFeatureDeactivatingContext& Context)` and `HandleWorldCleanup(UWorld* World, bool, bool)`: remove delegates/world entries and call `K2_RemoveFromWorld(World)` exactly once per active world.
- Declare `K2_AddToWorld(UWorld* World)` and `K2_RemoveFromWorld(UWorld* World)` with `UFUNCTION(BlueprintNativeEvent, Category = "GameFeature")` (**no** `BlueprintCallable`) and empty `_Implementation` bodies.

- [ ] **Step 3: Implement `UCropoutGameFeaturesLibrary` and `UCropoutWidgetTreeLibrary`**

1. In `CropoutGameFeaturesLibrary.h/.cpp`:
   - `ActivateGameFeature(const FString& PluginName)`: look up URL via `UGameFeaturesSubsystem::Get().GetPluginURLByName(PluginName, PluginURL)`, return `false` if not found, call `LoadAndActivateGameFeaturePlugin(PluginURL, FGameFeaturePluginLoadComplete())`, return `true`.
   - `DeactivateGameFeature(const FString& PluginName)`: look up URL via `GetPluginURLByName`, call `DeactivateGameFeaturePlugin(PluginURL)`, return `true`.
   - `IsGameFeatureActive(const FString& PluginName)`: look up URL via `GetPluginURLByName` and return `UGameFeaturesSubsystem::Get().IsGameFeaturePluginActive(PluginURL)`.
   - `#if WITH_EDITOR` `ConfigureGameFeatureDataAsset(...)`: create/load `UPackage` at `AssetPackagePath` (e.g. `"/GF_MonumentRequirement/GF_MonumentRequirement"`), find or `NewObject<UGameFeatureData>(Package, *AssetName, RF_Public | RF_Standalone)`, clear `GetMutableActionsInEditor()`, add:
     1. `NewObject<UGameFeatureAction>(GFD, WorldActionClass, NAME_None, RF_Transactional)` (if `WorldActionClass` valid),
     2. `NewObject<UGameFeatureAction_AddComponents>(GFD, NAME_None, RF_Transactional)` with one `FGameFeatureComponentEntry` (`ActorClass = TargetActorClass`, `ComponentClass = ComponentClass`, `bClientComponent = true`, `bServerComponent = true`),
     3. `NewObject<UGameFeatureAction_AddCheats>(GFD, NAME_None, RF_Transactional)` with `CheatManagers = { CheatClass }`, `bLoadCheatManagersAsync = false`,
     then mark package dirty, notify `FAssetRegistryModule::AssetCreated(GFD)`, and `UPackage::SavePackage` to `FPackageName::LongPackageNameToFilename(AssetPackagePath, FPackageName::GetAssetPackageExtension())`.
2. In `CropoutWidgetTreeLibrary.h/.cpp`:
   - `ConstructWidgetInTree(UUserWidget* OwnerWidget, TSubclassOf<UWidget> WidgetClass, FName WidgetName = NAME_None)`: guard `OwnerWidget && OwnerWidget->WidgetTree && *WidgetClass`, return `OwnerWidget->WidgetTree->ConstructWidget<UWidget>(WidgetClass, WidgetName)`.
   - `SetWidgetTreeRoot(UUserWidget* OwnerWidget, UWidget* RootWidget)`: guard `OwnerWidget && OwnerWidget->WidgetTree`, assign `OwnerWidget->WidgetTree->RootWidget = RootWidget`, return `true`.

- [ ] **Step 4: Build C++ Editor target and verify UnrealSharp Glue export + clean `AssetManager` startup**

Run:
```powershell
& "E:\Games\UE_5.9\Engine\Build\BatchFiles\Build.bat" CropoutSampleProjectEditor Win64 Development -Project="D:\GitHub\UnrealSharp-Cropout\CropoutSampleProject.uproject" -WaitMutex -NoHotReloadFromIDE
```
Expected: Exit code `0`, and generated glue under `Script/CropoutSampleProject.Glue` (or `Plugins/UnrealSharp/Intermediate/UnrealSharp/UHT/Editor/CropoutSampleProject/`) contains `UCropoutGameFeaturesLibrary`, `UGameFeatureAction_ManagedWorldAction` (`public virtual void AddToWorld` or `protected virtual void AddToWorld`), and `UCropoutWidgetTreeLibrary`.

Then run headless boot check:
```powershell
& "E:\Games\UE_5.9\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" "D:\GitHub\UnrealSharp-Cropout\CropoutSampleProject.uproject" -NullRHI -NoSplash -NoSound -Unattended -NoPause -ExecCmds="Quit" -Log="GFBootCheck.log"
Select-String -Path "D:\GitHub\UnrealSharp-Cropout\Saved\Logs\GFBootCheck.log" -Pattern "LogGameFeatures: Error"
```
Expected: Exit code `0` and zero `LogGameFeatures: Error` matches (proving `GameFeatureData` `AssetManagerSettings` rule is valid).

---

### Task 2: Base Project Generic C# Modular Receivers & Building Extension Hooks

**Files:**
- Create: `Script/ManagedCropoutSampleProject/Core/Extensions/ICropoutPlacementRule.cs`
- Create: `Script/ManagedCropoutSampleProject/Core/Extensions/ICropoutConstructionSiteRule.cs`
- Create: `Script/ManagedCropoutSampleProject/Core/Extensions/CropoutBuildingExtensionSubsystem.cs`
- Modify: `Script/ManagedCropoutSampleProject/Interactable/Interactable.cs`
- Modify: `Script/ManagedCropoutSampleProject/AI/CropoutVillager.cs`
- Modify: `Script/ManagedCropoutSampleProject/Core/CropoutPlayer.cs`
- Modify: `Script/ManagedCropoutSampleProject/UI/Common/BuildItemWidget.cs`
- Modify: `Script/ManagedCropoutSampleProject/Interactable/Building.cs`
- Modify: `Script/ManagedCropoutSampleProject/AI/Tasks/FindBoundsTask.cs`
- Modify: `Script/ManagedCropoutSampleProject/AI/Tasks/ProgressConstructionTask.cs`

**Interfaces:**
- Consumes: `UnrealSharp.ModularGameplay.UGameFrameworkComponentManager`, `UnrealSharp.UnrealSharpCore.UCSWorldSubsystem`.
- Produces (in namespace `ManagedCropoutSampleProject.Core.Extensions`):
  - `public interface ICropoutPlacementRule`:
    - `bool AppliesTo(TSubclassOf<AInteractable> interactableClass);`
    - `bool EvaluatePlacement(TSubclassOf<AInteractable> interactableClass, ACropoutGameMode gameMode, out string requirementNote);`
    - `void OnBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode);`
  - `public interface ICropoutConstructionSiteRule`:
    - `float GetAdditionalConstructionBounds();`
    - `void NotifyBuilderWorking(ACropoutVillager villager);`
    - `void NotifyBuilderStopped(ACropoutVillager villager);`
    - `bool TryFilterConstructionProgress(float rawInvestedTime, out float effectiveInvestedTime);`
  - `[UClass] public partial class UCropoutBuildingExtensionSubsystem : UCSWorldSubsystem`:
    - `public event Action? PlacementRulesChanged;`
    - `public void RegisterPlacementRule(object ownerKey, ICropoutPlacementRule rule)`
    - `public void UnregisterPlacementRules(object ownerKey)`
    - `public void NotifyPlacementRulesChanged()`
    - `public bool EvaluatePlacement(TSubclassOf<AInteractable> interactableClass, ACropoutGameMode gameMode, out string requirementNote)`
    - `public void NotifyBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)`
    - `public static ICropoutConstructionSiteRule? FindSiteRule(ABuilding? building)`

- [ ] **Step 1: Create `ICropoutPlacementRule`, `ICropoutConstructionSiteRule`, and `UCropoutBuildingExtensionSubsystem`**

1. Create the two interfaces with exact signatures above.
2. In `CropoutBuildingExtensionSubsystem.cs`:
   - Store `List<(object OwnerKey, ICropoutPlacementRule Rule)> _placementRules = []`.
   - `RegisterPlacementRule` / `UnregisterPlacementRules` mutate `_placementRules` and invoke `PlacementRulesChanged?.Invoke()`.
   - `EvaluatePlacement`: if `!interactableClass.IsValid`, set `requirementNote = string.Empty` and return `true`. Aggregate matching rules (`rule.AppliesTo(interactableClass)`): join non-empty `note` strings with `"\n"` and return `true` only if all matching rules return `true`.
   - `NotifyBuildingPlaced`: invoke `rule.OnBuildingPlaced(placedBuilding, gameMode)` for each matching rule (`rule.AppliesTo(placedBuilding.Class.As<AInteractable>())` or `placedBuilding.GetType()` check via `TSubclassOf<AInteractable>` constructed from `placedBuilding.Class`).
   - `FindSiteRule(ABuilding? building)`: if `building == null || !building.IsValid()`, return `null`; call `building.GetComponentsByClass<UActorComponent>()` and return the first valid component implementing `ICropoutConstructionSiteRule`.

- [ ] **Step 2: Wire `UGameFrameworkComponentManager` Receiver lifecycle into `AInteractable`, `ACropoutVillager`, and `ACropoutPlayer`**

In `Interactable.cs`, `CropoutVillager.cs`, and `CropoutPlayer.cs`:
- At the **very top** of `BeginPlay()` (before existing logic):
  `GetGameInstanceSubsystem<UGameFrameworkComponentManager>()?.AddReceiver(this);`
- Override/update `EndPlay(EEndPlayReason endPlayReason)` before `base.EndPlay(endPlayReason)`:
  `GetGameInstanceSubsystem<UGameFrameworkComponentManager>()?.RemoveReceiver(this);`

- [ ] **Step 3: Wire placement & UI hooks into `UBuildItemWidget` and `ACropoutPlayer`**

1. In `BuildItemWidget.cs`:
   - After `InteractableClass = await TableData.TargetClass.LoadAsync();` inside `UpdateVisuals()`, call `CheckIfItemEnabled();` (fixes Review Focus #2 async load race).
   - In `Construct()`, subscribe to `gameMode.OnUpdateVillagers += OnVillagersUpdated;` and `GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>().PlacementRulesChanged += CheckIfItemEnabled;`.
   - Override `Destruct()` to unsubscribe `OnResourceChanged`, `OnVillagersUpdated`, and `PlacementRulesChanged` cleanly before `base.Destruct()`.
   - Add `[UFunction] private void OnVillagersUpdated(int villagerCount) => CheckIfItemEnabled();`.
   - In `CheckIfItemEnabled()`:
     ```csharp
     bool canAfford = gameMode.CanAfford(TableData.Cost);
     bool passesRules = true;
     string note = string.Empty;
     UCropoutBuildingExtensionSubsystem? ext = GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>();
     if (ext != null && InteractableClass.IsValid)
     {
         passesRules = ext.EvaluatePlacement(InteractableClass, gameMode, out note);
     }
     Txt_Title.Text = string.IsNullOrEmpty(note) ? TableData.Title : $"{TableData.Title}\n{note}";
     _enableBuilding = canAfford && passesRules;
     SetIsInteractionEnabled(_enableBuilding);
     ```
2. In `CropoutPlayer.cs` `SpawnBuildTarget()`:
   - Query `UCropoutBuildingExtensionSubsystem? ext = GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>();`.
   - Return early if `ext != null && !ext.EvaluatePlacement(_targetSpawnClass, gameMode, out _)`.
   - After `gameMode.PayForBuilding(_resourceCost);`, call `ext?.NotifyBuildingPlaced(interactable, gameMode);`.

- [ ] **Step 4: Wire construction site hooks into `UFindBoundsTask`, `UProgressConstructionTask`, and `ABuilding`**

1. In `FindBoundsTask.cs`: if `target is ABuilding building && UCropoutBuildingExtensionSubsystem.FindSiteRule(building) is { } siteRule`, add `siteRule.GetAdditionalConstructionBounds()` to `bounds`.
2. In `ProgressConstructionTask.cs`:
   - Track `_activeVillager` and `_activeBuilding` fields on the task instance (`UProgressConstructionTask` instances in `UCropoutBaseTask` — check whether `bCreateNodeInstance = true` or per-actor lookup; if BT tasks are shared across AI instances unless instanced, pass `(villager, building)` directly and in `ReceiveAbortAI(AAIController ownerController, APawn controlledPawn)` resolve `controlledPawn as ACropoutVillager` and `UBTFunctionLibrary.GetBlackboardValueAsActor(this, TargetBuild) as ABuilding` rather than storing mutable fields on a shared node!).
   - Specifically:
     - Do **not** store per-pawn fields on `UProgressConstructionTask`; instead resolve `(villager, building)` locally:
     - At the start of `ContinueConstruction(ACropoutVillager villager, ABuilding building)`: call `UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderWorking(villager);`.
     - In `WaitForWork(1.0f, () => ...)` when exiting early (invalid/target changed) or after finishing construction (`Interact() <= 0` or `!building.ActorHasTag("Build")`): call `UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderStopped(villager);`.
     - Override `public override void ReceiveAbortAI(AAIController ownerController, APawn controlledPawn)`: if `controlledPawn is ACropoutVillager v`, check `UBTFunctionLibrary.GetBlackboardValueAsActor(this, TargetBuild) as ABuilding ?? v.Target as ABuilding` and call `NotifyBuilderStopped(v)`, then `FinishAbort()`.
3. In `Building.cs` `ProgressConstruct(float investedTime)`:
   - Compute `int lastStage = MeshList.Count - 1;`.
   - If `UCropoutBuildingExtensionSubsystem.FindSiteRule(this) is { } siteRule`:
     - If `!siteRule.TryFilterConstructionProgress(investedTime, out float effectiveTime)`, return `Math.Max(0.01f, lastStage - ProgressionState);` without modifying `ProgressionState`.
     - Otherwise set `investedTime = effectiveTime;`.

- [ ] **Step 5: Build `ManagedCropoutSampleProject.sln` and verify zero domain leakage**

Run:
```powershell
dotnet build "D:\GitHub\UnrealSharp-Cropout\Script\ManagedCropoutSampleProject.sln" -c Debug
Select-String -Path "D:\GitHub\UnrealSharp-Cropout\Script\ManagedCropoutSampleProject\**\*.cs" -Pattern "GF_Monument|GFMonument|30"
```
Expected: `dotnet build` succeeds with `0 Error(s)`, and `Select-String` returns zero matches for `GF_Monument`, `GFMonument`, or hardcoded `30` in `ManagedCropoutSampleProject`.

---

### Task 3: `GF_MonumentRequirement` Game Feature Plugin & `UGameFeatureData` Asset

**Files:**
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/GF_MonumentRequirement.uplugin`
- Modify: `CropoutSampleProject.uproject`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GF_MonumentRequirement.csproj`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentModule.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentConfig.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentPlacementRule.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentWorldAction.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentStatusWidget.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentSiteComponent.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GFMonumentCheatExtension.cs`
- Create: `Plugins/GameFeatures/GF_MonumentRequirement/Content/GF_MonumentRequirement.uasset`

**Interfaces:**
- Consumes: Task 1 (`UCropoutGameFeaturesLibrary`, `UGameFeatureAction_ManagedWorldAction`, `UCropoutWidgetTreeLibrary`) and Task 2 (`ICropoutPlacementRule`, `ICropoutConstructionSiteRule`, `UCropoutBuildingExtensionSubsystem`).
- Produces:
  - `Plugins/GameFeatures/GF_MonumentRequirement/Content/GF_MonumentRequirement.uasset` (`UGameFeatureData`)
  - `/Script/UnrealSharp.GFMonument_WorldAction_C`
  - `/Script/UnrealSharp.GFMonument_SiteComponent_C`
  - `/Script/UnrealSharp.GFMonument_StatusWidget_C`
  - `/Script/UnrealSharp.GFMonument_CheatExtension_C`

- [ ] **Step 1: Scaffold `GF_MonumentRequirement.uplugin`, enable in `.uproject`, and create `GF_MonumentRequirement.csproj`**

1. Create `Plugins/GameFeatures/GF_MonumentRequirement/GF_MonumentRequirement.uplugin` with:
   - `"CanContainContent": true`, `"ExplicitlyLoaded": true`, `"EnabledByDefault": true`, `"BuiltInInitialFeatureState": "Active"`, `"Plugins": [{ "Name": "UnrealSharp", "Enabled": true }]`.
2. Add `{"Name": "GF_MonumentRequirement", "Enabled": true}` to `CropoutSampleProject.uproject`.
3. Create `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GF_MonumentRequirement.csproj`:
   ```xml
   <Project Sdk="Microsoft.NET.Sdk">
     <Import Project="..\..\..\..\UnrealSharp\UnrealSharp.Shared.props" />
     <PropertyGroup>
       <TargetFramework>net10.0</TargetFramework>
       <ImplicitUsings>enable</ImplicitUsings>
       <Nullable>enable</Nullable>
     </PropertyGroup>
     <ItemGroup>
       <ProjectReference Include="..\..\..\..\..\Script\CropoutSampleProject.Glue\CropoutSampleProject.Glue.csproj" />
       <ProjectReference Include="..\..\..\..\..\Script\ManagedCropoutSampleProject\ManagedCropoutSampleProject.csproj" />
     </ItemGroup>
   </Project>
   ```
4. Create `GFMonumentModule.cs` implementing `IModuleInterface` (`FGFMonumentModule`).

- [ ] **Step 2: Implement `GFMonumentConfig`, `FGFMonument_PlacementRule`, and `UGFMonument_WorldAction` (Single Source of Truth)**

1. In `GFMonumentConfig.cs`:
   - Define `public sealed record FGFMonumentConfig(int RequiredWorkers = 30, float TargetBuildDurationSeconds = 12.0f, float ExtraConstructionBounds = 650.0f)`.
   - Define `internal static class GFMonumentConfigRegistry` storing `Dictionary<UWorld, FGFMonumentConfig>` with `Set(UWorld world, FGFMonumentConfig config)`, `Get(UWorld? world)` (returning defaults if not set), `UpdateRequiredWorkers(UWorld world, int requiredWorkers)`, and `Remove(UWorld world)`.
2. In `GFMonumentPlacementRule.cs`:
   - `AppliesTo(TSubclassOf<AInteractable> cls)`: `cls.IsValid && cls.IsChildOf(typeof(AEndGameBuilding))`.
   - `EvaluatePlacement(...)`: read `int required = GFMonumentConfigRegistry.Get(gameMode.World).RequiredWorkers;`, compute live villager count (`Math.Max(gameMode.VillagerCount, liveVillagerActorsCount)` via `UGameplayStatics.GetAllActorsOfClass<ACropoutVillager>(out var villagers)`), set `requirementNote = $"需 {required} 工人 (当前 {count}/{required})"`, return `count >= required`.
   - `OnBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)`: read `int required = GFMonumentConfigRegistry.Get(gameMode.World).RequiredWorkers;`, query all valid `ACropoutVillager`s, sort by `(v.CurrentJob == "Idle" ? 0 : 1)` then by `FVector.Distance(v.ActorLocation, placedBuilding.ActorLocation)`, take up to `required`, and call `v.Action(placedBuilding)` on each.
3. In `GFMonumentWorldAction.cs`:
   - `[UClass(ClassFlags.EditInlineNew | ClassFlags.DefaultToInstanced)] public partial class UGFMonument_WorldAction : UGameFeatureAction_ManagedWorldAction`
   - Constructor sets defaults `RequiredWorkers = 30; TargetBuildDurationSeconds = 12.0f; ExtraConstructionBounds = 650.0f;`.
   - Expose `[UProperty(PropertyFlags.EditAnywhere), Category("Monument Requirement")]` properties: `RequiredWorkers`, `TargetBuildDurationSeconds`, `ExtraConstructionBounds` (edited directly inside `GF_MonumentRequirement.uasset`'s Details panel).
   - Override `AddToWorld(UWorld world)`: build normalized `FGFMonumentConfig` (`Math.Max(1, RequiredWorkers)`, `Math.Max(0.5f, TargetBuildDurationSeconds)`, `Math.Max(0.0f, ExtraConstructionBounds)`), call `GFMonumentConfigRegistry.Set(world, config)`, and call `world.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?.RegisterPlacementRule(this, new FGFMonument_PlacementRule());`.
   - Override `RemoveFromWorld(UWorld world)`: call `GFMonumentConfigRegistry.Remove(world)` and `world.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?.UnregisterPlacementRules(this);`.

- [ ] **Step 3: Implement `UGFMonument_StatusWidget`, `UGFMonument_SiteComponent`, and `UGFMonument_CheatExtension`**

1. In `GFMonumentStatusWidget.cs`:
   - `[UClass] public partial class UGFMonument_StatusWidget : UUserWidget`
   - Build widget tree lazily via `UCropoutWidgetTreeLibrary.ConstructWidgetInTree` + `SetWidgetTreeRoot`: root `UBorder` (dark translucent brush color `(0.02f, 0.02f, 0.05f, 0.78f)`, padding `12,6,12,6`) containing a `UTextBlock` (`_statusText`), exposing `public void SetStatusText(string text, FLinearColor textColor)`.
2. In `GFMonumentSiteComponent.cs`:
   - `[UClass] public partial class UGFMonument_SiteComponent : UActorComponent, ICropoutConstructionSiteRule`
   - Read current `FGFMonumentConfig` dynamically via `GFMonumentConfigRegistry.Get(World)` (`RequiredWorkers`, `TargetBuildDurationSeconds`, `ExtraConstructionBounds`).
   - Maintain `Dictionary<ACropoutVillager, double> _activeBuilders = new()` mapping villager -> last heartbeat `SystemLibrary.GameTimeInSeconds`.
   - `PruneBuilders()`: remove entries where `!v.IsValid() || v.CurrentJob != "Build" || v.Target != Owner || (now - lastSeen) > 1.6`.
   - `NotifyBuilderWorking(ACropoutVillager villager)`: if `Owner != null && Owner.ActorHasTag("Build") && !Owner.ActorHasTag("PlacementMode")`, set `_activeBuilders[villager] = SystemLibrary.GameTimeInSeconds; RefreshVisualStatus();`.
   - `NotifyBuilderStopped(ACropoutVillager villager)`: `_activeBuilders.Remove(villager); RefreshVisualStatus();`.
   - `GetAdditionalConstructionBounds() => GFMonumentConfigRegistry.Get(World).ExtraConstructionBounds;`
   - `TryFilterConstructionProgress(float rawInvestedTime, out float effectiveInvestedTime)`:
     - Call `PruneBuilders()`, read `config = GFMonumentConfigRegistry.Get(World)`.
     - If `_activeBuilders.Count < config.RequiredWorkers || Owner is not ABuilding building || building.MeshList.Count <= 1`: `effectiveInvestedTime = 0f; RefreshVisualStatus(); return false;`.
     - Compute `int lastStage = building.MeshList.Count - 1;` and `effectiveInvestedTime = (rawInvestedTime / 0.4f) * ((lastStage * building.BuildDifficulty) / (config.TargetBuildDurationSeconds * _activeBuilders.Count)); RefreshVisualStatus(); return true;`.
   - Visual lifecycle (`BeginPlay` starts `0.2s` looping timer `RefreshVisualStatus`; `EndPlay` clears timer and destroys `_widgetComponent` if valid):
     - In `RefreshVisualStatus()`: if `Owner is not ABuilding building || !building.IsValid() || building.ActorHasTag("PlacementMode") || !building.ActorHasTag("Build")` -> destroy `_widgetComponent` if created and `_activeBuilders.Clear(); return;`.
     - Otherwise read `config = GFMonumentConfigRegistry.Get(World)`, lazily create `_widgetComponent = building.AddComponentByClass<UWidgetComponent>(false, new FTransform { Location = new FVector(0, 0, 320) })` with `WidgetSpace = EWidgetSpace.Screen`, `DrawAtDesiredSize = true`, instantiate `UGFMonument_StatusWidget`, assign `_widgetComponent.Widget = _statusWidget`, and update text:
       - `< config.RequiredWorkers`: `$"施工人数: {count} / {config.RequiredWorkers}（集结中）"` (amber `(1.0f, 0.82f, 0.25f, 1.0f)`).
       - `>= config.RequiredWorkers`: `$"施工人数: {count} / {config.RequiredWorkers}（建造中 {percent}%）"` (green `(0.35f, 1.0f, 0.45f, 1.0f)`).
3. In `GFMonumentCheatExtension.cs`:
   - `[UClass] public partial class UGFMonument_CheatExtension : UCheatManagerExtension`
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_PrepareMonumentTest(int targetVillagers = -1, int resourceAmount = 500)`: resolve `int desired = targetVillagers > 0 ? targetVillagers : GFMonumentConfigRegistry.Get(World).RequiredWorkers;`, fetch `World.GameModeAs<ACropoutGameMode>()`, spawn `Math.Max(0, desired - liveCount)` villagers via `gameMode.SpawnVillagers(needed)`, and call `gameMode.AddResource` for `Food`, `Wood`, `Stone` with `resourceAmount`.
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_SetMonumentRequiredWorkers(int requiredWorkers)`: update `GFMonumentConfigRegistry.UpdateRequiredWorkers(World, Math.Max(1, requiredWorkers))` and call `World.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?.NotifyPlacementRulesChanged()`.
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_ToggleMonumentFeature(bool enable)`: call `UCropoutGameFeaturesLibrary.ActivateGameFeature("GF_MonumentRequirement")` or `DeactivateGameFeature("GF_MonumentRequirement")`.

- [ ] **Step 4: Boot headless Editor once to compile all C# assemblies & create `Content/GF_MonumentRequirement.uasset`**

Run a headless Editor Python command to generate `Plugins/GameFeatures/GF_MonumentRequirement/Content/GF_MonumentRequirement.uasset` via `UCropoutGameFeaturesLibrary.ConfigureGameFeatureDataAsset`:
```powershell
& "E:\Games\UE_5.9\Engine\Binaries\Win64\UnrealEditor-Cmd.exe" "D:\GitHub\UnrealSharp-Cropout\CropoutSampleProject.uproject" -NullRHI -NoSplash -NoSound -Unattended -NoPause -ExecutePythonScript="D:\GitHub\UnrealSharp-Cropout\Saved\GFMonumentPIE\create_gfd_asset.py" -Log="GFCreateAsset.log"
```
Where `create_gfd_asset.py` loads:
- `world_action_cls = unreal.load_class(None, "/Script/UnrealSharp.GFMonument_WorldAction_C")`
- `target_actor_cls = unreal.load_class(None, "/Script/UnrealSharp.EndGameBuilding_C")`
- `site_comp_cls = unreal.load_class(None, "/Script/UnrealSharp.GFMonument_SiteComponent_C")`
- `cheat_cls = unreal.load_class(None, "/Script/UnrealSharp.GFMonument_CheatExtension_C")`
and calls `unreal.CropoutGameFeaturesLibrary.configure_game_feature_data_asset("/GF_MonumentRequirement/GF_MonumentRequirement", world_action_cls, target_actor_cls, site_comp_cls, cheat_cls)`.

Expected:
- `Plugins/GameFeatures/GF_MonumentRequirement/Content/GF_MonumentRequirement.uasset` exists on disk.
- A second headless boot check confirms `unreal.CropoutGameFeaturesLibrary.is_game_feature_active("GF_MonumentRequirement") == True` automatically on startup (`BuiltInInitialFeatureState: "Active"`), and `ManagedCropoutSampleProject.csproj` still has zero project references to `GF_MonumentRequirement.csproj`.

---

### Task 4: End-to-End Automated PIE Verification (All 5 Review Focus Cases)

**Files:**
- Create (untracked test harness in `Saved/`): `Saved/GFMonumentPIE/verify_gf_monument.py`

**Interfaces:**
- Consumes: Tasks 1–3 complete runtime system in `Village.umap`.
- Produces: Automated PIE test report in `Saved/GFMonumentPIE/verification_report.json` asserting PASS across all 7 acceptance & Review Focus checks.

- [ ] **Step 1: Write automated PIE verification script `Saved/GFMonumentPIE/verify_gf_monument.py`**

Follow the workspace's established slate-tick Editor PIE harness pattern (`LevelEditorSubsystem.editor_request_begin_play()` on `/Game/Village`) to execute and assert:
1. **Startup Feature Active & Initial Menu Lock (Review Focus #2):** With initial 3 villagers (and plentiful resources added), instantiate/open `UBuildWidget` -> wait for async `TargetClass` load -> assert Monument `UBuildItemWidget` has `get_is_interaction_enabled() == False` and `Txt_Title` contains `"需 30 工人 (当前 3/30)"`, while `House` card is enabled.
2. **Preview Ghost Isolation (Review Focus #1):** Simulate previewing `BPC_EndGame` (`PlacementMode`) -> assert no floating `UWidgetComponent` is attached to the preview ghost.
3. **Cheat Extension & Live Unlock at 30 Villagers:** Execute `GF_PrepareMonumentTest 30 500` via console/cheat -> assert `VillagerCount >= 30`, Monument card immediately updates to `get_is_interaction_enabled() == True` and `"需 30 工人 (当前 30/30)"`.
4. **Placement Auto-Rally 30 Workers & Gathering Gate:** Place `BPC_EndGame` on valid island ground -> assert 30 villagers switch to `CurrentJob == "Build"` with `Target == monument`; while `< 30` have physically arrived at the expanded ring, assert floating `UWidgetComponent` exists, displays `"集结中"`, and `ProgressionState == 0.0`.
5. **30 Simultaneous Builders Smooth Progression & Pull-Away Pause (Review Focus #3):** Once all 30 builders arrive in `UProgressConstructionTask`, assert `ProgressionState` advances smoothly (> 0 and < 5 after ~3s, **not** instant 1-tick completion) and status text shows `"建造中"`; then reassign 2 builders to `"Idle"` (`28 / 30` active) -> assert within `1.5s` `ProgressionState` freezes for `3.0s` while remaining 28 builders stay on-site in `"Build"` job (`!= "Idle"`).
6. **Runtime Hot-Deactivate & Hot-Reactivate Rollback (Review Focus #4 & #5):**
   - Call `CropoutGameFeaturesLibrary.deactivate_game_feature("GF_MonumentRequirement")` while Monument is frozen at `28 / 30` -> assert `UGFMonument_SiteComponent` and its `UWidgetComponent` are removed from the live Monument, `ProgressionState` immediately resumes advancing with `< 30` builders, and Build Menu card title reverts to `"Monument"` without worker lock.
   - Call `CropoutGameFeaturesLibrary.activate_game_feature("GF_MonumentRequirement")` -> assert `UGFMonument_SiteComponent` re-attaches to the live Monument (freezing progress again at `28 / 30` with floating UI restored), then reassign the 2 villagers back to `monument` (`30 / 30`) and assert construction completes (`!monument.actor_has_tag("Build")`, floating UI destroyed, win state reached).

- [ ] **Step 2: Execute PIE verification harness and confirm all assertions pass**

Run:
```powershell
& "E:\Games\UE_5.9\Engine\Binaries\Win64\UnrealEditor.exe" "D:\GitHub\UnrealSharp-Cropout\CropoutSampleProject.uproject" -ExecutePythonScript="D:\GitHub\UnrealSharp-Cropout\Saved\GFMonumentPIE\verify_gf_monument.py" -NoSplash -NoSound -Unattended -Log="GFVerifyPIE.log"
Get-Content "D:\GitHub\UnrealSharp-Cropout\Saved\GFMonumentPIE\verification_report.json"
```
Expected: `verification_report.json` reports `"all_passed": true` with all 6 test stages green and zero C# exceptions or `LogGameFeatures: Error` entries in `Saved/Logs/GFVerifyPIE.log`.
