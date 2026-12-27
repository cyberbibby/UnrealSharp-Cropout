# Game Features 扩展底座与“奇怪建筑 30 人同时建造”设计文档

- **日期**：2026-12-27
- **工程**：`CropoutSampleProject`（Unreal Engine 5.9 + UnrealSharp / .NET 10）
- **状态**：待用户评审确认

---

## 1. 背景与目标（Intent & Why）

当前项目是基于 Unreal Engine 5.9 与 UnrealSharp（C#）实现的 Cropout 示例工程，所有核心玩法代码集中在 `Script/ManagedCropoutSampleProject` 单一程序集内，缺少模块化的运行时玩法扩展机制。

本次改造有双重目的：
1. **搭建可复用的 C# Game Features 扩展底座**：打通 UE 原生 `GameFeatures` / `ModularGameplay` 与 UnrealSharp 的桥接机制，让主工程保持干净、零特定扩展硬编码，后续第 2、第 3 个玩法需求都可以作为独立 Game Feature Plugin（GFP）用 C# 编写并热插拔。
2. **交付第一个完整 C# Game Feature 扩展（`GF_MonumentRequirement`）**：为游戏终局“奇怪建筑”（`DataTable_Buildables` 中的 `EndGame` 行，显示名 `Monument`，蓝图 `BPC_EndGame`，C# 类 `AEndGameBuilding`）增加双重建造限制——**村庄总工人数 ≥ 30 才可在建造菜单解锁放置，放置后自动召集 30 名工人前往，且工地现场必须同时有 ≥ 30 名工人在场施工才按约 12 秒平滑推进完 6 个模型阶段**。

---

## 2. 目标、非目标与反目标（Goals, Non-Goals, Anti-Goals）

### Goals
- 启用 `GameFeatures` 与 `ModularGameplay`，补齐打包（`bCookMapsOnly=True`）所需的 `AssetManagerSettings` 主资产扫描与 `AlwaysCook` 规则。
- 提供极薄的通用 C++ 桥接层，补齐 UnrealSharp 无法直接覆盖的 3 处原生缺口：
  1. `UGameFeaturesSubsystem` 运行时启停与状态查询接口；
  2. `UGameFeatureAction` 按 `UWorld` 维度感知生命周期的基类（`WorldActionBase` 模式）；
  3. 纯 C# 动态构建 `UUserWidget` 组件树所需的 `UWidgetTree` 辅助函数（避免纯文本状态浮窗被迫依赖脆弱的二进制 Widget Blueprint）。
- 在主工程 C# 中接入 `UGameFrameworkComponentManager`（`AddReceiver` / `RemoveReceiver`）及通用的 `UCropoutBuildingExtensionSubsystem`（`UCSWorldSubsystem`），零业务硬编码。
- 在 `Plugins/GameFeatures/GF_MonumentRequirement/` 下交付第一个标准 GFP，同时示范 3 种标准 `UGameFeatureAction`：
  1. 自定义 C# `UGFMonument_WorldAction`（菜单解锁门槛 + 放置自动召集 30 人）；
  2. 原生 `UGameFeatureAction_AddComponents`（向 `AEndGameBuilding` 注入 C# `UGFMonument_SiteComponent`，管控工地站位半径、30 人在场并发施工门禁、12 秒建造耗时缩放、头顶实时状态浮窗）；
  3. 原生 `UGameFeatureAction_AddCheats`（注入 C# `UCheatManagerExtension` 调试命令，一键补齐测试村民与资源）。
- 支持运行时动态停用与重新激活 `GF_MonumentRequirement`：停用后所有菜单锁、头顶浮窗、站位圈与 30 人施工门槛立即干净回滚为原版规则；重新激活立即恢复。

### Non-Goals
- **不做 C# 程序集（`.dll`）的运行时动态卸载**：当前 UnrealSharp 在打包构建中强制 `Collectible = false`，且非编辑器构建下卸载程序集会因残留 `UCSClass` / GC 句柄判空宏裁剪引发空指针崩溃。C# 扩展程序集保持独立 `.csproj` 单向依赖、启动期常驻内存，由 GFP 状态机管控资产加载与组件/规则的运行时启停。
- **不改写现有存档数据结构（`UCropoutSaveObject`）**：利用现有存档加载后 `SavedVillager.Task == "Build"` 自动通过 `UFindClosestResource` 重新寻路最近未完工建筑的机制保持存档兼容。
- **本次不扩展新职业或新资源枚举**：本次底座聚焦通用 Actor 组件注入、世界级 Action 注入与建筑生命周期扩展钩子；职业/资源动态注册表留待对应需求出现时按需演进（YAGNI）。

### Anti-Goals（一旦出现即视为架构失败）
- 主工程（`Source/CropoutSampleProject` 或 `Script/ManagedCropoutSampleProject`）中出现任何对 `GF_MonumentRequirement`、`AEndGameBuilding` 特判或数字 `30` 的硬编码。
- `/Game/` 主工程资产反向引用 `/GF_MonumentRequirement/` 插件内资产（违反 `AssetReferenceRestrictions` 单向依赖红线）。
- 先激活特性再从 `MainMenu.umap` 进入 `Village.umap` 时规则丢失，或在编辑器预览世界 / 多开 PIE 世界之间串状态。

---

## 3. 已核实的工程与引擎约束（Constraints）

1. **引擎与运行时版本**：UE `5.9` + UnrealSharp（`TargetFramework: net10.0`）。
2. **现成引擎绑定**：`UnrealSharp.dll` 已包含 `UnrealSharp.GameFeatures`、`UnrealSharp.ModularGameplay` 与 `UnrealSharp.Engine.UCheatManagerExtension` 绑定；`FunctionFlags.Exec` 原生支持。
3. **C# 重写 `BlueprintNativeEvent` 约束**：在 UnrealSharp 的 `FunctionExporter.cs` 中，只有 `BlueprintEvent && !BlueprintCallable` 的 `UFUNCTION` 才会导出为 C# `virtual` 方法。因此 C++ `UGameFeatureAction_ManagedWorldAction` 的 `K2_AddToWorld` / `K2_RemoveFromWorld` **严禁添加 `BlueprintCallable`**。
4. **全局反射包名约束**：项目默认 `bEnableNamespaceSupport = false`（不可中途开启，否则会破坏现有继承自 C# 类的蓝图），所有 C# 导出的 `UClass` / `UStruct` / `UEnum` 均位于 `/Script/UnrealSharp` 包下（带 `_C` 后缀）。所有 GFP 内的反射类型必须带插件前缀（`GFMonument_`）确保全局唯一。
5. **启动时序**：`UnrealSharpCore` 在 `PostDefault` 阶段完成全部 C# 程序集加载与 `UCSClass` 构建，早于 `GEngine->Init()` 初始化 `UGameFeaturesSubsystem` 与 `UAssetManager`，因此 `BuiltInInitialFeatureState: "Active"` 反序列化 C# Action 与组件类引用时序安全。
6. **打包与插件扫描约束**：
   - `Config/DefaultGame.ini` 开启了 `bCookMapsOnly=True`，必须在 `AssetManagerSettings` 中登记 `GameFeatureData` 类型并设为 `CookRule=AlwaysCook`；
   - UnrealSharp 构建/打包脚本通过 `GetEnabledPluginFiles` 收集 `.csproj`，因此 `GF_MonumentRequirement.uplugin` 必须保持 `EnabledByDefault: true`（或在 `.uproject` 中显式启用），同时设置 `ExplicitlyLoaded: true`。
   - `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GF_MonumentRequirement.csproj` 距 `Plugins/UnrealSharp/UnrealSharp.Shared.props` 为 4 级父目录，`<Import>` 相对路径必须为 `..\..\..\..\UnrealSharp\UnrealSharp.Shared.props`。

---

## 4. 方案对比与选型（Approaches）

| 方案 | 核心思路 | 取舍与结论 |
| :--- | :--- | :--- |
| **方案 1（选定）** | 标准 `Plugins/GameFeatures/GF_MonumentRequirement/` 目录结构（含 `.uplugin`、`UGameFeatureData`、插件内独立 `.csproj`）+ 启动常驻单向依赖 DLL + `WorldActionBase` C++ 桥 + 主工程 `UCropoutBuildingExtensionSubsystem`（`UCSWorldSubsystem`） | **已采用**。完整遵循 UE Game Features 规范，同时示范 `Add Components`、自定义 C# `WorldAction` 和 `Add Cheats`，切图/多 PIE 安全，正式打包稳健。 |
| **方案 2（排除）** | 将扩展 C# `.csproj` 放在根目录 `Script/` 下，GFP 仅放空壳数据资产 | 插件资产与插件代码分离，内聚性较差，不利于后续多个 GFP 独立维护。 |
| **方案 3（排除）** | 随 GFP 状态机在运行时调用 `UCSManagedAssembly::UnloadAssembly()` 动态卸载 C# DLL，并用无参 `UGameFeatureAction` 桥接 | 打包版强制不可回收、非编辑器 GC 存在空指针崩溃风险；无 `UWorld` 上下文的 Action 在 `MainMenu` → `Village` 切图后失效。 |

---

## 5. 详细设计（Detailed Design）

### 5.1 工程配置改造
1. **`CropoutSampleProject.uproject`**：
   - 在 `Plugins` 列表中启用 `"GameFeatures"`、`"ModularGameplay"` 与 `"GF_MonumentRequirement"`。
2. **`Source/CropoutSampleProject/CropoutSampleProject.Build.cs`**：
   - `PublicDependencyModuleNames` 增加 `"GameFeatures"`、`"ModularGameplay"`、`"UMG"`、`"Slate"`、`"SlateCore"`；
   - Editor 构建下（`if (Target.bBuildEditor)`）`PrivateDependencyModuleNames` 增加 `"UnrealEd"`、`"AssetTools"`（供编辑器辅助生成/校验 `UGameFeatureData` 资产使用）。
3. **`Config/DefaultGame.ini`**：
   - 在 `[/Script/Engine.AssetManagerSettings]` 的 `PrimaryAssetTypesToScan` 中新增 `GameFeatureData` 规则：
     - `PrimaryAssetType="GameFeatureData"`
     - `AssetBaseClass="/Script/GameFeatures.GameFeatureData"`
     - `bHasBlueprintClasses=False`
     - `bIsEditorOnly=False`
     - `Directories=((Path="/Game"))`（GFP 挂载时由 `GameFeaturesSubsystem` 自动补充各自插件根路径，主配置需提供非默认的 `Rules=(CookRule=AlwaysCook)` 通过 `OnAssetManagerCreated` 校验并保证 Cook 阶段不裁剪）。

---

### 5.2 薄 C++ 桥接层（`Source/CropoutSampleProject`）

只放 3 个与具体玩法无关的通用桥接类：

#### 1. `UCropoutGameFeaturesLibrary : UBlueprintFunctionLibrary`
- `static bool ActivateGameFeature(const FString& PluginName)`：调用 `UGameFeaturesSubsystem::Get().GetPluginURLByName` + `LoadAndActivateGameFeaturePlugin`，同步返回是否成功发起/已处于激活路径。
- `static bool DeactivateGameFeature(const FString& PluginName)`：调用 `GetPluginURLByName` + `DeactivateGameFeaturePlugin`。
- `static bool IsGameFeatureActive(const FString& PluginName)`：查询 `UGameFeaturesSubsystem::Get().IsGameFeaturePluginActive`。
- `#if WITH_EDITOR` 编辑器自动化辅助函数（用于命令行无头构建/更新 `UGameFeatureData` 资产，解决 `UGameFeatureData::Actions` 为 `protected` 导致纯 Python `set_editor_property` 无法直接写入的问题）：
  - `static bool ConfigureGameFeatureDataAsset(const FString& AssetPackagePath, TSubclassOf<UGameFeatureAction> WorldActionClass, TSoftClassPtr<AActor> TargetActorClass, TSoftClassPtr<UActorComponent> ComponentClass, TSoftClassPtr<UCheatManagerExtension> CheatClass)`：创建或加载指定路径的 `UGameFeatureData`，通过 `GetMutableActionsInEditor()` 幂等写入 `WorldAction`、`UGameFeatureAction_AddComponents`（客户端+服务端启用）与 `UGameFeatureAction_AddCheats` 并保存包。

#### 2. `UGameFeatureAction_ManagedWorldAction : UGameFeatureAction`
- `UCLASS(Abstract, Blueprintable, EditInlineNew, DefaultToInstanced)`
- 在 `OnGameFeatureActivating(FGameFeatureActivatingContext& Context)` 中：
  - 记录每个 `Context` 绑定的 `FWorldDelegates::OnStartGameInstance` 与 `FWorldDelegates::OnWorldCleanup` 句柄及已激活的 `TSet<TWeakObjectPtr<UWorld>>`；
  - 遍历 `GEngine->GetWorldContexts()`，凡满足 `Context.ShouldApplyToWorldContext(WorldContext)` 且 `World && World->IsGameWorld()` 且已开始游戏实例的 `UWorld`，立即调用 `K2_AddToWorld(World)` 并记入集合。
- 在 `OnGameFeatureDeactivating(FGameFeatureDeactivatingContext& Context)`（以及 `OnWorldCleanup`）中：
  - 解绑对应委托，对已记入集合且仍有效的 `UWorld` 逐一调用 `K2_RemoveFromWorld(World)` 并清空记录，防止重复调用或遗漏清理。
- 向 C# 暴露两个受保护钩子（**不带 `BlueprintCallable`**；注意 UnrealSharp 的 `NameMapper.cs` 会自动剥离 `K2_` 前缀，因此在 C# 中生成的虚方法名为 `protected virtual void AddToWorld(UWorld world)` 与 `protected virtual void RemoveFromWorld(UWorld world)`）：
  - `UFUNCTION(BlueprintNativeEvent, Category = "GameFeature") void K2_AddToWorld(UWorld* World);`
  - `UFUNCTION(BlueprintNativeEvent, Category = "GameFeature") void K2_RemoveFromWorld(UWorld* World);`

#### 3. `UCropoutWidgetTreeLibrary : UBlueprintFunctionLibrary`
- `static UWidget* ConstructWidgetInTree(UUserWidget* OwnerWidget, TSubclassOf<UWidget> WidgetClass, FName WidgetName = NAME_None)`：内部调用 `OwnerWidget->WidgetTree->ConstructWidget<UWidget>(WidgetClass, WidgetName)`。
- `static bool SetWidgetTreeRoot(UUserWidget* OwnerWidget, UWidget* RootWidget)`：将 `OwnerWidget->WidgetTree->RootWidget = RootWidget` 并返回是否成功。

---

### 5.3 主工程 C# 通用扩展底座（`Script/ManagedCropoutSampleProject`）

#### 1. Modular Gameplay Receiver 接入
在以下 3 个基类的 `BeginPlay()` **最开头**注册接收者，`EndPlay(EEndPlayReason)` 末尾判空注销接收者（仅在 `World.IsValid()` 且能获取到 `UGameFrameworkComponentManager` 时调用）：
- `AInteractable`（自动覆盖 `ABuilding`、`AEndGameBuilding`、`AHouse`、`ATownHall`、`ACrop`、`AResource`）
- `ACropoutVillager`
- `ACropoutPlayer`

#### 2. 通用建筑扩展契约与世界子系统
在 `ManagedCropoutSampleProject.Core.Extensions` 命名空间下新增：

- **放置规则接口 `ICropoutPlacementRule`（纯 C# 接口）**：
  - `bool AppliesTo(TSubclassOf<AInteractable> interactableClass)`
  - `bool EvaluatePlacement(TSubclassOf<AInteractable> interactableClass, ACropoutGameMode gameMode, out string requirementNote)`
    - 返回 `canPlace`（是否满足额外放置门槛）与 `requirementNote`（非空时展示在建造卡片上的动态条件说明；为空则不附加额外文本）。
  - `void OnBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)`

- **工地并发/施工规则接口 `ICropoutConstructionSiteRule`（由挂载在 `ABuilding` 上的任意动态 C# `UActorComponent` 实现）**：
  - `float GetAdditionalConstructionBounds()`：返回该建筑在默认 `AdditionalBounds` 之外需要额外增加的工地站位半径。
  - `void NotifyBuilderWorking(ACropoutVillager villager)`：由 `UProgressConstructionTask` 在每次开始与每轮 `1.0s` 施工 tick 时调用，刷新该工人在场施工心跳。
  - `void NotifyBuilderStopped(ACropoutVillager villager)`：由 `UProgressConstructionTask` 在任务退出或中止（`ReceiveAbortAI` / 目标变更 / 完工）时调用，立即移除该工人在岗状态。
  - `bool TryFilterConstructionProgress(float rawInvestedTime, out float effectiveInvestedTime)`：
    - 返回 `false` 表示当前不满足施工推进前置条件（如在岗人数不足），`ABuilding.ProgressConstruct` **不增加 `ProgressionState`**，但仍返回正的剩余时间 `lastStage - ProgressionState`（确保 `UProgressConstructionTask` 继续留在原地循环，不会误判完工而退回 `Idle`）；
    - 返回 `true` 时使用 `effectiveInvestedTime` 推进进度。

- **世界子系统 `UCropoutBuildingExtensionSubsystem : UCSWorldSubsystem`**：
  - `RegisterPlacementRule(object ownerKey, ICropoutPlacementRule rule)` / `UnregisterPlacementRules(object ownerKey)`
  - C# 事件 `event Action? PlacementRulesChanged`（供打开中的 `UBuildItemWidget` 实时刷新）
  - `bool EvaluatePlacement(TSubclassOf<AInteractable> interactableClass, ACropoutGameMode gameMode, out string requirementNote)`（聚合所有匹配的 `ICropoutPlacementRule`）
  - `void NotifyBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)`
  - 辅助方法 `ICropoutConstructionSiteRule? FindSiteRule(ABuilding building)`（在 `building` 当前挂载的 `UActorComponent` 中查找实现 `ICropoutConstructionSiteRule` 的启用组件）。

#### 3. 现有主工程类的最小无侵入挂接
- **`UBuildItemWidget`**：
  - 在 `UpdateVisuals()` 完成 `InteractableClass = await TableData.TargetClass.LoadAsync()` 后立即重新调用一次 `CheckIfItemEnabled()`（消除异步加载类引用前首次判定的竞态）；
  - 在 `Construct()` 中除 `OnResourceChanged` 外，额外订阅 `gameMode.OnUpdateVillagers` 与 `UCropoutBuildingExtensionSubsystem.PlacementRulesChanged`，并在 `Destruct()` 中对称解绑（同时修复原代码中未解绑 `OnResourceChanged` 的隐患）；
  - `CheckIfItemEnabled()` 同时检查 `gameMode.CanAfford(TableData.Cost)` 与 `extensionSubsystem.EvaluatePlacement(InteractableClass, gameMode, out string note)`：若 `note` 非空，将 `Txt_Title.Text` 更新为 `$"{TableData.Title}\n{note}"`；若 `note` 为空（例如特性热停用后），还原 `Txt_Title.Text = TableData.Title`。
- **`ACropoutPlayer.SpawnBuildTarget()`**：
  - 除 `gameMode.CanAfford(_resourceCost)` 外，同时校验 `extensionSubsystem.EvaluatePlacement(_targetSpawnClass, gameMode, out _)`；
  - 生成并初始化 `interactable`、扣除费用后，调用 `extensionSubsystem.NotifyBuildingPlaced(interactable, gameMode)`。
- **`UFindBoundsTask`**：
  - 若 `target is ABuilding building` 且存在 `ICropoutConstructionSiteRule siteRule`，在计算 `bounds` 时加上 `siteRule.GetAdditionalConstructionBounds()`。
- **`UProgressConstructionTask`**：
  - 在 `ContinueConstruction` 启动每次 `1.0s` 工作循环前，通知 `siteRule?.NotifyBuilderWorking(villager)`；
  - 重写 `ReceiveAbortAI(AAIController ownerController, APawn controlledPawn)`，以及在 `WaitForWork` 回调中检测到目标改变、无效或完工退出时，调用 `siteRule?.NotifyBuilderStopped(villager)`，确保玩家把工人拖走的瞬间工地人数立刻减 1。
- **`ABuilding.ProgressConstruct(float investedTime)`**：
  - 若存在 `ICropoutConstructionSiteRule siteRule`：调用 `siteRule.TryFilterConstructionProgress(investedTime, out float effectiveTime)`；若返回 `false`，直接返回 `Math.Max(0.01f, (MeshList.Count - 1) - ProgressionState)` 而不推进 `ProgressionState`；若返回 `true`，使用 `effectiveTime` 计算 `ProgressionState += effectiveTime / BuildDifficulty`。

---

### 5.4 第一个扩展插件：`Plugins/GameFeatures/GF_MonumentRequirement/`

#### 1. 目录与文件布局
- `Plugins/GameFeatures/GF_MonumentRequirement/GF_MonumentRequirement.uplugin`
  - `"ExplicitlyLoaded": true`
  - `"EnabledByDefault": true`
  - `"BuiltInInitialFeatureState": "Active"`
  - `"CanContainContent": true`
  - `"Plugins": [ { "Name": "UnrealSharp", "Enabled": true } ]`
- `Plugins/GameFeatures/GF_MonumentRequirement/Content/GF_MonumentRequirement.uasset`（`UGameFeatureData`）
- `Plugins/GameFeatures/GF_MonumentRequirement/Script/GF_MonumentRequirement/GF_MonumentRequirement.csproj`
  - `<Import Project="..\..\..\..\UnrealSharp\UnrealSharp.Shared.props" />`
  - 单向 `<ProjectReference>` 引用 `..\..\..\..\..\Script\CropoutSampleProject.Glue\CropoutSampleProject.Glue.csproj` 与 `..\..\..\..\..\Script\ManagedCropoutSampleProject\ManagedCropoutSampleProject.csproj`。

#### 2. 具体 C# 类与行为规则（全部带 `GFMonument_` 前缀）

**单一配置源（Single Source of Truth）**：
- 新增轻量级运行时配置结构体与世界级配置表 `FGFMonumentConfig` / `GFMonumentConfigRegistry`（按 `UWorld` 索引，随 `AddToWorld` / `RemoveFromWorld` 注册与清理，支持运行时更新通知）；
- 核心可调参数统一定义在 `UGFMonument_WorldAction` 上（`[UProperty(PropertyFlags.EditAnywhere), Category("Monument Requirement")]`），直接内嵌在 `GF_MonumentRequirement.uasset` 的 `Actions` 面板中，一处修改自动联动菜单解锁、放置自动召集、工地并发门禁、耗时换算、头顶 UI 与测试 Cheat：
  - `RequiredWorkers`（默认 `30`，运行时兜底 `Math.Max(1, value)`）
  - `TargetBuildDurationSeconds`（默认 `12.0f`，运行时兜底 `Math.Max(0.5f, value)`）
  - `ExtraConstructionBounds`（默认 `650.0f`，运行时兜底 `Math.Max(0.0f, value)`）

1. **`UGFMonument_WorldAction : UGameFeatureAction_ManagedWorldAction`（结合 `FGFMonument_PlacementRule : ICropoutPlacementRule`）**
   - **目标匹配**：`interactableClass.IsValid && interactableClass.IsChildOf(typeof(AEndGameBuilding))`。
   - **建造菜单前置门槛**：
     - 统计当前世界实际存活村民数（优先取 `gameMode.VillagerCount`，当为 `0` 时兜底查询场景内 `ACropoutVillager` 数量以兼容中途热激活）；
     - 从 `GFMonumentConfigRegistry` 读取当前世界的 `RequiredWorkers`（默认 `30`），要求总村民数 `>= RequiredWorkers`；
     - `requirementNote` 输出：`需 {RequiredWorkers} 工人 (当前 {current}/{RequiredWorkers})`。
   - **放置瞬间自动召集 `{RequiredWorkers}` 人（`OnBuildingPlaced`）**：
     - 查询场景内所有有效 `ACropoutVillager`；
     - 排序优先级：① `CurrentJob == "Idle"` 的空闲村民优先；② 同优先级内按距新放置纪念碑的距离由近到远排序；
     - 取前 `RequiredWorkers` 名村民逐一调用 `villager.Action(placedBuilding)`，使其立即切换到 `BT_Build` 赶往纪念碑工地。
   - **生命周期回滚**：`AddToWorld` 写入 `GFMonumentConfigRegistry`、注册规则并触发 `PlacementRulesChanged`；`RemoveFromWorld` 清理 `GFMonumentConfigRegistry`、注销规则并触发 `PlacementRulesChanged`，已打开的建造菜单立即消去人数要求字样并按原版资源条件恢复可点击。

2. **`UGFMonument_SiteComponent : UActorComponent, ICropoutConstructionSiteRule`（由 `UGameFeatureAction_AddComponents` 注入到 `AEndGameBuilding`）**
   - **配置读取**：从当前世界 `GFMonumentConfigRegistry` 动态读取 `RequiredWorkers`、`TargetBuildDurationSeconds`、`ExtraConstructionBounds`（兜底默认 `30 / 12.0f / 650.0f`），确保改一处全链路同步。
   - **在岗人数精准统计**：
     - 维护 `Dictionary<ACropoutVillager, double> _activeBuilders`（记录最后一次施工心跳的世界时间戳 `SystemLibrary.GameTimeInSeconds`）；
     - 每次查询/Tick 时自动清理满足任一失效条件的条目：`!villager.IsValid()`、`villager.CurrentJob != "Build"`、`villager.Target != Owner`、或距上次心跳超过 `1.6s`（双保险：即便极端情况下 AI 未触发 `NotifyBuilderStopped`，1.6 秒内也会自动过期剔除）；
     - 跳过 `Owner.ActorHasTag("PlacementMode")` 的建造预览虚影（预览 Actor 不挂载浮窗、不统计施工）。
   - **施工推进与平滑耗时换算**：
     - 当 `ActiveBuilderCount < RequiredWorkers`：`TryFilterConstructionProgress` 返回 `false`，进度冻结在当前值；
     - 当 `ActiveBuilderCount >= RequiredWorkers`：
       - 目标是让 `ActiveBuilderCount` 名在场工人合力在 `TargetBuildDurationSeconds`（默认 `12.0s`）内走完总进度 `(MeshList.Count - 1) * BuildDifficulty`（对 `BPC_EndGame` 为 `5.0 * 1.0 = 5.0`）；
       - 每名工人每 `1.0s` 施工 tick 传入 `rawInvestedTime = 0.4f`，换算缩放后的单次有效贡献：
         `effectiveInvestedTime = (rawInvestedTime / 0.4f) * ((lastStage * building.BuildDifficulty) / (TargetBuildDurationSeconds * ActiveBuilderCount))`
       - 这样满员同时敲击时，每秒总进度固定推进 `5.0 / TargetBuildDurationSeconds`，约每 `2.0s` 升起一个模型阶段，满 `12.0s` 走完 6 个阶段触发 `ConstructionComplete()` → 胜利！若中途有人被拖走导致人数低于 `RequiredWorkers`，进度立即冻结，直到重新补满继续后半程。
   - **头顶实时状态浮窗（`UGFMonument_StatusWidget : UUserWidget` + `UWidgetComponent`）**：
     - 注意：`ACropoutPlayer.BeginBuild` 中 `SpawnActor` 触发 `BeginPlay` 时还未调用下一行的 `PlacementMode()` 打上 `"PlacementMode"` 标签，而真正落地的建筑会在 `SetProgressionState(0)` 打上 `"Build"` 标签；因此**不在 `BeginPlay` 立即创建浮窗，而是在 `0.2s` 定时刷新中按需懒创建**——仅当 `Owner.ActorHasTag("Build") && !Owner.ActorHasTag("PlacementMode")` 时动态创建 `UWidgetComponent`（`WidgetSpace = EWidgetSpace.Screen`、`DrawAtDesiredSize = true`、相对位置 `Z = 320`），绑定纯 C# 构建的 `UGFMonument_StatusWidget`（半透明深色底板 `UBorder` + 文字 `UTextBlock`）；
     - 定时器每 `0.2s` 刷新一次文案与状态：
       - 未满员：`施工人数: {count} / {RequiredWorkers}（集结中）`（暖黄提示色）；
       - 满员施工中：`施工人数: {count} / {RequiredWorkers}（建造中 {percent}%）`（亮绿进度色，其中 `percent = Floor(ProgressionState / lastStage * 100)`）；
       - 一旦建筑完工（`!Owner.ActorHasTag("Build")`）或组件执行 `EndPlay`（包括运行时热停用 `GF_MonumentRequirement` 自动卸载该组件时），立即停止定时器并销毁该 `UWidgetComponent`。

3. **`UGFMonument_CheatExtension : UCheatManagerExtension`（由 `UGameFeatureAction_AddCheats` 注入）**
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_PrepareMonumentTest(int targetVillagers = -1, int resourceAmount = 500)`：
     - 当 `targetVillagers <= 0` 时自动读取当前世界配置的 `RequiredWorkers`（默认 `30`），将村民补足到该数量，并补充 `Food`、`Wood`、`Stone` 各 `resourceAmount`，供开发期一条命令快速验收。
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_SetMonumentRequiredWorkers(int requiredWorkers)`：
     - 运行时热修改当前世界的 `RequiredWorkers`（至少为 `1`）并触发 `PlacementRulesChanged`，方便开发期随时切换 `5` / `10` / `30` 测试效果。
   - `[UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)] public void GF_ToggleMonumentFeature(bool enable)`：
     - 快捷调用 `UCropoutGameFeaturesLibrary` 在运行中开关 `GF_MonumentRequirement`（注意：停用后 CheatExtension 自身也会被引擎自动卸载，重新激活可通过内置命令 `LoadGameFeaturePlugin GF_MonumentRequirement` 或 `UCropoutGameFeaturesLibrary.ActivateGameFeature("GF_MonumentRequirement")` 触发）。

---

## 6. 留给实施者的合理裁量空间（Left to the Builder）

- `UGFMonument_StatusWidget` 的具体字号、内边距与 RGBA 色值微调（保证在草地/沙地背景下清晰易读即可）。
- C++ 头/源文件在 `Source/CropoutSampleProject/Public` 与 `Private` 下的具体子目录划分（保持清晰简洁即可）。
- 自动化验收脚本（Editor Python / Headless PIE）的日志断言格式细节。
