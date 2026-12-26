// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// What a gauge of Power says: the whole Power and, below the last realm, how much is missing to the next one. The sheet's
/// gauge and the hero's plate say the same.
/// </summary>
internal sealed class PowerWayTip
{
    private readonly CachedLabel<(ulong Power, ProgressionConfig Config, int Version)> _text = new();

    /// <summary>Gets the tip; empty until the realms are synced.</summary>
    public string Text(ulong power, ProgressionConfig? config) =>
        config is null ? string.Empty : _text.Get((power, config, GameText.Current.Version), static k => Write(k.Power, k.Config));

    private static string Write(ulong power, ProgressionConfig config)
    {
        string whole = GameText.Format("character.power_exact", new TextArg("power", power));
        return config.PowerRealms.ProgressOf(power).Next is not { } next
            ? whole
            : whole + "\n" + GameText.Format(
                "character.power_missing",
                new TextArg("sm", next.MinPower - power),
                new TextArg("realm", GameText.PowerRealmName(next.Code)));
    }
}
