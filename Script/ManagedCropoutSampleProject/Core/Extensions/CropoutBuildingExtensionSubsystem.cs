using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp;
using UnrealSharp.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;
using UnrealSharp.UnrealSharpCore;

namespace ManagedCropoutSampleProject.Core.Extensions;

[UClass]
public partial class UCropoutBuildingExtensionSubsystem : UCSWorldSubsystem
{
    private readonly List<(object OwnerKey, ICropoutPlacementRule Rule)> _placementRules = [];

    public event Action? PlacementRulesChanged;

    public void RegisterPlacementRule(object ownerKey, ICropoutPlacementRule rule)
    {
        ArgumentNullException.ThrowIfNull(ownerKey);
        ArgumentNullException.ThrowIfNull(rule);

        _placementRules.Add((ownerKey, rule));
        NotifyPlacementRulesChanged();
    }

    public void UnregisterPlacementRules(object ownerKey)
    {
        int removed = _placementRules.RemoveAll(entry => ReferenceEquals(entry.OwnerKey, ownerKey));
        if (removed > 0)
        {
            NotifyPlacementRulesChanged();
        }
    }

    public void NotifyPlacementRulesChanged()
    {
        PlacementRulesChanged?.Invoke();
    }

    public bool EvaluatePlacement(
        TSubclassOf<AInteractable> interactableClass,
        ACropoutGameMode gameMode,
        out string requirementNote)
    {
        requirementNote = string.Empty;
        if (!interactableClass.IsValid || !gameMode.IsValid())
        {
            return true;
        }

        bool allowed = true;
        List<string>? notes = null;

        for (int i = 0; i < _placementRules.Count; i++)
        {
            ICropoutPlacementRule rule = _placementRules[i].Rule;
            if (!rule.AppliesTo(interactableClass))
            {
                continue;
            }

            if (!rule.EvaluatePlacement(interactableClass, gameMode, out string note))
            {
                allowed = false;
            }

            if (!string.IsNullOrEmpty(note))
            {
                notes ??= [];
                notes.Add(note);
            }
        }

        if (notes != null && notes.Count > 0)
        {
            requirementNote = string.Join("\n", notes);
        }

        return allowed;
    }

    public void NotifyBuildingPlaced(AInteractable placedBuilding, ACropoutGameMode gameMode)
    {
        if (!placedBuilding.IsValid() || !gameMode.IsValid())
        {
            return;
        }

        TSubclassOf<AInteractable> placedClass = new(placedBuilding.Class);
        for (int i = 0; i < _placementRules.Count; i++)
        {
            ICropoutPlacementRule rule = _placementRules[i].Rule;
            if (rule.AppliesTo(placedClass))
            {
                rule.OnBuildingPlaced(placedBuilding, gameMode);
            }
        }
    }

    public static ICropoutConstructionSiteRule? FindSiteRule(ABuilding? building)
    {
        if (building == null || !building.IsValid())
        {
            return null;
        }

        IList<UActorComponent> components = building.Components;
        for (int i = 0; i < components.Count; i++)
        {
            UActorComponent component = components[i];
            if (component.IsValid() && component is ICropoutConstructionSiteRule siteRule)
            {
                return siteRule;
            }
        }

        return null;
    }
}
