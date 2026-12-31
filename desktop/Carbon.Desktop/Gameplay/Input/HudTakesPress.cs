// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>A press on the HUD that nothing there uses ends there.</summary>
internal sealed class HudTakesPress(PointerOverHud pointer) : IPressHandler
{
    public bool TryHandle(in WorldPress press) => pointer.IsOver(in press);
}
