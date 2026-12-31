// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Entities;

namespace Carbon.Desktop.Networking.Player.Combat;

/// <summary>The own hero's part of a blow: the one taken and the kill made.</summary>
internal sealed class OwnBlows
{
    private readonly HeroVitals _local;
    private readonly LocalActionState _action;
    private readonly SessionFeedback _feedback;
    private readonly Action _killedByLocalPlayer;

    /// <summary>Initializes the hero's part.</summary>
    /// <param name="local">The local player's stats.</param>
    /// <param name="action">The player's pose, which flashes.</param>
    /// <param name="feedback">Where the word of the death goes.</param>
    /// <param name="killedByLocalPlayer">What follows a kill the hero made.</param>
    public OwnBlows(HeroVitals local, LocalActionState action, SessionFeedback feedback, Action killedByLocalPlayer)
    {
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _action = action ?? throw new ArgumentNullException(nameof(action));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _killedByLocalPlayer = killedByLocalPlayer ?? throw new ArgumentNullException(nameof(killedByLocalPlayer));
    }

    /// <summary>Takes a blow on the hero standing at <paramref name="at"/> and gets their full health; under the world lock.</summary>
    public float TakeLocked(CombatHitEvent pkt, Vector2 at)
    {
        _local.Health = pkt.RemainingHealth;
        if (pkt.Damage > 0f)
        {
            _action.HitFlashTimer = HurtWindow.Seconds;
            _action.VignetteTimer = IHeroPose.HitVignetteFadeSeconds;
        }

        if (pkt.IsKilled)
        {
            _feedback.Combat.Add(new CombatFeedbackEvent(
                at + new Vector2(0f, -20f),
                0f,
                IsCritical: true,
                IsHeal: false,
                Label: GameText.Get("hud.slain_short")));
        }

        return _local.MaxHealth;
    }

    /// <summary>The hero killed somebody; outside the world lock.</summary>
    public void Killed() => _killedByLocalPlayer();
}
