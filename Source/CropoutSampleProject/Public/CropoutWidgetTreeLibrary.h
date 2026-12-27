#pragma once

#include "CoreMinimal.h"
#include "Kismet/BlueprintFunctionLibrary.h"
#include "CropoutWidgetTreeLibrary.generated.h"

class UUserWidget;
class UWidget;

/**
 * Generic UWidgetTree helpers allowing pure-C# UUserWidget subclasses to build
 * UMG widget hierarchies without requiring binary Widget Blueprint assets.
 */
UCLASS()
class CROPOUTSAMPLEPROJECT_API UCropoutWidgetTreeLibrary : public UBlueprintFunctionLibrary
{
	GENERATED_BODY()

public:
	UFUNCTION(BlueprintCallable, Category = "UI|WidgetTree")
	static UWidget* ConstructWidgetInTree(UUserWidget* OwnerWidget, TSubclassOf<UWidget> WidgetClass, FName WidgetName = NAME_None);

	UFUNCTION(BlueprintCallable, Category = "UI|WidgetTree")
	static bool SetWidgetTreeRoot(UUserWidget* OwnerWidget, UWidget* RootWidget);
};
