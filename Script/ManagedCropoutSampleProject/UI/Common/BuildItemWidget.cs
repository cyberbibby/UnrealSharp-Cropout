using ManagedCropoutSampleProject.Core;
using ManagedCropoutSampleProject.Core.Extensions;
using ManagedCropoutSampleProject.Core.GameMode;
using ManagedCropoutSampleProject.Interactable;
using UnrealSharp;
using UnrealSharp.Attributes;
using UnrealSharp.CommonUI;
using UnrealSharp.Core.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;
using UnrealSharp.UMG;

namespace ManagedCropoutSampleProject.UI.Common;

[UClass]
public partial class UBuildItemWidget : UCommonButtonBase
{
    [UProperty(PropertyFlags.BlueprintReadOnly), UMetaData("BindWidget")]
    public partial USizeBox BaseSize { get; set; }
    
    [UProperty(PropertyFlags.BlueprintReadOnly), UMetaData("BindWidget")]
    public partial UImage Img_Icon { get; set; }
    
    [UProperty(PropertyFlags.BlueprintReadOnly), UMetaData("BindWidget")]
    public partial UBorder BG { get; set; }
    
    [UProperty(PropertyFlags.BlueprintReadOnly), UMetaData("BindWidget")]
    public partial UCommonTextBlock Txt_Title { get; set; }
    
    [UProperty(PropertyFlags.BlueprintReadOnly), UMetaData("BindWidget")]
    public partial UHorizontalBox CostContainer { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly)]
    public partial TSubclassOf<UBuildItemCostWidget> CostWidgetClass { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly)]
    public partial TSubclassOf<UCommonActivatableWidget> ConfirmWidgetClass { get; set; }
    
    [UProperty(PropertyFlags.Transient), BindWidgetAnim]
    public partial UWidgetAnimation Loop_Hover { get; set; }
    
    [UProperty(PropertyFlags.Transient), BindWidgetAnim]
    public partial UWidgetAnimation Highlight_In { get; set; }
    
    [UProperty]
    private partial TSubclassOf<AInteractable> InteractableClass { get; set; }

    [UProperty(PropertyFlags.EditAnywhere)]
    private partial FResourceInfo TableData { get; set; }

    private bool _enableBuilding = true;
    
    public void InitializeFrom(FResourceInfo inTableData)
    {
        TableData = inTableData;
        _enableBuilding = true;

        UpdateVisuals();
        PopulateCost();
        CheckIfItemEnabled();
    }

    public override void Construct()
    {
        ACropoutGameMode gameMode = World.GameModeAs<ACropoutGameMode>();
        if (gameMode.IsValid())
        {
            gameMode.OnResourceChanged += OnResourceChanged;
            gameMode.OnUpdateVillagers += OnVillagersUpdated;
        }

        UCropoutBuildingExtensionSubsystem? extensionSubsystem = GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>();
        if (extensionSubsystem != null)
        {
            extensionSubsystem.PlacementRulesChanged += CheckIfItemEnabled;
        }

        CheckIfItemEnabled();
        
        base.Construct();
    }

    public override void Destruct()
    {
        if (World.IsValid())
        {
            ACropoutGameMode gameMode = World.GameModeAs<ACropoutGameMode>();
            if (gameMode.IsValid())
            {
                gameMode.OnResourceChanged -= OnResourceChanged;
                gameMode.OnUpdateVillagers -= OnVillagersUpdated;
            }

            UCropoutBuildingExtensionSubsystem? extensionSubsystem = GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>();
            if (extensionSubsystem != null)
            {
                extensionSubsystem.PlacementRulesChanged -= CheckIfItemEnabled;
            }
        }

        base.Destruct();
    }

    public override void BP_OnClicked()
    {
        IPlayer pawnInterface = (IPlayer) OwningPlayerPawn;
        
        if (pawnInterface != null)
        {
            pawnInterface.BeginBuild(InteractableClass, TableData.Cost);
        }

        ACropoutGameMode player = World.GameModeAs<ACropoutGameMode>();
        player.AddUI(ConfirmWidgetClass);
    }

    public override void BP_OnHovered()
    {
        BaseSize.MinDesiredHeight = 300.0f;
        PlayAnimation(Loop_Hover);
        PlayAnimation(Highlight_In);
        
        base.BP_OnHovered();
    }

    public override void BP_OnUnhovered()
    {
        BaseSize.MinDesiredHeight = 250.0f;
        StopAnimation(Loop_Hover);
        StopAnimation(Highlight_In);
        base.BP_OnUnhovered();
    }

    async void UpdateVisuals()
    {
        try
        {
            Txt_Title.Text = TableData.Title;
            Img_Icon.SetBrushFromSoftTexture(TableData.UIIcon);
        
            InteractableClass = await TableData.TargetClass.LoadAsync();
            if (!this.IsValid())
            {
                return;
            }
            BG.BrushColor = MathLibrary.Conv_ColorToLinearColor(TableData.TabColor);
            CheckIfItemEnabled();
        }
        catch (Exception e)
        {
            LogCropout.Log(e.Message);
        }
    }

    void PopulateCost()
    {
        CostContainer.ClearChildren();
        
        foreach (KeyValuePair<EResourceType, int> cost in TableData.Cost)
        {
            UBuildItemCostWidget costWidget = CreateWidget(CostWidgetClass);
            costWidget.InitializeFromResourceCost(cost);
            UHorizontalBoxSlot slot = CostContainer.AddChildToHorizontalBox(costWidget);
            slot.Size = new FSlateChildSize
            {
                Value = 1,
                SizeRule = ESlateSizeRule.Fill
            };
        }
    }

    [UFunction]
    public void OnResourceChanged(EResourceType resourceType, int amount)
    {
        CheckIfItemEnabled();
    }

    [UFunction]
    public void OnVillagersUpdated(int villagerCount)
    {
        CheckIfItemEnabled();
    }

    public void RefreshItemState()
    {
        CheckIfItemEnabled();
    }

    void CheckIfItemEnabled()
    {
        if (!this.IsValid() || !World.IsValid())
        {
            return;
        }

        ACropoutGameMode gameMode = World.GameModeAs<ACropoutGameMode>();
        if (!gameMode)
        {
            return;
        }

        bool canAfford = gameMode.CanAfford(TableData.Cost);
        bool passesRules = true;
        string requirementNote = string.Empty;

        UCropoutBuildingExtensionSubsystem? extensionSubsystem = GetWorldSubsystem<UCropoutBuildingExtensionSubsystem>();
        if (extensionSubsystem != null && InteractableClass.IsValid)
        {
            passesRules = extensionSubsystem.EvaluatePlacement(InteractableClass, gameMode, out requirementNote);
        }

        if (Txt_Title.IsValid())
        {
            Txt_Title.Text = string.IsNullOrEmpty(requirementNote)
                ? TableData.Title
                : $"{TableData.Title}\n{requirementNote}";
        }

        _enableBuilding = canAfford && passesRules;
        SetIsInteractionEnabled(_enableBuilding);
    }
}
