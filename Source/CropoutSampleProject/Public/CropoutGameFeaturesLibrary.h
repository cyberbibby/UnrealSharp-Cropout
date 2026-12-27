#pragma once

#include "CoreMinimal.h"
#include "Kismet/BlueprintFunctionLibrary.h"
#include "CropoutGameFeaturesLibrary.generated.h"

class AActor;
class UActorComponent;
class UCheatManagerExtension;
class UGameFeatureAction;

/**
 * Thin Blueprint/C# bridge over UGameFeaturesSubsystem (whose runtime control
 * methods are non-UFUNCTION C++ APIs).
 */
UCLASS()
class CROPOUTSAMPLEPROJECT_API UCropoutGameFeaturesLibrary : public UBlueprintFunctionLibrary
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintCallable, Category = "GameFeatures")
	static bool ActivateGameFeature(const FString& PluginName);

	UFUNCTION(BlueprintCallable, Category = "GameFeatures")
	static bool DeactivateGameFeature(const FString& PluginName);

	UFUNCTION(BlueprintCallable, Category = "GameFeatures")
	static bool IsGameFeatureActive(const FString& PluginName);

#if WITH_EDITOR
	/**
	 * Editor-only helper to create or update a UGameFeatureData asset with a WorldAction,
	 * an AddComponents entry, and an AddCheats entry via GetMutableActionsInEditor().
	 */
	UFUNCTION(BlueprintCallable, Category = "GameFeatures|Editor")
	static bool ConfigureGameFeatureDataAsset(
		const FString& AssetPackagePath,
		TSubclassOf<UGameFeatureAction> WorldActionClass,
		TSoftClassPtr<AActor> TargetActorClass,
		TSoftClassPtr<UActorComponent> ComponentClass,
		TSoftClassPtr<UCheatManagerExtension> CheatClass);
#endif
};
