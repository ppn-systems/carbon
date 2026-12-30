// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.World.Shots.Shapes;

namespace Carbon.Desktop.Rendering.World.Shots;

/// <summary>
/// The table of shots, a row a number (docs/art/combat-animation.md). A number without a row, as a mod may name, flies as
/// the hunting arrow of a hero or as the trapper's bolt.
/// </summary>
internal static class ShotTable
{
    private const ushort HeroFallback = 1;
    private const ushort MonsterFallback = 11;

    private static readonly ShotKind[] s_rows =
    [
        new(1, ShotForm.Arrow, Element.Plain, ShotSize.Normal, ShotArtwork.Arrow),
        new(2, ShotForm.Orb, Element.Arcane, ShotSize.Normal, ShotArtwork.Orb, ShotArtwork.OrbPulse),
        new(3, ShotForm.Arrow, Element.Storm, ShotSize.Normal, ShotArtwork.Arrow),
        new(4, ShotForm.Arrow, Element.Venom, ShotSize.Normal, ShotArtwork.Arrow),
        new(6, ShotForm.Orb, Element.Dark, ShotSize.Normal, ShotArtwork.Orb, ShotArtwork.OrbPulse),
        new(10, ShotForm.Arrow, Element.Plain, ShotSize.Normal, ShotArtwork.BoneArrow),
        new(11, ShotForm.Bolt, Element.Plain, ShotSize.Normal, ShotArtwork.Bolt),
        new(12, ShotForm.Venom, Element.Venom, ShotSize.Normal, ShotArtwork.Drop),
        new(13, ShotForm.Venom, Element.Plain, ShotSize.Normal, ShotArtwork.Thread),
        new(14, ShotForm.Orb, Element.Dark, ShotSize.Normal, ShotArtwork.Orb, ShotArtwork.OrbPulse),
        new(15, ShotForm.Orb, Element.Fire, ShotSize.Normal, ShotArtwork.Flames, ShotArtwork.FlamesFlicker),
        new(16, ShotForm.Orb, Element.Venom, ShotSize.Small, ShotArtwork.Pollen, ShotArtwork.PollenDrift),
        new(17, ShotForm.Shard, Element.Storm, ShotSize.Normal, ShotArtwork.Feather),
        new(18, ShotForm.Wave, Element.Earth, ShotSize.Normal, ShotArtwork.Curl, ShotArtwork.CurlSpray),
        new(19, ShotForm.Wave, Element.Water, ShotSize.Normal, ShotArtwork.Crest, ShotArtwork.CrestFoam),
        new(20, ShotForm.Orb, Element.Fire, ShotSize.Heavy, ShotArtwork.Fireball, ShotArtwork.FireballFlicker),
        new(21, ShotForm.Shard, Element.Frost, ShotSize.Heavy, ShotArtwork.Splinter),
        new(22, ShotForm.Bolt, Element.Earth, ShotSize.Heavy, ShotArtwork.Thorn),
        new(23, ShotForm.Shard, Element.Storm, ShotSize.Heavy, ShotArtwork.GreatFeather),
        new(24, ShotForm.Venom, Element.Venom, ShotSize.Heavy, ShotArtwork.GreatDrop),
    ];

    /// <summary>Gets every row, in the order of the numbers.</summary>
    public static ReadOnlySpan<ShotKind> Rows => s_rows;

    /// <summary>Gets whether <paramref name="number"/> has a row of its own.</summary>
    public static bool Has(ushort number) => Find(number) is not null;

    /// <summary>Gets what flies under <paramref name="number"/>.</summary>
    public static ShotKind Of(ushort number) =>
        Find(number) ?? Find(ShotSide.IsMonsters(number) ? MonsterFallback : HeroFallback)!;

    private static ShotKind? Find(ushort number)
    {
        foreach (ShotKind row in s_rows)
        {
            if (row.Number == number)
            {
                return row;
            }
        }

        return null;
    }
}
