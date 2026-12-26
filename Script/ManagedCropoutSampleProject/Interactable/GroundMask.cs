using UnrealSharp.Core;
using UnrealSharp.Core.Interop;
using UnrealSharp.Core.Marshallers;
using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;
using UnrealSharp.Interop;
using static UnrealSharp.Interop.Bind_FProperty;

namespace ManagedCropoutSampleProject.Interactable;

internal static class GroundMask
{
    // UE 5.9 keeps a non-UPROPERTY GPU breadcrumb in FDrawToRenderTargetContext.
    // UnrealSharp's generated marshaller only preserves RenderTarget. Pass the entire
    // native context from Begin to End, using the engine's reflected sizes and offsets.
    private static readonly nint Library = NativeReflectionHelper.GetNativeField(typeof(RenderingLibrary), "UKismetRenderingLibrary");
    private static readonly nint Begin = Bind_UClass.CallGetNativeFunctionFromClassAndName(Library, "BeginDrawCanvasToRenderTarget");
    private static readonly nint End = Bind_UClass.CallGetNativeFunctionFromClassAndName(Library, "EndDrawCanvasToRenderTarget");
    private static readonly int BeginSize = Bind_UFunction.CallGetNativeFunctionParamsSize(Begin);
    private static readonly int EndSize = Bind_UFunction.CallGetNativeFunctionParamsSize(End);
    private static readonly int BeginWorld = CallGetPropertyOffsetFromName(Begin, "WorldContextObject");
    private static readonly int EndWorld = CallGetPropertyOffsetFromName(End, "WorldContextObject");
    private static readonly int Target = CallGetPropertyOffsetFromName(Begin, "TextureRenderTarget");
    private static readonly int Canvas = CallGetPropertyOffsetFromName(Begin, "Canvas");
    private static readonly int BeginContext = CallGetPropertyOffsetFromName(Begin, "Context");
    private static readonly int EndContext = CallGetPropertyOffsetFromName(End, "Context");

    public static unsafe void Draw(UTextureRenderTarget2D target, UMaterialInterface material, FVector2D center, double diameter)
    {
        byte* begin = stackalloc byte[BeginSize];
        byte* end = stackalloc byte[EndSize];
        Bind_UFunction.CallInitializeFunctionParams(Begin, (nint)begin);
        Bind_UFunction.CallInitializeFunctionParams(End, (nint)end);
        try
        {
            nint world = Bind_UCSManager.CallGetCurrentWorldContext();
            BlittableMarshaller<nint>.ToNative((nint)begin + BeginWorld, 0, world);
            BlittableMarshaller<nint>.ToNative((nint)end + EndWorld, 0, world);
            ObjectMarshaller<UTextureRenderTarget2D>.ToNative((nint)begin + Target, 0, target);
            Bind_UObject.CallInvokeNativeStaticFunction(Library, Begin, (nint)begin, 0);
            try
            {
                UCanvas canvas = ObjectMarshaller<UCanvas>.FromNative((nint)begin + Canvas, 0);
                if (canvas != null)
                {
                    FVector2D size = new(target.SizeX, target.SizeY);
                    FVector2D drawSize = size * diameter;
                    canvas.DrawMaterial(material, center * size - drawSize * 0.5, drawSize, default, FVector2D.One);
                }
            }
            finally
            {
                Buffer.MemoryCopy(begin + BeginContext, end + EndContext, EndSize - EndContext, FDrawToRenderTargetContext.NativeDataSize);
                Bind_UObject.CallInvokeNativeStaticFunction(Library, End, (nint)end, 0);
            }
        }
        finally
        {
            Bind_UFunction.CallDestroyFunctionParams(End, (nint)end);
            Bind_UFunction.CallDestroyFunctionParams(Begin, (nint)begin);
        }
    }
}
