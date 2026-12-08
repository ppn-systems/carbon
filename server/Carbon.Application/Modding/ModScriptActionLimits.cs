// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.Modding;

/// <summary>
/// Server-side safety caps applied to declarative mod script actions before queueing onto the world tick loop
/// (ADR-069).
/// </summary>
internal static class ModScriptActionLimits
{
    public const int MinItemCount = 1;
    public const int MaxItemCount = 9999;

    public const float DefaultEffectDurationSeconds = 10f;
    public const float MinEffectDurationSeconds = 0.5f;
    public const float MaxEffectDurationSeconds = 3600f;

    public const int DefaultEffectLevel = 1;
    public const int MinEffectLevel = 1;
    public const int MaxEffectLevel = 10;

    public const int MinSummonCount = 1;
    public const int MaxSummonCount = 20;
}
