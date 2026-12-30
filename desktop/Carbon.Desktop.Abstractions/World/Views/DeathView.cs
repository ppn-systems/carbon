// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Death;

namespace Carbon.Desktop.Abstractions.World.Views;

/// <summary>
/// The local player's death as reported by the server's <c>PlayerDiedEvent</c> push (ADR-031, ADR-122). Ids only: the death
/// screen localizes the cause and the killer's name.
/// </summary>
/// <param name="Cause">What killed the player.</param>
/// <param name="KillerArchetypeId">The killing monster's archetype id (0 when not a monster).</param>
/// <param name="KillerNameKey">Localization key of the killing monster's name (<c>monster.&lt;id&gt;.name</c>), or <see langword="null"/>.</param>
/// <param name="GoldDropped">Gold left on the ground; 0 when nothing dropped.</param>
/// <param name="Loot">How long that gold lasts, or <see langword="null"/> when nothing dropped.</param>
/// <param name="ReviveDiamonds">Diamonds a revival on the spot costs; 0 when it is free.</param>
/// <param name="EndedOnDay">The day the character's one life ended on (ADR-202); 0 when it can rise again.</param>
public readonly record struct DeathView(
    DeathCause Cause, ushort KillerArchetypeId, string? KillerNameKey = null, long GoldDropped = 0L, LootCountdown? Loot = null, int ReviveDiamonds = 0,
    int EndedOnDay = 0)
{
    /// <summary>Gets whether a purse of <paramref name="diamonds"/> pays for the revival on the spot.</summary>
    public bool AffordsRevival(long diamonds) => diamonds >= this.ReviveDiamonds;

    /// <summary>Gets whether this death ended the character's one life: there is no way back, only looking on.</summary>
    public bool IsFinal => this.EndedOnDay > 0;
}
