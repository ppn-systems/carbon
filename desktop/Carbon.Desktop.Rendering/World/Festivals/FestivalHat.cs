// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Rendering.World.Festivals;

/// <summary>Who wears a festival's hat and how much room it takes: the one size the painter and the plates read.</summary>
internal static class FestivalHat
{
    /// <summary>How far up a figure that stands still the brim sits.</summary>
    public const float BrimShare = 0.82f;

    // The height at which a hat is drawn one unit to the unit.
    private const float PlainHeight = 34f;

    /// <summary>Gets the season whose hat <paramref name="remote"/> wears; none for anyone else.</summary>
    public static SeasonKind WornBy(IWorldReadModel world, in RemoteEntityView remote)
    {
        SeasonKind season = world.Season.View.Season;
        return season != SeasonKind.None && remote.Kind == EntityKind.Monster &&
            remote.ArchetypeId == world.Season.Festivals.Get(season)?.CostumeMonster
                ? season
                : SeasonKind.None;
    }

    /// <summary>Gets the units the brim stands above the feet of a figure <paramref name="height"/> tall that stands still.</summary>
    public static float Brim(float height) => height * BrimShare;

    /// <summary>Gets how large the hat of a figure <paramref name="height"/> tall is drawn.</summary>
    public static float ScaleFor(float height) => Math.Max(1f, height / PlainHeight);

    /// <summary>Gets the units a season's hat stands above its brim, at a scale of one.</summary>
    public static float Rise(SeasonKind season) => season switch
    {
        SeasonKind.Christmas => 17f,
        SeasonKind.Halloween => 18f,
        SeasonKind.Tet => 13f,
        SeasonKind.HungKings => 9f,
        SeasonKind.MidAutumn => 13f,
        SeasonKind.None or _ => 0f,
    };

    /// <summary>Gets the units from the feet to the top of the hat on a figure <paramref name="height"/> tall.</summary>
    public static float Top(float height, SeasonKind season) =>
        season == SeasonKind.None ? height : MathF.Max(height, Brim(height) + (Rise(season) * ScaleFor(height)));
}
