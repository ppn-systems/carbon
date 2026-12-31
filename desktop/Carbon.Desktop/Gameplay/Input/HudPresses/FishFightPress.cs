// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A press while a contest runs on the line (ADR-208 D9): it drives the zone while held, and does nothing else.</summary>
internal sealed class FishFightPress(IWorldSession session) : IPressHandler
{
    public bool TryHandle(in WorldPress press) => session.Fishing.Fight.IsRunning;
}
