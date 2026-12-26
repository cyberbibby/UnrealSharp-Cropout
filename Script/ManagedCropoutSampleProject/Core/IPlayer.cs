using ManagedCropoutSampleProject.Interactable;
using UnrealSharp;

namespace ManagedCropoutSampleProject.Core;

public interface IPlayer
{
    public void BeginBuild(TSubclassOf<AInteractable> targetClass, IDictionary<EResourceType, int> resourceCost);
    public void SwitchBuildMode(bool switchBuildMode);
}
