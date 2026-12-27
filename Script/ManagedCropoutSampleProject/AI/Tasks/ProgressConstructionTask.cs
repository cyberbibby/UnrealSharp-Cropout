using ManagedCropoutSampleProject.Core.Extensions;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp.AIModule;
using UnrealSharp.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;

namespace ManagedCropoutSampleProject.AI.Tasks;

[UClass]
public partial class UProgressConstructionTask : UCropoutBaseTask
{
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector TargetBuild { get; set; }
    
    public override void ReceiveExecuteAI(AAIController ownerController, APawn controlledPawn)
    {
        AActor target = UBTFunctionLibrary.GetBlackboardValueAsActor(this, TargetBuild);
        if (controlledPawn is not ACropoutVillager villager || target is not ABuilding building ||
            !building.IsValid() || !building.ActorHasTag("Build"))
        {
            FinishExecute(false);
            return;
        }

        ContinueConstruction(villager, building);
    }

    public override void ReceiveAbortAI(AAIController ownerController, APawn controlledPawn)
    {
        if (controlledPawn is ACropoutVillager villager && villager.IsValid())
        {
            ABuilding? building = UBTFunctionLibrary.GetBlackboardValueAsActor(this, TargetBuild) as ABuilding
                ?? villager.Target as ABuilding;
            UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderStopped(villager);
        }

        FinishAbort();
    }

    private void ContinueConstruction(ACropoutVillager villager, ABuilding building)
    {
        UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderWorking(villager);
        villager.PlayWorkAnim(1.0f);
        WaitForWork(1.0f, () =>
        {
            if (!villager.IsValid() || !building.IsValid() ||
                UBTFunctionLibrary.GetBlackboardValueAsActor(this, TargetBuild) != building)
            {
                UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderStopped(villager);
                FinishExecute(false);
                return;
            }

            // Another builder may have finished between work ticks.
            if (building.ActorHasTag("Build") && building.Interact() > 0)
            {
                ContinueConstruction(villager, building);
                return;
            }

            UCropoutBuildingExtensionSubsystem.FindSiteRule(building)?.NotifyBuilderStopped(villager);
            UBTFunctionLibrary.ClearBlackboardValue(this, TargetBuild);
            FinishExecute(true);
        });
    }
}
