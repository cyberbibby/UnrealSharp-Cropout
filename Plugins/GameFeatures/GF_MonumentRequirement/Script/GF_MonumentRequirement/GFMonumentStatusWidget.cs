using UnrealSharp;
using UnrealSharp.Attributes;
using UnrealSharp.Core;
using UnrealSharp.CoreUObject;
using UnrealSharp.CropoutSampleProject;
using UnrealSharp.SlateCore;
using UnrealSharp.UMG;

namespace GF_MonumentRequirement;

[UClass]
public partial class UGFMonument_StatusWidget : UUserWidget
{
    private UBorder? _background;
    private UTextBlock? _statusText;

    public void EnsureWidgetTreeBuilt()
    {
        if (_statusText != null && _statusText.IsValid())
        {
            return;
        }

        UWidget? borderWidget = UCropoutWidgetTreeLibrary.ConstructWidgetInTree(
            this,
            new TSubclassOf<UWidget>(typeof(UBorder)),
            new FName("GFMonument_StatusBorder"));

        UWidget? textWidget = UCropoutWidgetTreeLibrary.ConstructWidgetInTree(
            this,
            new TSubclassOf<UWidget>(typeof(UTextBlock)),
            new FName("GFMonument_StatusText"));

        if (borderWidget is not UBorder border || textWidget is not UTextBlock textBlock)
        {
            return;
        }

        border.BrushColor = new FLinearColor(0.03f, 0.04f, 0.07f, 0.82f);
        border.Padding = new FMargin
        {
            Left = 14.0f,
            Top = 8.0f,
            Right = 14.0f,
            Bottom = 8.0f
        };

        border.SetContent(textBlock);
        UCropoutWidgetTreeLibrary.SetWidgetTreeRoot(this, border);

        _background = border;
        _statusText = textBlock;
    }

    public void SetStatusText(string text, FLinearColor textColor)
    {
        EnsureWidgetTreeBuilt();
        if (_statusText == null || !_statusText.IsValid())
        {
            return;
        }

        _statusText.Text = new FText(text);
        _statusText.ColorAndOpacity = new FSlateColor
        {
            SpecifiedColor = textColor,
            ColorUseRule = ESlateColorStylingMode.UseColor_Specified
        };
    }
}
