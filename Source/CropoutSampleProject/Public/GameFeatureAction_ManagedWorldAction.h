#pragma once

#include "CoreMinimal.h"
#include "GameFeatureAction.h"
#include "GameFeaturesSubsystem.h"
#include "GameFeatureAction_ManagedWorldAction.generated.h"

class UGameInstance;
class UWorld;

/**
 * Base GameFeatureAction that tracks game worlds across activation, world transitions,
 * and deactivation, forwarding per-world lifecycle hooks to C# (UnrealSharp) subclasses.
 *
 * Note: K2_AddToWorld and K2_RemoveFromWorld intentionally omit BlueprintCallable so
 * UnrealSharp's FunctionExporter emits them as C# virtual methods (AddToWorld / RemoveFromWorld).
 */
UCLASS(Abstract, Blueprintable, EditInlineNew, DefaultToInstanced)
class CROPOUTSAMPLEPROJECT_API UGameFeatureAction_ManagedWorldAction : public UGameFeatureAction
{
	GENERATED_BODY()

public:
	virtual UWorld* GetWorld() const override;
	virtual void OnGameFeatureActivating(FGameFeatureActivatingContext& Context) override;
	virtual void OnGameFeatureDeactivating(FGameFeatureDeactivatingContext& Context) override;

protected:
	UFUNCTION(BlueprintNativeEvent, Category = "GameFeature")
	void K2_AddToWorld(UWorld* World);
	virtual void K2_AddToWorld_Implementation(UWorld* World) {}

	UFUNCTION(BlueprintNativeEvent, Category = "GameFeature")
	void K2_RemoveFromWorld(UWorld* World);
	virtual void K2_RemoveFromWorld_Implementation(UWorld* World) {}

private:
	struct FPerContextData
	{
		FDelegateHandle GameInstanceStartHandle;
		FDelegateHandle GameInstanceWorldChangedHandle;
		FDelegateHandle PostWorldInitHandle;
		FDelegateHandle WorldCleanupHandle;
		TSet<TWeakObjectPtr<UWorld>> ActiveWorlds;
	};

	void TryAddWorld(UWorld* World, const FGameFeatureStateChangeContext& ChangeContext, FPerContextData& Data);
	void TryRemoveWorld(UWorld* World, FPerContextData& Data);
	void HandleGameInstanceStart(UGameInstance* GameInstance, FGameFeatureStateChangeContext ChangeContext);
	void HandleGameInstanceWorldChanged(UGameInstance* GameInstance, UWorld* OldWorld, UWorld* NewWorld, FGameFeatureStateChangeContext ChangeContext);
	void HandlePostWorldInitialization(UWorld* World, const UWorld::InitializationValues IVS, FGameFeatureStateChangeContext ChangeContext);
	void HandleWorldCleanup(UWorld* World, bool bSessionEnded, bool bCleanupResources, FGameFeatureStateChangeContext ChangeContext);

	TMap<FGameFeatureStateChangeContext, FPerContextData> ContextData;
	TWeakObjectPtr<UWorld> CurrentDispatchWorld;
};
