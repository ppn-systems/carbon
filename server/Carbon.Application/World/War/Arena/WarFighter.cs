// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.Statuses;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Arena;

/// <summary>
/// A player on the guild war battlefield. <paramref name="home"/> is the record taken before they left for it: the only
/// values ever saved while they are here, and the place they go back to (ADR-097 D5).
/// </summary>
internal sealed class WarFighter(GuildWarMatch match, int side, PlayerState state, CharacterRecord home) : BoutFighter(state)
{
    /// <summary>Gets the war.</summary>
    public GuildWarMatch Match { get; } = match;

    /// <summary>Gets the side.</summary>
    public int Side { get; } = side;

    /// <summary>Gets who and where the player was before the war.</summary>
    public CharacterRecord Home { get; } = home;

    /// <summary>Gets or sets the tick a downed fighter stands up; 0 while standing.</summary>
    public ulong DownUntilTick { get; set; }

    /// <summary>Gets or sets whether the fighter is on the way out.</summary>
    public bool Leaving { get; set; }

    /// <summary>Gets or sets the tick the way home was last asked for; 0 if never.</summary>
    public ulong ReturnAskedTick { get; set; }

    /// <inheritdoc/>
    public override bool IsFighting => this.Match.War.Phase == GuildWarPhase.Fighting && this.DownUntilTick == 0UL && !this.Leaving;

    /// <inheritdoc/>
    public override bool HoldsBag => true;

    public override bool IsImmobile => !this.IsFighting;

    // The high bit keeps war bouts apart from duel ids, which tie projectiles the same way.
    /// <inheritdoc/>
    public override uint BoutId => this.Match.War.Id | 0x8000_0000U;

    /// <inheritdoc/>
    public override int OpponentCount => this.Match.Sides[1 - this.Side].Count;

    /// <inheritdoc/>
    public override PlayerState OpponentAt(int index) => this.Match.Sides[1 - this.Side].Fighters[index]!.State;

    /// <inheritdoc/>
    public override CharacterRecord ApplyHeld(CharacterRecord record, StatusSaveCodec savedStatuses) => record with
    {
        WorldId = this.Home.WorldId,
        PositionX = this.Home.PositionX,
        PositionY = this.Home.PositionY,
        ReturnWorldId = this.Home.ReturnWorldId,
        ReturnPositionX = this.Home.ReturnPositionX,
        ReturnPositionY = this.Home.ReturnPositionY,
        HasReturnPosition = this.Home.HasReturnPosition,
        CurrentHealth = this.Home.CurrentHealth,
        CurrentMana = this.Home.CurrentMana,
        CurrentStamina = this.Home.CurrentStamina,
        NeedsFood = this.Home.NeedsFood,
        NeedsMalnutrition = this.Home.NeedsMalnutrition,
        NeedsRest = this.Home.NeedsRest,
        StatusEffects = this.Home.StatusEffects,
    };
}
