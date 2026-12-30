// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Progression.Config;

namespace Carbon.Desktop.Hud.Character;

/// <summary>
/// What is said about the way to the next realm: the tip of a gauge of Power gives the whole Power and how much is missing,
/// the sheet writes the missing part under its gauge. Below the last realm only.
/// </summary>
internal sealed class PowerWayTip
{
    private readonly CachedLabel<(ulong Power, ProgressionConfig Config, int Version)> _text = new();

    private readonly CachedLabel<(ulong Power, ProgressionConfig Config, int Version)> _missing = new();

    /// <summary>Gets how much is missing to the next realm; empty in the last one and until the realms are synced.</summary>
    public string Missing(ulong power, ProgressionConfig? config) =>
        config is null ? string.Empty : _missing.Get((power, config, GameText.Current.Version), static k => Short(k.Power, k.Config));

    /// <summary>Gets the tip; empty until the realms are synced.</summary>
    public string Text(ulong power, ProgressionConfig? config) =>
        config is null ? string.Empty : _text.Get((power, config, GameText.Current.Version), static k => Write(k.Power, k.Config));

    private static string Write(ulong power, ProgressionConfig config)
    {
        string whole = GameText.Format("character.power_exact", new TextArg("power", power));
        string missing = Short(power, config);
        return missing.Length == 0 ? whole : whole + "\n" + missing;
    }

    private static string Short(ulong power, ProgressionConfig config) =>
        config.PowerRealms.ProgressOf(power).Next is not { } next
            ? string.Empty
            : GameText.Format(
                "character.power_missing",
                new TextArg("sm", next.MinPower - power),
                new TextArg("realm", GameText.PowerRealmName(next.Code)));
}
