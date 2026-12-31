// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Days;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>What the server last said about sleeping until dawn (ADR-200).</summary>
/// <param name="Serial">Counts the news, so the same state said twice reads as new.</param>
/// <param name="State">Whether the night can be slept, why not, or how the sleep goes.</param>
public readonly record struct NightSleepView(uint Serial, NightSleepState State);
