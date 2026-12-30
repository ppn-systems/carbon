// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Identity.Characters.S2C;
using Carbon.Desktop.Networking.Core.Companions;
using Carbon.Desktop.Networking.Core.Entities;
using Carbon.Desktop.Networking.Player.Combat;

namespace Carbon.Desktop.Networking.Player;

/// <summary>
/// The parts of the local character, and which of them each packet is for. A reader of one part is given that part.
/// </summary>
/// <param name="gate">The world lock.</param>
internal sealed class LocalPlayerState(Lock gate)
{
    public HeroVitals Vitals { get; } = new();

    public HeroPurse Purse { get; } = new();

    public HeroNeeds Needs { get; } = new();

    /// <summary>Gets how the own hero rests (ADR-206).</summary>
    public RestPosture Rest { get; } = new();

    public SkillWaits Waits { get; } = new(gate);

    public HeroGrowth Growth { get; } = new();

    /// <summary>Forgets the whole character, as on signing out.</summary>
    public void Reset()
    {
        this.Vitals.Reset();
        this.Purse.Empty();
        this.Needs.Reset();
        this.Rest.Forget();
        this.Growth.Reset();
        this.Waits.Forget();
    }

    /// <summary>Hands out the answer to an entry.</summary>
    public void ApplyEnterWorld(SelectCharacterReply enter)
    {
        ArgumentNullException.ThrowIfNull(enter);
        this.Vitals.Take(enter);
        this.Growth.Take(enter);
    }

    /// <summary>Hands out the hero's own spawn.</summary>
    public void ApplyLocalSpawn(EntityEnteredViewEvent spawn)
    {
        ArgumentNullException.ThrowIfNull(spawn);
        this.Vitals.Take(spawn);
        this.Growth.Take(spawn);
    }

    /// <summary>Hands out the hero's numbers and returns the power gained since the numbers before.</summary>
    public ulong ApplyStatsSync(PlayerStatsChangedEvent stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ulong gained = this.Vitals.Take(stats, this.Waits.InGrace);
        this.Needs.Take(stats);
        this.Growth.Take(stats);
        this.Waits.Take(stats);
        return gained;
    }
}
