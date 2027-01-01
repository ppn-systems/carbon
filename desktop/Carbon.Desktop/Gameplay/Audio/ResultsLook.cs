// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Economy;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Audio.Tracking;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Windows.Stations;

namespace Carbon.Desktop.Gameplay.Audio;

/// <summary>Reads what a window or the party answered, so that an answer is heard once.</summary>
internal sealed class ResultsLook(IPartySession parties, IForgeSession forge, IRepairSession repair)
{
    private readonly WindowNumbering _windows = new();

    /// <summary>The results as they stand, with the window on top.</summary>
    public WindowResults Of(HudWindow? window) => new(
        window is not null,
        window is TradeWindow,
        _windows.Look(window),
        parties.PingSerial,
        forge.EnchantResultSerial,
        forge.LastEnchantResult.Succeeded,
        repair.ResultSerial,
        repair.LastResult.IsOk);
}
