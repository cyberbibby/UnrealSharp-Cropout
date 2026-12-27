using ManagedCropoutSampleProject.Core.Extensions;
using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.CropoutSampleProject;
using UnrealSharp.Engine;

namespace GF_MonumentRequirement;

[UClass]
public partial class UGFMonument_CheatExtension : UCheatManagerExtension
{
    [UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)]
    public void GF_PrepareMonumentTest(int targetVillagers = -1, int resourceAmount = 500)
    {
        if (!World.IsValid())
        {
            return;
        }

        ACropoutGameMode gameMode = World.GameModeAs<ACropoutGameMode>();
        if (!gameMode.IsValid())
        {
            return;
        }

        int desiredVillagers = targetVillagers > 0
            ? targetVillagers
            : GFMonumentConfigRegistry.Get(World).RequiredWorkers;

        int currentVillagers = FGFMonument_PlacementRule.GetLiveVillagerCount(gameMode);
        int needed = Math.Max(0, desiredVillagers - currentVillagers);
        if (needed > 0)
        {
            gameMode.SpawnVillagers(needed);
        }

        if (resourceAmount > 0)
        {
            gameMode.AddResource(new KeyValuePair<EResourceType, int>(EResourceType.Food, resourceAmount));
            gameMode.AddResource(new KeyValuePair<EResourceType, int>(EResourceType.Wood, resourceAmount));
            gameMode.AddResource(new KeyValuePair<EResourceType, int>(EResourceType.Stone, resourceAmount));
        }
    }

    [UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)]
    public void GF_SetMonumentRequiredWorkers(int requiredWorkers)
    {
        if (!World.IsValid())
        {
            return;
        }

        GFMonumentConfigRegistry.UpdateRequiredWorkers(World, Math.Max(1, requiredWorkers));
        World.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?.NotifyPlacementRulesChanged();
    }

    [UFunction(FunctionFlags.Exec | FunctionFlags.BlueprintCallable)]
    public void GF_ToggleMonumentFeature(bool enable)
    {
        if (enable)
        {
            UCropoutGameFeaturesLibrary.ActivateGameFeature("GF_MonumentRequirement");
        }
        else
        {
            UCropoutGameFeaturesLibrary.DeactivateGameFeature("GF_MonumentRequirement");
        }
    }
}
