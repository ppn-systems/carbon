// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns.Kinds;

namespace Carbon.App.Rendering.Atmospherics;

/// <summary>What <see cref="SkyLightRule"/> turns into light.</summary>
/// <param name="Kind">The kind of world: a dungeon has no sky.</param>
/// <param name="Hour">Hour of day, 0..24.</param>
/// <param name="Moon">The lunar phase.</param>
/// <param name="NightEvent">The special night event.</param>
/// <param name="NightEventPhase">Its lifecycle phase.</param>
/// <param name="Rain">How hard it rains, 0..1.</param>
/// <param name="Thunder">Whether a thunderstorm is overhead.</param>
/// <param name="Flash">The lightning flash as the player is shown it, 0..1.</param>
/// <param name="NightVision">Whether the local player sees in the dark.</param>
/// <param name="Arena">Whether the hero stands in an arena under the ground, which is less dark than a cave.</param>
/// <param name="Mine">The kind of mine around the hero, whose air has its own light.</param>
/// <param name="Region">The region of the underworld around the hero; none in any other place.</param>
internal readonly record struct SkyConditions(
    WorldKind Kind,
    float Hour,
    MoonPhase Moon,
    NightEventKind NightEvent,
    NightEventPhase NightEventPhase,
    float Rain,
    bool Thunder,
    float Flash,
    bool NightVision,
    bool Arena = false,
    MineKind Mine = MineKind.Stone,
    BiomeKind? Region = null);
