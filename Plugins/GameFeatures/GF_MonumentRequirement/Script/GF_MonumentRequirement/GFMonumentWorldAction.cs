using ManagedCropoutSampleProject.Core.Extensions;
using UnrealSharp.Attributes;
using UnrealSharp.Core.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.CropoutSampleProject;
using UnrealSharp.Engine;

namespace GF_MonumentRequirement;

[UClass(ClassFlags.EditInlineNew | ClassFlags.DefaultToInstanced)]
public partial class UGFMonument_WorldAction : UGameFeatureAction_ManagedWorldAction
{
    public UGFMonument_WorldAction()
    {
        RequiredWorkers = 30;
        TargetBuildDurationSeconds = 12.0f;
        ExtraConstructionBounds = 650.0f;
    }

    [UProperty(PropertyFlags.EditAnywhere), Category("Monument Requirement")]
    public partial int RequiredWorkers { get; set; }

    [UProperty(PropertyFlags.EditAnywhere), Category("Monument Requirement")]
    public partial float TargetBuildDurationSeconds { get; set; }

    [UProperty(PropertyFlags.EditAnywhere), Category("Monument Requirement")]
    public partial float ExtraConstructionBounds { get; set; }

    public override void AddToWorld(UWorld world)
    {
        if (!world.IsValid())
        {
            return;
        }

        FGFMonumentConfig config = FGFMonumentConfig.CreateNormalized(
            RequiredWorkers,
            TargetBuildDurationSeconds,
            ExtraConstructionBounds);

        GFMonumentConfigRegistry.Set(world, config);
        world.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?
            .RegisterPlacementRule(this, new FGFMonument_PlacementRule());
    }

    public override void RemoveFromWorld(UWorld world)
    {
        if (!world.IsValid())
        {
            return;
        }

        GFMonumentConfigRegistry.Remove(world);
        world.GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>()?
            .UnregisterPlacementRules(this);
    }
}
