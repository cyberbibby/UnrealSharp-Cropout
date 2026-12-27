using ManagedCropoutSampleProject.AI;
using ManagedCropoutSampleProject.Core.Extensions;
using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using ManagedCropoutSampleProject.Interactable.Buildings;
using UnrealSharp;
using UnrealSharp.Core;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;

namespace GF_MonumentRequirement;

public sealed class FGFMonument_PlacementRule : ICropoutPlacementRule
{
    public bool AppliesTo(TSubclassOf<AInteractable> interactableClass)
    {
        return interactableClass.IsValid && interactableClass.IsChildOf(typeof(AEndGameBuilding));
    }

    public bool EvaluatePlacement(
        TSubclassOf<AInteractable> interactableClass,
        ACropoutGameMode gameMode,
        out string requirementNote)
    {
        FGFMonumentConfig config = GFMonumentConfigRegistry.Get(gameMode.World);
        int required = config.RequiredWorkers;
        int current = GetLiveVillagerCount(gameMode);

        requirementNote = $"需 {required} 工人 (当前 {current}/{required})";
        return current >= required;
    }

    public void OnBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)
    {
        if (!placedBuilding.IsValid())
        {
            return;
        }

        FGFMonumentConfig config = GFMonumentConfigRegistry.Get(placedBuilding.World);
        int targetCount = config.RequiredWorkers;

        UGameplayStatics.GetAllActorsOfClass<ACropoutVillager>(out IList<ACropoutVillager> allVillagers);
        if (allVillagers.Count == 0)
        {
            return;
        }

        FVector buildingLocation = placedBuilding.ActorLocation;
        FName idleJob = new("Idle");

        List<ACropoutVillager> candidates = allVillagers
            .Where(v => v.IsValid())
            .OrderBy(v => v.CurrentJob == idleJob ? 0 : 1)
            .ThenBy(v => FVector.Distance(v.ActorLocation, buildingLocation))
            .Take(targetCount)
            .ToList();

        foreach (ACropoutVillager villager in candidates)
        {
            villager.Action(placedBuilding);
        }

        if (placedBuilding is ABuilding building &&
            UCropoutBuildingExtensionSubsystem.FindSiteRule(building) is UGFMonument_SiteComponent siteComponent)
        {
            siteComponent.TrackAutoRalliedVillagers(candidates);
        }
    }

    internal static int GetLiveVillagerCount(ACropoutGameMode gameMode)
    {
        if (gameMode.VillagerCount > 0)
        {
            return gameMode.VillagerCount;
        }

        UGameplayStatics.GetAllActorsOfClass<ACropoutVillager>(out IList<ACropoutVillager> villagers);
        int liveActors = 0;
        for (int i = 0; i < villagers.Count; i++)
        {
            if (villagers[i].IsValid())
            {
                liveActors++;
            }
        }

        return liveActors;
    }
}
