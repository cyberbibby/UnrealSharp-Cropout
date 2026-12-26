using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp.AIModule;
using UnrealSharp.Attributes;
using UnrealSharp.Engine;

namespace ManagedCropoutSampleProject.AI.Tasks;

[UClass]
public partial class UTransferResourceTask : UCropoutBaseTask
{
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector GiveTo { get; set; }
    
    [UProperty(PropertyFlags.EditInstanceOnly)]
    public partial FBlackboardKeySelector TakeFrom { get; set; }

    public override void ReceiveExecute(AActor ownerActor)
    {
        AActor takeFromActor = UBTFunctionLibrary.GetBlackboardValueAsActor(this, TakeFrom);
        AActor giveToActor = UBTFunctionLibrary.GetBlackboardValueAsActor(this, GiveTo);

        if (takeFromActor == null || giveToActor == null)
        {
            FinishExecute(false);
            return;
        }

        if (giveToActor is ACropoutVillager { Quantity: > 0 })
        {
            FinishExecute(true);
            return;
        }
        
        if (takeFromActor is not IResourceSource source)
        {
            FinishExecute(false);
            return;
        }
        
        if (giveToActor is not IResourceReceiver receiver)
        {
            FinishExecute(false);
            return;
        }
        
        source.RemoveResource(out KeyValuePair<EResourceType, int> pair);
        receiver.AddResource(pair);
        FinishExecute(true);
    }
}
