using ManagedCropoutSampleProject.AI;

namespace ManagedCropoutSampleProject.Core.Extensions;

public interface ICropoutConstructionSiteRule
{
    float GetAdditionalConstructionBounds();

    void NotifyBuilderWorking(ACropoutVillager villager);

    void NotifyBuilderStopped(ACropoutVillager villager);

    bool TryFilterConstructionProgress(float rawInvestedTime, out float effectiveInvestedTime);
}
