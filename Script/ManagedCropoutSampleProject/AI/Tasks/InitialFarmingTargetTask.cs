using ManagedCropoutSampleProject.Interactable;
using ManagedCropoutSampleProject.Interactable.Buildings;
using UnrealSharp.AIModule;
using UnrealSharp.Attributes;
using UnrealSharp.Core.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;

namespace ManagedCropoutSampleProject.AI.Tasks;

[UClass]
public partial class UInitialFarmingTargetTask : UCropoutBaseTask
{
    [UProperty(PropertyFlags.EditInstanceOnly), Category("Target Classes")]
    public partial FBlackboardKeySelector Key_ResourceClass { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly), Category("Target Classes")]
    public partial FBlackboardKeySelector Key_CollectionClass { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector Key_Resource { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector Key_TownHall { get; set; }

    public override void ReceiveExecuteAI(AAIController ownerController, APawn controlledPawn)
    {
        AActor resource = UBTFunctionLibrary.GetBlackboardValueAsActor(this, Key_Resource);

        if (resource is not ACrop || resource.ActorHasTag("PlacementMode"))
        {
            UGameplayStatics.GetAllActorsOfClass(typeof(ACrop), out IList<AActor> crops);
            var plots = crops.Where(c => !c.ActorHasTag("PlacementMode")).ToList();
            if (plots.Count == 0)
            {
                FinishExecute(false);
                return;
            }

            var available = plots.Where(c => c.ActorHasTag("Harvest") || c.ActorHasTag("Ready")).ToList();
            if (available.Count == 0)
            {
                // All plots are growing or occupied. Keep the assignment until one opens up.
                WaitForWork(0.5f, () => ReceiveExecuteAI(ownerController, controlledPawn));
                return;
            }

            AActor nearest = UGameplayStatics.FindNearestActor(controlledPawn.ActorLocation, available, out _);
            UBTFunctionLibrary.SetBlackboardValueAsObject(this, Key_Resource, nearest);
        }
        
        UBTFunctionLibrary.SetBlackboardValueAsClass(this, Key_ResourceClass, typeof(ACrop));
        UBTFunctionLibrary.SetBlackboardValueAsClass(this, Key_CollectionClass, typeof(ABuilding));

        ATownHall townHall = UGameplayStatics.GetActorOfClass<ATownHall>();
        UBTFunctionLibrary.SetBlackboardValueAsObject(this, Key_TownHall, townHall);
            
        FinishExecute(true);
    }
}
