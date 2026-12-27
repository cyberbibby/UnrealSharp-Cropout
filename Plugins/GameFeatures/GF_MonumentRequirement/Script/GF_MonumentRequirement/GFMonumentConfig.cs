using UnrealSharp.CoreUObject;
using UnrealSharp.Engine;

namespace GF_MonumentRequirement;

public sealed record FGFMonumentConfig(
    int RequiredWorkers = 30,
    float TargetBuildDurationSeconds = 12.0f,
    float ExtraConstructionBounds = 650.0f)
{
    public static readonly FGFMonumentConfig Default = new();

    public static FGFMonumentConfig CreateNormalized(
        int requiredWorkers,
        float targetBuildDurationSeconds,
        float extraConstructionBounds)
    {
        return new FGFMonumentConfig(
            Math.Max(1, requiredWorkers),
            Math.Max(0.5f, targetBuildDurationSeconds),
            Math.Max(0.0f, extraConstructionBounds));
    }
}

internal static class GFMonumentConfigRegistry
{
    private static readonly Dictionary<UWorld, FGFMonumentConfig> WorldConfigs = [];

    public static void Set(UWorld world, FGFMonumentConfig config)
    {
        PruneInvalidWorlds();
        if (world.IsValid())
        {
            WorldConfigs[world] = config;
        }
    }

    public static FGFMonumentConfig Get(UWorld? world)
    {
        PruneInvalidWorlds();
        if (world != null && world.IsValid() && WorldConfigs.TryGetValue(world, out FGFMonumentConfig? config))
        {
            return config;
        }

        return FGFMonumentConfig.Default;
    }

    public static void UpdateRequiredWorkers(UWorld world, int requiredWorkers)
    {
        if (!world.IsValid())
        {
            return;
        }

        FGFMonumentConfig current = Get(world);
        WorldConfigs[world] = current with { RequiredWorkers = Math.Max(1, requiredWorkers) };
    }

    public static void Remove(UWorld world)
    {
        WorldConfigs.Remove(world);
        PruneInvalidWorlds();
    }

    private static void PruneInvalidWorlds()
    {
        List<UWorld>? stale = null;
        foreach (UWorld world in WorldConfigs.Keys)
        {
            if (!world.IsValid())
            {
                stale ??= [];
                stale.Add(world);
            }
        }

        if (stale != null)
        {
            foreach (UWorld world in stale)
            {
                WorldConfigs.Remove(world);
            }
        }
    }
}
