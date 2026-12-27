#include "GameFeatureAction_ManagedWorldAction.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"

UWorld* UGameFeatureAction_ManagedWorldAction::GetWorld() const
{
	if (UWorld* World = CurrentDispatchWorld.Get())
	{
		return World;
	}

	return Super::GetWorld();
}

void UGameFeatureAction_ManagedWorldAction::OnGameFeatureActivating(FGameFeatureActivatingContext& Context)
{
	FGameFeatureStateChangeContext ChangeContext(Context);
	FPerContextData& Data = ContextData.FindOrAdd(ChangeContext);

	if (!Data.GameInstanceStartHandle.IsValid())
	{
		Data.GameInstanceStartHandle = FWorldDelegates::OnStartGameInstance.AddUObject(
			this, &UGameFeatureAction_ManagedWorldAction::HandleGameInstanceStart, ChangeContext);
	}

	if (!Data.GameInstanceWorldChangedHandle.IsValid())
	{
		Data.GameInstanceWorldChangedHandle = FWorldDelegates::OnGameInstanceWorldChanged.AddUObject(
			this, &UGameFeatureAction_ManagedWorldAction::HandleGameInstanceWorldChanged, ChangeContext);
	}

	if (!Data.PostWorldInitHandle.IsValid())
	{
		Data.PostWorldInitHandle = FWorldDelegates::OnPostWorldInitialization.AddUObject(
			this, &UGameFeatureAction_ManagedWorldAction::HandlePostWorldInitialization, ChangeContext);
	}

	if (!Data.WorldCleanupHandle.IsValid())
	{
		Data.WorldCleanupHandle = FWorldDelegates::OnWorldCleanup.AddUObject(
			this, &UGameFeatureAction_ManagedWorldAction::HandleWorldCleanup, ChangeContext);
	}

	if (GEngine)
	{
		for (const FWorldContext& WorldContext : GEngine->GetWorldContexts())
		{
			if (ChangeContext.ShouldApplyToWorldContext(WorldContext))
			{
				TryAddWorld(WorldContext.World(), ChangeContext, Data);
			}
		}
	}
}

void UGameFeatureAction_ManagedWorldAction::OnGameFeatureDeactivating(FGameFeatureDeactivatingContext& Context)
{
	FGameFeatureStateChangeContext ChangeContext(Context);
	FPerContextData* Data = ContextData.Find(ChangeContext);
	if (!Data)
	{
		return;
	}

	if (Data->GameInstanceStartHandle.IsValid())
	{
		FWorldDelegates::OnStartGameInstance.Remove(Data->GameInstanceStartHandle);
		Data->GameInstanceStartHandle.Reset();
	}

	if (Data->GameInstanceWorldChangedHandle.IsValid())
	{
		FWorldDelegates::OnGameInstanceWorldChanged.Remove(Data->GameInstanceWorldChangedHandle);
		Data->GameInstanceWorldChangedHandle.Reset();
	}

	if (Data->PostWorldInitHandle.IsValid())
	{
		FWorldDelegates::OnPostWorldInitialization.Remove(Data->PostWorldInitHandle);
		Data->PostWorldInitHandle.Reset();
	}

	if (Data->WorldCleanupHandle.IsValid())
	{
		FWorldDelegates::OnWorldCleanup.Remove(Data->WorldCleanupHandle);
		Data->WorldCleanupHandle.Reset();
	}

	TArray<TWeakObjectPtr<UWorld>> WorldsToRemove = Data->ActiveWorlds.Array();
	Data->ActiveWorlds.Empty();

	for (const TWeakObjectPtr<UWorld>& WeakWorld : WorldsToRemove)
	{
		if (UWorld* World = WeakWorld.Get())
		{
			TGuardValue<TWeakObjectPtr<UWorld>> WorldGuard(CurrentDispatchWorld, World);
			K2_RemoveFromWorld(World);
		}
	}

	ContextData.Remove(ChangeContext);
}

void UGameFeatureAction_ManagedWorldAction::TryAddWorld(UWorld* World, const FGameFeatureStateChangeContext& ChangeContext, FPerContextData& Data)
{
	if (!World || !World->IsGameWorld() || !World->bIsWorldInitialized || !World->GetGameInstance())
	{
		return;
	}

	const FWorldContext* WorldContext = World->GetGameInstance()->GetWorldContext();
	if (!WorldContext || !ChangeContext.ShouldApplyToWorldContext(*WorldContext))
	{
		return;
	}

	const TWeakObjectPtr<UWorld> WeakWorld(World);
	if (Data.ActiveWorlds.Contains(WeakWorld))
	{
		return;
	}

	Data.ActiveWorlds.Add(WeakWorld);
	TGuardValue<TWeakObjectPtr<UWorld>> WorldGuard(CurrentDispatchWorld, World);
	K2_AddToWorld(World);
}

void UGameFeatureAction_ManagedWorldAction::TryRemoveWorld(UWorld* World, FPerContextData& Data)
{
	if (!World)
	{
		return;
	}

	const TWeakObjectPtr<UWorld> WeakWorld(World);
	if (Data.ActiveWorlds.Remove(WeakWorld) > 0)
	{
		TGuardValue<TWeakObjectPtr<UWorld>> WorldGuard(CurrentDispatchWorld, World);
		K2_RemoveFromWorld(World);
	}
}

void UGameFeatureAction_ManagedWorldAction::HandleGameInstanceStart(UGameInstance* GameInstance, FGameFeatureStateChangeContext ChangeContext)
{
	if (!GameInstance)
	{
		return;
	}

	if (FPerContextData* Data = ContextData.Find(ChangeContext))
	{
		TryAddWorld(GameInstance->GetWorld(), ChangeContext, *Data);
	}
}

void UGameFeatureAction_ManagedWorldAction::HandleGameInstanceWorldChanged(UGameInstance* GameInstance, UWorld* OldWorld, UWorld* NewWorld, FGameFeatureStateChangeContext ChangeContext)
{
	if (!GameInstance)
	{
		return;
	}

	if (FPerContextData* Data = ContextData.Find(ChangeContext))
	{
		if (OldWorld)
		{
			TryRemoveWorld(OldWorld, *Data);
		}
		if (NewWorld)
		{
			TryAddWorld(NewWorld, ChangeContext, *Data);
		}
	}
}

void UGameFeatureAction_ManagedWorldAction::HandlePostWorldInitialization(UWorld* World, const UWorld::InitializationValues IVS, FGameFeatureStateChangeContext ChangeContext)
{
	if (FPerContextData* Data = ContextData.Find(ChangeContext))
	{
		TryAddWorld(World, ChangeContext, *Data);
	}
}

void UGameFeatureAction_ManagedWorldAction::HandleWorldCleanup(UWorld* World, bool bSessionEnded, bool bCleanupResources, FGameFeatureStateChangeContext ChangeContext)
{
	if (FPerContextData* Data = ContextData.Find(ChangeContext))
	{
		TryRemoveWorld(World, *Data);
	}
}
