// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A press while a contest runs on the line (ADR-208 D9): it drives the zone while held, and does nothing else.</summary>
internal sealed class FishFightPress(IFishingSession fishing) : IPressHandler
{
    public bool TryHandle(in WorldPress press) => fishing.Fight.IsRunning;
}
