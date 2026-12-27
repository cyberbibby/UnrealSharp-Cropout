#include "CropoutGameFeaturesLibrary.h"
#include "GameFeaturesSubsystem.h"

#if WITH_EDITOR
#include "AssetRegistry/AssetRegistryModule.h"
#include "GameFeatureAction.h"
#include "GameFeatureAction_AddCheats.h"
#include "GameFeatureAction_AddComponents.h"
#include "GameFeatureData.h"
#include "GameFramework/CheatManager.h"
#include "Misc/PackageName.h"
#include "UObject/Package.h"
#include "UObject/SavePackage.h"
#endif

bool UCropoutGameFeaturesLibrary::ActivateGameFeature(const FString& PluginName)
{
	if (!GEngine)
	{
		return false;
	}

	UGameFeaturesSubsystem& Subsystem = UGameFeaturesSubsystem::Get();
	FString PluginURL;
	if (!Subsystem.GetPluginURLByName(PluginName, PluginURL))
	{
		return false;
	}

	Subsystem.LoadAndActivateGameFeaturePlugin(PluginURL, FGameFeaturePluginLoadComplete());
	return true;
}

bool UCropoutGameFeaturesLibrary::DeactivateGameFeature(const FString& PluginName)
{
	if (!GEngine)
	{
		return false;
	}

	UGameFeaturesSubsystem& Subsystem = UGameFeaturesSubsystem::Get();
	FString PluginURL;
	if (!Subsystem.GetPluginURLByName(PluginName, PluginURL))
	{
		return false;
	}

	Subsystem.DeactivateGameFeaturePlugin(PluginURL);
	return true;
}

bool UCropoutGameFeaturesLibrary::IsGameFeatureActive(const FString& PluginName)
{
	if (!GEngine)
	{
		return false;
	}

	UGameFeaturesSubsystem& Subsystem = UGameFeaturesSubsystem::Get();
	FString PluginURL;
	if (!Subsystem.GetPluginURLByName(PluginName, PluginURL))
	{
		return false;
	}

	return Subsystem.IsGameFeaturePluginActive(PluginURL);
}

#if WITH_EDITOR
bool UCropoutGameFeaturesLibrary::ConfigureGameFeatureDataAsset(
	const FString& AssetPackagePath,
	TSubclassOf<UGameFeatureAction> WorldActionClass,
	TSoftClassPtr<AActor> TargetActorClass,
	TSoftClassPtr<UActorComponent> ComponentClass,
	TSoftClassPtr<UCheatManagerExtension> CheatClass)
{
	if (AssetPackagePath.IsEmpty() || !FPackageName::IsValidLongPackageName(AssetPackagePath))
	{
		return false;
	}

	const FString AssetName = FPackageName::GetLongPackageAssetName(AssetPackagePath);
	UPackage* Package = CreatePackage(*AssetPackagePath);
	if (!Package)
	{
		return false;
	}

	Package->FullyLoad();

	UGameFeatureData* GameFeatureData = FindObject<UGameFeatureData>(Package, *AssetName);
	const bool bCreated = (GameFeatureData == nullptr);
	if (!GameFeatureData)
	{
		GameFeatureData = NewObject<UGameFeatureData>(Package, *AssetName, RF_Public | RF_Standalone);
	}

	if (!GameFeatureData)
	{
		return false;
	}

	TArray<TObjectPtr<UGameFeatureAction>>& Actions = GameFeatureData->GetMutableActionsInEditor();
	Actions.Reset();

	if (*WorldActionClass)
	{
		if (UGameFeatureAction* WorldAction = NewObject<UGameFeatureAction>(GameFeatureData, *WorldActionClass, NAME_None, RF_Transactional))
		{
			Actions.Add(WorldAction);
		}
	}

	if (!TargetActorClass.IsNull() && !ComponentClass.IsNull())
	{
		if (UGameFeatureAction_AddComponents* AddComponentsAction = NewObject<UGameFeatureAction_AddComponents>(GameFeatureData, NAME_None, RF_Transactional))
		{
			FGameFeatureComponentEntry Entry;
			Entry.ActorClass = TargetActorClass;
			Entry.ComponentClass = ComponentClass;
			Entry.bClientComponent = true;
			Entry.bServerComponent = true;
			AddComponentsAction->ComponentList.Add(Entry);
			Actions.Add(AddComponentsAction);
		}
	}

	if (!CheatClass.IsNull())
	{
		if (UGameFeatureAction_AddCheats* AddCheatsAction = NewObject<UGameFeatureAction_AddCheats>(GameFeatureData, NAME_None, RF_Transactional))
		{
			AddCheatsAction->CheatManagers.Add(CheatClass);
			AddCheatsAction->bLoadCheatManagersAsync = false;
			Actions.Add(AddCheatsAction);
		}
	}

	GameFeatureData->MarkPackageDirty();
	if (bCreated)
	{
		FAssetRegistryModule::AssetCreated(GameFeatureData);
	}

	const FString FilePath = FPackageName::LongPackageNameToFilename(AssetPackagePath, FPackageName::GetAssetPackageExtension());
	FSavePackageArgs SaveArgs;
	SaveArgs.TopLevelFlags = RF_Public | RF_Standalone;
	SaveArgs.SaveFlags = SAVE_NoError;

	return UPackage::SavePackage(Package, GameFeatureData, *FilePath, SaveArgs);
}
#endif
