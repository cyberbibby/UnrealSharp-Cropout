using UnrealSharp.Attributes;
using UnrealSharp.EnhancedInput;

namespace ManagedCropoutSampleProject.Core;

[UClass]
public partial class UCropoutNormalizeModifier : UInputModifier
{
    public UCropoutNormalizeModifier()
    {
        NormalizeRange = 90.0;
    }

    [UProperty(PropertyFlags.EditAnywhere)]
    public partial double NormalizeRange { get; set; }

    protected override FInputActionValue ModifyRaw_Implementation(UEnhancedPlayerInput playerInput,
        FInputActionValue currentValue, float deltaTime)
    {
        UEnhancedInputLibrary.BreakInputActionValue(currentValue, out double x, out _, out _, out var type);
        double value = NormalizeRange == 0 ? 0 : Math.Clamp(x / NormalizeRange, -1.0, 1.0);
        return UEnhancedInputLibrary.MakeInputActionValueOfType(value, value, value, type);
    }
}

[UClass]
public partial class UCropoutOffsetModifier : UInputModifier
{
    public UCropoutOffsetModifier()
    {
        Offset = 0.2;
    }

    [UProperty(PropertyFlags.EditAnywhere)]
    public partial double Offset { get; set; }

    protected override FInputActionValue ModifyRaw_Implementation(UEnhancedPlayerInput playerInput,
        FInputActionValue currentValue, float deltaTime)
    {
        UEnhancedInputLibrary.BreakInputActionValue(currentValue, out double x, out _, out _, out var type);
        double value = x + Offset;
        return UEnhancedInputLibrary.MakeInputActionValueOfType(value, value, value, type);
    }
}
