using UnrealSharp;
using UnrealSharp.Attributes;
using UnrealSharp.Core.Attributes;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;
using UnrealSharp.ModularGameplay;

namespace ManagedCropoutSampleProject.Interactable;

[UClass]
public partial class AInteractable : AActor
{
    public AInteractable()
    {
        OutlineDraw = 1.5f;
        RequireBuild = false;
        EnableGroundBlend = true;
    }
    
    [UProperty(PropertyFlags.EditDefaultsOnly), Category("Meshes")]
    public partial TArray<UStaticMesh> MeshList { get; set; }
    
    [UProperty(DefaultComponent = true, RootComponent = true)]
    public partial USceneComponent Scene { get; set; }
    
    [UProperty(DefaultComponent = true, AttachmentComponent = "Scene")]
    public partial UStaticMeshComponent Mesh { get; set; }
    
    [UProperty(DefaultComponent = true, AttachmentComponent = "Scene")]
    public partial UBoxComponent Box { get; set; }
    
    [UProperty(DefaultComponent = true)]
    public partial UTimelineComponent Timeline { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly)]
    public partial float BoundGap { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly), Category("Visuals")]
    protected partial bool EnableGroundBlend { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly), Category("Visuals")]
    protected partial float OutlineDraw { get; set; }
    
    [UProperty(PropertyFlags.EditDefaultsOnly), Category("Progression")]
    public partial bool RequireBuild { get; set; }

    public float ProgressionState;
    
    public virtual void SetProgressionState(float state)
    {
        ProgressionState = state;

        if (!RequireBuild)
        {
            return;
        }

        Tags.Add("Build"); 
            
        int meshIndex = MathLibrary.Floor(ProgressionState);
        if (meshIndex >= MeshList.Count - 1)
        {
            return;
        }
            
        UStaticMesh newMesh = MeshList[meshIndex];
        Mesh.SetStaticMesh(newMesh);
    }

    public override void BeginPlay()
    {
        GetGameInstanceSubsystem<UGameFrameworkComponentManager>()?.AddReceiver(this);

        FLatentActionInfo actionInfo = new FLatentActionInfo();
        actionInfo.CallbackTarget = this;
        actionInfo.ExecutionFunction = nameof(SetupInteractable);
        SystemLibrary.DelayUntilNextTick(actionInfo);
        
        base.BeginPlay();
    }

    public override void EndPlay(EEndPlayReason endPlayReason)
    {
        GetGameInstanceSubsystem<UGameFrameworkComponentManager>()?.RemoveReceiver(this);
        base.EndPlay(endPlayReason);
    }

    public override void ConstructionScript()
    {
        base.ConstructionScript();
        
        // Creates a collision box around the bounds of the actor rounded to grid spacing. This is what is checked when placing actors to make sure they don't overlap.
        Mesh.GetLocalBounds(out FVector origin, out FVector boxExtent);
        float gridSize = 100.0f;
        FVector newOrigin = boxExtent / 100.0f;
        newOrigin.X = MathLibrary.Round(newOrigin.X / gridSize) * gridSize;
        newOrigin.Y = MathLibrary.Round(newOrigin.Y / gridSize) * gridSize;
        newOrigin.Z = MathLibrary.Round(newOrigin.Z / gridSize) * gridSize;
        
        double XYMax = double.Max(newOrigin.Y, newOrigin.Z);
        double ZMax = double.Max(newOrigin.Z, 100);
        
        FVector newExtent = new FVector(double.Max(XYMax, 100), double.Max(XYMax, 100), double.Max(ZMax, 100));
        newExtent += BoundGap * 100.0f;
        Box.SetBoxExtent(newExtent);
    }

    public virtual float Interact()
    {
        return 0.0f;
    }

    public async void PlayWobble(FVector wobbleLocation)
    {
        UInteractableSettings settings = GetDefault<UInteractableSettings>();
        UCurveFloat curveFloat = await settings.WobbleCurve.LoadAsync();

        FVector wobbleVector = wobbleLocation - ActorLocation;
        Mesh.SetVectorParameterValueOnMaterials("Wobble Vector", wobbleVector);
        
        TDelegate<FOnTimelineFloat> onReceiveTimelineValue = new TDelegate<FOnTimelineFloat>();
        onReceiveTimelineValue.BindUFunction(this, nameof(OnTimelineFloat));
        
        Timeline.AddInterpFloat(curveFloat, onReceiveTimelineValue);
        Timeline.Looping = false;
        Timeline.Play();
    }
    
    public void StopWobble()
    {
        Timeline.Reverse();
    }
    
    [UFunction]
    public void OnTimelineFloat(float value)
    {
        Mesh.SetScalarParameterValueOnMaterials("Wobble", value);
    }
    
    public virtual void PlacementMode()
    {
        EnableGroundBlend = false;
        Mesh.SetStaticMesh(MeshList[0]);
        Tags.Add("PlacementMode");
    }

    [UFunction]
    public void SetupInteractable()
    {
        SetupRenderTarget();
        RemoveOverlappingInteractables();
    }

    private void SetupRenderTarget()
    {
        if (!EnableGroundBlend || OutlineDraw <= 0 || ActorHasTag("PlacementMode"))
        {
            return;
        }

        UInteractableSettings settings = GetDefault<UInteractableSettings>();
        if (settings.RenderTarget.LoadSynchronous() is not { } target ||
            settings.DrawMaterial.LoadSynchronous() is not { } material)
        {
            return;
        }

        GetActorBounds(false, out _, out FVector extent);
        double radius = Math.Min(extent.X, extent.Y);
        if (this is not ACrop)
        {
            // The sample includes a grid-aligned square in the visual bounds. Reconstruct
            // its rotated width without resizing the collision box used by navigation.
            Mesh.GetLocalBounds(out _, out FVector max);
            double halfSize = (Math.Round(Math.Max(max.X, max.Y) / 100) + BoundGap) * 100;
            FVector axis = ActorTransform.TransformVector(new FVector(halfSize, 0, 0));
            radius = Math.Max(radius, Math.Abs(axis.X) + Math.Abs(axis.Y));
        }

        // The landscape mask covers world coordinates from -10000 to +10000.
        FVector location = ActorLocation;
        FVector2D center = new((location.X + 10000) / 20000, (location.Y + 10000) / 20000);
        double diameter = radius * OutlineDraw / 10000;
        GroundMask.Draw(target, material, center, diameter);
    }

    private void RemoveOverlappingInteractables()
    {
        if (ActorHasTag("PlacementMode"))
        {
            return;
        }

        GetOverlappingActors<AInteractable>(out IList<AInteractable> actors);
        FVector myLocation = ActorLocation;
        
        foreach (AInteractable actor in actors)
        {
            if (FVector.Distance(myLocation, actor.ActorLocation) < 5 && !actor.ActorHasTag("PlacementMode"))
            {
                actor.DestroyActor();
            }
        }
    }
}
