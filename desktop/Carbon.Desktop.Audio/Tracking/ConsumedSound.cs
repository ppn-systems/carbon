// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>What is heard of the consumable in use.</summary>
public enum ConsumedSound : byte
{
    /// <summary>A scroll, a map, a treat or a war horn: nothing is eaten or drunk.</summary>
    Silent = 0,

    /// <summary>A food of <c>food.json</c>.</summary>
    Meal = 1,

    /// <summary>A potion.</summary>
    Drink = 2,

    /// <summary>The horn that calls a world boss, blown (ADR-201).</summary>
    Horn = 3,
}
