// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Creatures;

/// <summary>The gait of each monster, by the family <see cref="CreatureFamilies"/> puts it in.</summary>
internal static class CreatureGaits
{
    /// <summary>Gets the gait, or <see langword="null"/> for an archetype the game does not ship (a mod's monster).</summary>
    public static Gait? Of(ushort archetypeId, bool boss) => CreatureFamilies.Of(archetypeId) is not { } family ? null : family switch
    {
        CreatureFamily.Flying => Gait.Wings,
        CreatureFamily.Stone => Gait.Heavy,
        // A slime slides, a boss or not.
        CreatureFamily.Slime => Gait.None,
        CreatureFamily.Beast or CreatureFamily.Undead or CreatureFamily.Humanoid => boss ? Gait.Heavy : Gait.Feet,
        CreatureFamily.Insect or CreatureFamily.Caster or _ => boss ? Gait.Heavy : Gait.None,
    };
}
