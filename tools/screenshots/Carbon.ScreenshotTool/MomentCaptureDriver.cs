// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.S2C;
using Carbon.Progression.Config;

namespace Carbon.ScreenshotTool;

/// <summary>
/// <c>CARBON_UI_PREVIEW=death|breakthrough</c>: starts a moment on a known frame and takes the shot
/// <c>CARBON_PREVIEW_AGE</c> seconds into it (frames are 1/15 s under <c>CARBON_CAPTURE_FRAMES</c>). A death is only shown;
/// a breakthrough is a stats push of the next realm's Power, which the server is told nothing of.
/// </summary>
/// <param name="session">The client session.</param>
/// <param name="preview">The preview name; any other than the two leaves this idle.</param>
/// <param name="age">Seconds into the moment at the shot, as text; empty for the settled moment.</param>
internal sealed class MomentCaptureDriver(IWorldSession session, string? preview, string? age)
{
    public const string Death = "death";
    public const string Breakthrough = "breakthrough";

    private const int StartFrame = 40;
    private const float SettledAge = 2f;

    private readonly int _shotFrame = StartFrame + (int)MathF.Round(
        (float.TryParse(age, CultureInfo.InvariantCulture, out float seconds) ? seconds : SettledAge) * 15f);

    private bool _started;

    private bool IsActive => preview is Death or Breakthrough;

    /// <summary>Gets whether the shot must still wait for the moment to be old enough.</summary>
    public bool IsCaptureWaiting(int frame) => this.IsActive && frame < _shotFrame;

    /// <summary>Gets what the preview failed to show, or <see langword="null"/>.</summary>
    public string? Failure => this.IsActive && !_started ? $"the '{preview}' moment never started" : null;

    /// <summary>Starts the moment on its frame, before the frame updates.</summary>
    public void Update(HudOverlayRenderer hud, int frame)
    {
        if (frame < StartFrame || !this.IsActive)
        {
            return;
        }

        if (preview == Death)
        {
            // ADR-031 death screen review: a sample slime kill with its dropped gold (visual only, nothing is sent).
            hud.State.DeathPreview = new DeathView(DeathCause.Monster, 0, "monster.wild_slime.name", GoldDropped: 120,
                Loot: new LootCountdown(TimeProvider.System, TimeProvider.System.GetTimestamp(), 300), ReviveDiamonds: 1);
            _started = true;
        }
        else if (!_started && session is MultiplayerSession client && client.Progression.Current?.PowerRealms is PowerRealmConfig realms)
        {
            if (realms.ProgressOf(client.LocalPlayerPower).Next is { } next)
            {
                using PlayerStatsSync stats = new()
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
                client.Feature<LocalStatsSession>().OnPlayerStatsSync(stats);
                _started = true;
            }
        }
    }
}
