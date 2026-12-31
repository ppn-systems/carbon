// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Windows.Stations;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads what a window or the party answered, so that an answer is heard once.</summary>
internal sealed class ResultsLook
{
    private readonly WindowNumbering _windows = new();

    /// <summary>The results as they stand, with the window on top.</summary>
    public WindowResults Of(HudWindow? window, IPartySession parties, IForgeSession forge, IRepairSession repair) => new(
        window is not null,
        window is TradeWindow,
        _windows.Look(window),
        parties.PingSerial,
        forge.EnchantResultSerial,
        forge.LastEnchantResult.Succeeded,
        repair.ResultSerial,
        repair.LastResult.IsOk);
}
