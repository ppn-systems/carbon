// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio;

/// <summary>What is heard of the consumable in use.</summary>
public enum ConsumedSound : byte
{
    /// <summary>A scroll, a map, a treat or a horn: nothing is eaten or drunk.</summary>
    Silent = 0,

    /// <summary>A food of <c>food.json</c>.</summary>
    Meal = 1,

    /// <summary>A potion.</summary>
    Drink = 2,
}
