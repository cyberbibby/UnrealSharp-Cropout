using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp;

namespace ManagedCropoutSampleProject.Core.Extensions;

public interface ICropoutPlacementRule
{
    bool AppliesTo(TSubclassOf<AInteractable> interactableClass);

    bool EvaluatePlacement(
        TSubclassOf<AInteractable> interactableClass,
        ACropoutGameMode gameMode,
        out string requirementNote);

    void OnBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode);
}
