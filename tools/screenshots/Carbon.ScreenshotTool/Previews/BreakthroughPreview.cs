// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Config;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>breakthrough</c>: a stats push of the next realm's Power, which the server is told nothing of.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class BreakthroughPreview(PreviewSeed seed) : MomentPreview(seed)
{
    private readonly PreviewSeed _seed = seed;

    protected override bool TryStart()
    {
        if (_seed.Session is not MultiplayerSession client || client.Progression.Current?.PowerRealms is not PowerRealmConfig realms ||
            realms.ProgressOf(client.LocalPlayerPower).Next is not { } next)
        {
            return false;
        }

        using PlayerStatsChangedEvent stats = new()
        {
            Power = next.MinPower,
            CurrentHealth = 100f,
            MaxHealth = 100f,
            CurrentMana = 80f,
            MaxMana = 80f,
            CurrentStamina = 100f,
            MaxStamina = 100f,
            Defense = 2f,
        };
        client.Feature<LocalStatsSession>().OnPlayerStatsChangedEvent(stats);
        return true;
    }
}
