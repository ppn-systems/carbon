// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Sky;
using Carbon.App.Rendering.World.Sky.Clouds;
using Carbon.Graphics.Batching.Common;
using Carbon.Simulation.ECS.Components;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>
/// Every length, time and colour of the cloud a flyer rides (docs/art/look.md, "The cloud of a flyer"). Lengths called
/// cells are of <see cref="CellSize"/>; times are seconds.
/// </summary>
internal static class FlightCloudLook
{
    /// <summary>
    /// The cell the cloud is shaped in, in world units: about one art pixel at 900p. A finer preset draws the same
    /// shape with more of its own pixels.
    /// </summary>
    public const float CellSize = 1.3f;

    /// <summary>How close to <see cref="CreativeColliders.FlightVisualHeight"/> a replicated height counts as flight.</summary>
    public const float HeightTolerance = 0.05f;

    /// <summary>How long a replicated height must rest there before it is read as flight: longer than a jump stays anywhere.</summary>
    public const float SettleSeconds = 0.1f;

    public const float GatherSeconds = 0.35f;
    public const float PartSeconds = 0.3f;

    /// <summary>Below this share of its gathering a cloud is still drawn in scraps.</summary>
    public const float ScrapsBelow = 0.75f;

    /// <summary>A figure not drawn for this long, or that moved further than <see cref="LeapDistance"/>, starts anew.</summary>
    public const float StaleSeconds = 0.25f;

    public const float LeapDistance = 96f;

    /// <summary>How long the state of a figure that is no longer drawn is kept.</summary>
    public const float ForgetSeconds = 2f;

    /// <summary>The flight speed the stretch and the lean are full at, in world units a second.</summary>
    public const float FullStretchAt = 435f;

    /// <summary>How far a flyer leans into its way at <see cref="FullStretchAt"/>.</summary>
    public const float LeanRadians = 0.16f;

    /// <summary>How quickly the cloud takes up a change of speed or way, as a rate a second: the lag of a turn.</summary>
    public const float Answer = 7f;

    /// <summary>Cells a trailing side is drawn out at <see cref="FullStretchAt"/>.</summary>
    public const float StretchCells = 4.5f;

    public const float StretchRows = 1f;

    /// <summary>The most cells the body of the cloud lies behind the figure on a turn.</summary>
    public const float LagCells = 2f;

    public const float BreathSeconds = 3.2f;
    public const float BreathCells = 0.35f;

    public const float BobRadiansPerSecond = 3f;
    public const float BobHeight = 1.5f;

    public const float WispEverySeconds = 0.07f;
    public const float WispSeconds = 0.32f;

    /// <summary>The slowest flight that leaves wisps behind.</summary>
    public const float WispsFrom = 60f;

    /// <summary>The radius on the ground of the shadow of the cloud, and the height its sun shadow stands for.</summary>
    public const float ShadowRadius = 18f;

    public const float ShadowHeight = 7f;

    /// <summary>The three values of the clouds of a day's sky; the light map darkens them with the rest of the world.</summary>
    public static CloudTones Tones { get; } = new(SkyPalette.Day.CloudLit, SkyPalette.Day.CloudBody, SkyPalette.Day.CloudUnder);

    /// <summary>The line around the cloud, which tells it from snow: its underside taken towards the outline of figures.</summary>
    public static ColorRgba Rim { get; } = ColorRgba.MixAllChannels(SkyPalette.Day.CloudUnder, new ColorRgba(15, 23, 42), 0.38f);
}
