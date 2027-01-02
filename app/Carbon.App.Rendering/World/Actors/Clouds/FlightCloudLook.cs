// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Sky;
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

    /// <summary>How long a cloud takes to flatten and burst when the flight ends.</summary>
    public const float PartSeconds = 0.5f;

    /// <summary>The first part of <see cref="PartSeconds"/>, in which it flattens under the feet.</summary>
    public const float FlattenSeconds = 0.12f;

    /// <summary>When the take-off's swell begins, how long one beat of it lasts, how fast it dies and how far it goes.</summary>
    public const float SwellAfterSeconds = 0.18f;

    public const float SwellSeconds = 0.4f;
    public const float SwellDecay = 4f;
    public const float SwellShare = 0.4f;

    /// <summary>The dip and rise of figure and cloud at take-off, and how far it goes.</summary>
    public const float DipSeconds = 0.4f;

    public const float DipHeight = 4f;

    /// <summary>The give of the knees at take-off and landing, in art pixels.</summary>
    public const float KneeSeconds = 0.3f;

    public const float TakeOffKneePixels = 2f;
    public const float LandingKneePixels = 3f;

    /// <summary>The ring of mist a take-off sends over the ground.</summary>
    public const float RingSeconds = 0.5f;

    public const float RingFrom = 8f;
    public const float RingTo = 36f;

    /// <summary>The wisps that spiral in as a cloud gathers.</summary>
    public const float SpiralSeconds = 0.35f;

    public const float SpiralRadius = 30f;
    public const float SpiralTurn = 7f;

    /// <summary>The puffs a landing bursts into, and how far they roll.</summary>
    public const int BurstPuffs = 6;

    public const float BurstFrom = 8f;
    public const float BurstTo = 34f;

    /// <summary>Below this share of its gathering a cloud is still drawn in scraps.</summary>
    public const float ScrapsBelow = 0.55f;

    /// <summary>A figure not drawn for this long, or that moved further than <see cref="LeapDistance"/>, starts anew.</summary>
    public const float StaleSeconds = 0.25f;

    public const float LeapDistance = 96f;

    /// <summary>How long the state of a figure that is no longer drawn is kept.</summary>
    public const float ForgetSeconds = 2f;

    /// <summary>The flight speed the stretch and the lean are full at, in world units a second.</summary>
    public const float FullStretchAt = 435f;

    /// <summary>The most a faster flight, as a sprint, draws the tail out past that.</summary>
    public const float MostStretch = 1.2f;

    /// <summary>How far a flyer leans into its way at <see cref="FullStretchAt"/>.</summary>
    public const float LeanRadians = 0.16f;

    /// <summary>The flutter of cape and tail in the wind of the flight.</summary>
    public const float FlutterRadians = 0.07f;

    public const float FlutterRadiansPerSecond = 13f;

    /// <summary>The spring the tail swings on: its pace and how much of an overshoot it keeps down.</summary>
    public const float SwingPace = 11f;

    public const float SwingDamping = 0.45f;

    /// <summary>How far the cloud tips into a turn, for each radian a second the tail swings, and the most.</summary>
    public const float BankPerTurn = 0.025f;

    public const float MostBank = 0.16f;

    /// <summary>The streams of the tail: where they start, the cells between their puffs, how far apart and how they curl.</summary>
    public const float StreamFrom = 7f;

    public const float StreamStep = 2.1f;
    public const int StreamPuffs = 7;
    public const float StreamSpread = 4f;
    public const float StreamWave = 1.6f;
    public const float StreamRadiansPerSecond = 9f;

    /// <summary>The curl at each end: its radius in cells and the seconds of one turn.</summary>
    public const float CurlRadius = 2.9f;

    public const float CurlSeconds = 4f;

    /// <summary>How far a puff rolls over its neighbours, in cells, and the seconds of one turn.</summary>
    public const float RollCells = 0.7f;

    public const float RollSeconds = 3.2f;

    /// <summary>How far, in cells for each cell of stretch, the puffs are drawn out in flight.</summary>
    public const float StretchShare = 1.4f;

    /// <summary>The puff a sharp turn or a stop throws on ahead: how long it lasts, how far it goes and what counts as sharp.</summary>
    public const float GustSeconds = 0.4f;

    public const float GustFrom = 20f;
    public const float GustTo = 40f;

    /// <summary>The cosine between the old way and the new under which a turn is sharp.</summary>
    public const float SharpTurn = 0.35f;

    /// <summary>The little of the moon a cloud keeps at night: a faint light under the feet.</summary>
    public const float MoonRadius = 34f;

    public const float MoonStrength = 0.45f;

    public static ColorRgba Moon { get; } = new(0x96, 0xAA, 0xE6);

    /// <summary>Where a wisp is left: behind the soles, to either side in turn and a little below.</summary>
    public const float WispBehind = 14f;

    public const float WispAside = 7f;
    public const float WispBelow = 2f;

    /// <summary>The least share of the shedding rate a slow flight keeps.</summary>
    public const float LeastShedShare = 0.5f;

    /// <summary>How many places apart figures are in their breath and in their bob, so that no two move as one.</summary>
    public const int BreathPhases = 11;

    public const int BobPhases = 7;

    /// <summary>The take-off's ring: its puffs, how flat it lies and how strong it starts.</summary>
    public const int RingPuffs = 22;

    public const float RingFlat = 0.4f;
    public const float RingStrength = 0.75f;

    /// <summary>The wisps that spiral in: how many, the dabs of each, the time between them, how flat and how low.</summary>
    public const int SpiralArms = 4;

    public const int SpiralDabs = 3;
    public const float SpiralLag = 0.07f;
    public const float SpiralFlat = 0.45f;
    public const float SpiralBelowFeet = 3f;

    /// <summary>The landing's burst: when it starts and how long it takes as shares, its turn, how flat, low and how high it hops.</summary>
    public const float BurstAfter = 0.5f;

    public const float BurstShare = 0.9f;
    public const float BurstTurn = 0.25f;
    public const float BurstFlat = 0.35f;
    public const float BurstBelowFeet = 2f;
    public const float BurstHop = 3f;

    /// <summary>The thrown puff: how far apart its three parts fan, how flat they fly and how low.</summary>
    public const float GustFan = 0.55f;

    public const float GustFlat = 0.5f;
    public const float GustBelowFeet = 3f;

    public const float BreathSeconds = 2.4f;
    public const float BreathCells = 0.8f;

    public const float BobRadiansPerSecond = 3f;
    public const float BobHeight = 1.5f;

    public const float WispEverySeconds = 0.07f;
    public const float WispSeconds = 0.4f;

    /// <summary>The slowest flight that leaves wisps behind.</summary>
    public const float WispsFrom = 60f;

    /// <summary>The radius on the ground of the shadow of the cloud, and the height its sun shadow stands for.</summary>
    public const float ShadowRadius = 18f;

    public const float ShadowHeight = 7f;

    private static readonly CloudShades s_day = ShadesOf(SkyPalette.Day, SkyPalette.Day, 0f);
    private static readonly CloudShades s_dusk = ShadesOf(SkyPalette.Day, SkyPalette.Twilight, 0.65f);

    // The light map darkens the night already, so only a part of the night sky's blue is taken.
    private static readonly CloudShades s_night = ShadesOf(SkyPalette.Day, SkyPalette.Night, 0.3f);
    private static readonly CloudShades s_rain = ShadesOf(SkyPalette.Day, SkyPalette.Rain, 0.6f);

    /// <summary>Gets the light the sky's clouds stand in at an hour.</summary>
    public static CloudLight LightOf(float hour, float night, float rain)
    {
        SkyPalette sky = SkyPalette.For(hour, night, rain);
        return sky == SkyPalette.Night ? CloudLight.Night
            : sky == SkyPalette.Twilight ? CloudLight.Dusk
            : sky == SkyPalette.Rain ? CloudLight.Rain
            : CloudLight.Day;
    }

    /// <summary>Gets the colours of a cloud in a light.</summary>
    public static CloudShades Shades(CloudLight light) => light switch
    {
        CloudLight.Dusk => s_dusk,
        CloudLight.Night => s_night,
        CloudLight.Rain => s_rain,
        CloudLight.Day or _ => s_day,
    };

    private static CloudShades ShadesOf(SkyPalette day, SkyPalette hour, float share)
    {
        ColorRgba lit = ColorRgba.MixAllChannels(day.CloudLit, hour.CloudLit, share);
        ColorRgba body = ColorRgba.MixAllChannels(day.CloudBody, hour.CloudBody, share);
        ColorRgba under = ColorRgba.MixAllChannels(day.CloudUnder, hour.CloudUnder, share);
        ColorRgba ink = new(15, 23, 42);
        return new CloudShades(
            ColorRgba.MixAllChannels(lit, new(255, 255, 255), 0.6f * (1f - share)),
            lit,
            body,
            ColorRgba.MixAllChannels(body, under, 0.65f),
            ColorRgba.MixAllChannels(under, ink, 0.14f),
            ColorRgba.MixAllChannels(under, ink, 0.45f));
    }
}
