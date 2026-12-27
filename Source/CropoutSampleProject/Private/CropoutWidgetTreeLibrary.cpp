#include "CropoutWidgetTreeLibrary.h"
#include "Blueprint/UserWidget.h"
#include "Blueprint/WidgetTree.h"
#include "Components/Widget.h"

UWidget* UCropoutWidgetTreeLibrary::ConstructWidgetInTree(UUserWidget* OwnerWidget, TSubclassOf<UWidget> WidgetClass, FName WidgetName)
{
	if (!OwnerWidget || !OwnerWidget->WidgetTree || !*WidgetClass)
	{
		return nullptr;
	}

	return OwnerWidget->WidgetTree->ConstructWidget<UWidget>(*WidgetClass, WidgetName);
}

bool UCropoutWidgetTreeLibrary::SetWidgetTreeRoot(UUserWidget* OwnerWidget, UWidget* RootWidget)
{
	if (!OwnerWidget || !OwnerWidget->WidgetTree)
	{
		return false;
	}

	OwnerWidget->WidgetTree->RootWidget = RootWidget;
	return true;
}
