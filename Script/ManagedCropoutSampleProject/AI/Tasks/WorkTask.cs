using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp.AIModule;
using UnrealSharp.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;

namespace ManagedCropoutSampleProject.AI.Tasks;

[UClass]
public partial class UWorkTask : UCropoutBaseTask
{
    public UWorkTask()
    {
        DelayMultiplier = 1.0f;
    }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector DelayKey { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector GiveTo { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector TakeFrom { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial float DelayMultiplier { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    private partial AInteractable? Interactable { get; set; }
    
    public override void ReceiveExecuteAI(AAIController ownerController, APawn controlledPawn)
    {
        // A failed trip to the collection point can restart this sequence with a full crate.
        if (controlledPawn is ACropoutVillager { Quantity: > 0 })
        {
            FinishExecute(true);
            return;
        }

        AActor takeFromActor = UBTFunctionLibrary.GetBlackboardValueAsActor(this, TakeFrom);
        AActor giveToActor = UBTFunctionLibrary.GetBlackboardValueAsActor(this, GiveTo);

        if (takeFromActor is not AResource source || !source.IsValid() ||
            controlledPawn.Tags.Count == 0 || !source.ActorHasTag(controlledPawn.Tags[0]) ||
            source.ActorHasTag("PlacementMode"))
        {
            UBTFunctionLibrary.ClearBlackboardValue(this, TakeFrom);
            FinishExecute(false);
            return;
        }

        if (controlledPawn is not IVillager villager || giveToActor is not IResourceReceiver ||
            !giveToActor.IsValid())
        {
            FinishExecute(false);
            return;
        }

        Interactable = source;
        source.PlayWobble(controlledPawn.ActorLocation);
        float delay = source.Interact();
        villager.PlayWorkAnim(delay);

        WaitForWork(delay, () => CompleteCollection(source, giveToActor));
    }

    private void CompleteCollection(AResource source, AActor giveToActor)
    {
        if (!giveToActor.IsValid() || giveToActor is not IResourceReceiver receiver)
        {
            FinishExecute(false);
            return;
        }
        
        if (!source.IsValid())
        {
            FinishExecute(false);
            return;
        }
        
        source.RemoveResource(out KeyValuePair<EResourceType, int> resource);
        receiver.AddResource(resource);
        
        FinishExecute(true);
    }

    public override void ReceiveAbortAI(AAIController ownerController, APawn controlledPawn)
    {
        if (Interactable != null && Interactable.IsValid())
        {
            Interactable.StopWobble();
        }

        base.ReceiveAbortAI(ownerController, controlledPawn);
    }
}
