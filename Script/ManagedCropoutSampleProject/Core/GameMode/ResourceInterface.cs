using ManagedCropoutSampleProject.Interactable;

namespace ManagedCropoutSampleProject.Core.GameMode;

public interface IResourceSource
{
    public void RemoveResource(out KeyValuePair<EResourceType, int> resource);
}

public interface IResourceReceiver
{
    public void AddResource(KeyValuePair<EResourceType, int> resource);
}
