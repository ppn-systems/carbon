// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.BalanceSim;

/// <summary>Progression and combat snapshot at one of the 12 Dark Fantasy Power Realms (ADR-080).</summary>
/// <param name="Tier">Realm tier 1..12.</param>
/// <param name="Code">Realm identifier code (<c>forsaken_stray</c> .. <c>abyssal_elder_god</c>).</param>
/// <param name="MinPower">Minimum combat Power (SM) required for the realm.</param>
/// <param name="EquivalentStage">Equivalent monster stage at <paramref name="MinPower"/>.</param>
/// <param name="MaxCoreSteps">Per-attribute core step cap unlocked by the realm (0 = unlimited).</param>
/// <param name="MaxSpecialSteps">Per-attribute special step cap unlocked by the realm.</param>
/// <param name="HoursAtReach">Cumulative play hours to reach the realm.</param>
/// <param name="IsSimulated">True when reached inside the kill-by-kill run; false when integrated across endgame stages.</param>
/// <param name="CoreSteps">Total steps allocated across the 6 core attributes.</param>
/// <param name="SpecialSteps">Total steps allocated across the 3 capped special attributes.</param>
/// <param name="SkillRank">Highest timed skill rank unlocked at this realm (0..7).</param>
/// <param name="MaxHealth">Character max health at breakthrough.</param>
/// <param name="RawDps">Character DPS against 0 armor at breakthrough.</param>
/// <param name="NormalTimeToKill">Mean TTK (s) against same-stage normal monsters.</param>
/// <param name="NormalTimeToDie">Mean TTD (s) against same-stage normal monsters.</param>
internal sealed record PowerRealmRow(
    int Tier,
    string Code,
    ulong MinPower,
    int EquivalentStage,
    uint MaxCoreSteps,
    uint MaxSpecialSteps,
    double HoursAtReach,
    bool IsSimulated,
    uint CoreSteps,
    uint SpecialSteps,
    int SkillRank,
    double MaxHealth,
    double RawDps,
    double NormalTimeToKill,
    double NormalTimeToDie);
