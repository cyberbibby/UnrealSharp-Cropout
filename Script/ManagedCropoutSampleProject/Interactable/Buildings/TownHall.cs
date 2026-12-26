using UnrealSharp.Attributes;
using UnrealSharp.Engine;

namespace ManagedCropoutSampleProject.Interactable.Buildings;

[UClass]
public partial class ATownHall : ABuilding
{
    public ATownHall()
    {
        OutlineDraw = 1.25f;
    }

    public override void ConstructionScript()
    {
        base.ConstructionScript();

        const string collectionTag = "All Resources";
        if (!ActorHasTag(collectionTag))
        {
            Tags.Add(collectionTag);
        }
    }

    public override void BeginPlay()
    {
        APlayerController playerController = UGameplayStatics.GetPlayerController(0);
        playerController.ControlledPawn.SetActorLocation(ActorLocation, false, out _, false);
        base.BeginPlay();
    }
}
