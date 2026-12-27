using ManagedCropoutSampleProject.AI;
using ManagedCropoutSampleProject.Core.Extensions;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp;
using UnrealSharp.Attributes;
using UnrealSharp.Core;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;
using UnrealSharp.UMG;

namespace GF_MonumentRequirement;

[UClass]
public partial class UGFMonument_SiteComponent : UActorComponent, ICropoutConstructionSiteRule
{
    private const double BuilderHeartbeatTimeoutSeconds = 1.6;
    private const double EnRouteRetryIntervalSeconds = 1.0;

    private readonly Dictionary<ACropoutVillager, double> _activeBuilders = [];
    private readonly Dictionary<ACropoutVillager, int> _pendingArrivalRetries = [];
    private int _ringCursor;
    private double _lastRetryCheckTime;
    private FTimerHandle _statusTimerHandle;
    private UWidgetComponent? _widgetComponent;
    private UGFMonument_StatusWidget? _statusWidget;

    [UProperty(PropertyFlags.BlueprintReadOnly)]
    public partial int ActiveBuilderCount { get; set; }

    [UProperty(PropertyFlags.BlueprintReadOnly)]
    public partial string CurrentStatusText { get; set; }

    public override void BeginPlay()
    {
        base.BeginPlay();
        CurrentStatusText = string.Empty;
        _statusTimerHandle = SystemLibrary.SetTimer(this, nameof(RefreshVisualStatus), 0.2f, true);
    }

    public override void EndPlay(EEndPlayReason endPlayReason)
    {
        SystemLibrary.ClearAndInvalidateTimerHandle(ref _statusTimerHandle);
        _activeBuilders.Clear();
        _pendingArrivalRetries.Clear();
        ActiveBuilderCount = 0;
        CurrentStatusText = string.Empty;
        DestroyStatusWidgetComponent();
        base.EndPlay(endPlayReason);
    }

    public void TrackAutoRalliedVillagers(IEnumerable<ACropoutVillager> villagers)
    {
        foreach (ACropoutVillager villager in villagers)
        {
            if (villager.IsValid())
            {
                _pendingArrivalRetries[villager] = 3;
            }
        }
    }

    public float GetAdditionalConstructionBounds()
    {
        float maxExtra = GFMonumentConfigRegistry.Get(World).ExtraConstructionBounds;
        if (maxExtra <= 0.0f)
        {
            return 0.0f;
        }

        // Distribute builders across 3 concentric rings so 30 capsules do not collide on a single EQS circle.
        int ring = _ringCursor++ % 3;
        float factor = ring switch
        {
            0 => 0.35f,
            1 => 0.68f,
            _ => 1.0f
        };
        return maxExtra * factor;
    }

    public void NotifyBuilderWorking(ACropoutVillager villager)
    {
        if (!villager.IsValid() || Owner == null || !Owner.IsValid() ||
            Owner.ActorHasTag("PlacementMode") || !Owner.ActorHasTag("Build"))
        {
            return;
        }

        _pendingArrivalRetries.Remove(villager);
        _activeBuilders[villager] = SystemLibrary.GameTimeInSeconds;
        RefreshVisualStatus();
    }

    public void NotifyBuilderStopped(ACropoutVillager villager)
    {
        if (villager != null)
        {
            _activeBuilders.Remove(villager);
        }

        RefreshVisualStatus();
    }

    public bool TryFilterConstructionProgress(float rawInvestedTime, out float effectiveInvestedTime)
    {
        PruneBuilders();
        FGFMonumentConfig config = GFMonumentConfigRegistry.Get(World);

        if (_activeBuilders.Count < config.RequiredWorkers ||
            Owner is not ABuilding building ||
            !building.IsValid() ||
            building.MeshList.Count <= 1)
        {
            effectiveInvestedTime = 0.0f;
            RefreshVisualStatus();
            return false;
        }

        int lastStage = building.MeshList.Count - 1;
        float tickRatio = rawInvestedTime / 0.4f;
        float totalRequiredProgress = lastStage * building.BuildDifficulty;
        effectiveInvestedTime = tickRatio * (totalRequiredProgress / (config.TargetBuildDurationSeconds * _activeBuilders.Count));

        RefreshVisualStatus();
        return true;
    }

    [UFunction]
    public void RefreshVisualStatus()
    {
        if (Owner is not ABuilding building || !building.IsValid() ||
            building.ActorHasTag("PlacementMode") || !building.ActorHasTag("Build"))
        {
            _activeBuilders.Clear();
            _pendingArrivalRetries.Clear();
            ActiveBuilderCount = 0;
            CurrentStatusText = string.Empty;
            DestroyStatusWidgetComponent();
            return;
        }

        RetryBumpedEnRouteBuilders(building);
        PruneBuilders();
        FGFMonumentConfig config = GFMonumentConfigRegistry.Get(World);
        int count = _activeBuilders.Count;
        ActiveBuilderCount = count;

        EnsureStatusWidgetComponent(building);

        if (count < config.RequiredWorkers)
        {
            CurrentStatusText = $"施工人数: {count} / {config.RequiredWorkers}（集结中）";
            _statusWidget?.SetStatusText(CurrentStatusText, new FLinearColor(1.0f, 0.84f, 0.25f, 1.0f));
        }
        else
        {
            int lastStage = Math.Max(1, building.MeshList.Count - 1);
            int percent = Math.Clamp((int)Math.Floor((building.ProgressionState / lastStage) * 100.0f), 0, 100);
            CurrentStatusText = $"施工人数: {count} / {config.RequiredWorkers}（建造中 {percent}%）";
            _statusWidget?.SetStatusText(CurrentStatusText, new FLinearColor(0.35f, 1.0f, 0.45f, 1.0f));
        }
    }

    private void RetryBumpedEnRouteBuilders(ABuilding building)
    {
        if (_pendingArrivalRetries.Count == 0)
        {
            return;
        }

        double now = SystemLibrary.GameTimeInSeconds;
        if ((now - _lastRetryCheckTime) < EnRouteRetryIntervalSeconds)
        {
            return;
        }
        _lastRetryCheckTime = now;

        FName idleJob = new("Idle");
        FName buildJob = new("Build");
        List<ACropoutVillager>? toRemove = null;
        List<ACropoutVillager>? toRetry = null;

        foreach (KeyValuePair<ACropoutVillager, int> entry in _pendingArrivalRetries)
        {
            ACropoutVillager villager = entry.Key;
            if (!villager.IsValid())
            {
                toRemove ??= [];
                toRemove.Add(villager);
                continue;
            }

            if (villager.CurrentJob == buildJob && villager.Target == building)
            {
                continue;
            }

            if (villager.CurrentJob == idleJob && entry.Value > 0)
            {
                toRetry ??= [];
                toRetry.Add(villager);
            }
            else
            {
                // Player manually reassigned to another job or retries exhausted.
                toRemove ??= [];
                toRemove.Add(villager);
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                _pendingArrivalRetries.Remove(toRemove[i]);
            }
        }

        if (toRetry != null)
        {
            for (int i = 0; i < toRetry.Count; i++)
            {
                ACropoutVillager villager = toRetry[i];
                _pendingArrivalRetries[villager] = _pendingArrivalRetries[villager] - 1;
                villager.Action(building);
            }
        }
    }

    private void PruneBuilders()
    {
        if (_activeBuilders.Count == 0)
        {
            ActiveBuilderCount = 0;
            return;
        }

        double now = SystemLibrary.GameTimeInSeconds;
        FName buildJob = new("Build");
        List<ACropoutVillager>? stale = null;

        foreach (KeyValuePair<ACropoutVillager, double> entry in _activeBuilders)
        {
            ACropoutVillager villager = entry.Key;
            bool stillActive = villager.IsValid() &&
                               villager.CurrentJob == buildJob &&
                               villager.Target == Owner &&
                               (now - entry.Value) <= BuilderHeartbeatTimeoutSeconds;
            if (!stillActive)
            {
                stale ??= [];
                stale.Add(villager);
            }
        }

        if (stale != null)
        {
            for (int i = 0; i < stale.Count; i++)
            {
                _activeBuilders.Remove(stale[i]);
            }
        }

        ActiveBuilderCount = _activeBuilders.Count;
    }

    private void EnsureStatusWidgetComponent(ABuilding building)
    {
        if (_widgetComponent != null && _widgetComponent.IsValid() &&
            _statusWidget != null && _statusWidget.IsValid())
        {
            return;
        }

        FTransform relativeTransform = new()
        {
            Location = new FVector(0.0, 0.0, 320.0),
            Scale = FVector.One
        };

        _widgetComponent = building.AddComponentByClass<UWidgetComponent>(false, relativeTransform);
        if (_widgetComponent == null || !_widgetComponent.IsValid())
        {
            return;
        }

        _widgetComponent.AttachToComponent(
            building.Scene,
            FName.None,
            EAttachmentRule.KeepRelative,
            EAttachmentRule.KeepRelative,
            EAttachmentRule.KeepRelative,
            false);

        _widgetComponent.WidgetSpace = EWidgetSpace.Screen;
        _widgetComponent.DrawAtDesiredSize = true;

        _statusWidget = CreateWidget(new TSubclassOf<UGFMonument_StatusWidget>(typeof(UGFMonument_StatusWidget)));
        if (_statusWidget != null && _statusWidget.IsValid())
        {
            _statusWidget.EnsureWidgetTreeBuilt();
            _widgetComponent.Widget = _statusWidget;
        }
    }

    private void DestroyStatusWidgetComponent()
    {
        if (_widgetComponent != null && _widgetComponent.IsValid())
        {
            _widgetComponent.DestroyComponent(Owner);
        }

        _widgetComponent = null;
        _statusWidget = null;
    }
}
