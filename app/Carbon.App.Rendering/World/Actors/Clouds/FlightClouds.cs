// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.App.Rendering.Common;
using Carbon.Simulation.ECS.Components;

namespace Carbon.App.Rendering.World.Actors.Clouds;

/// <summary>
/// Who flies and what their cloud does (ADR-078), kept for each figure while it is drawn. The own flight is told; the
/// flight of another is read from its replicated height, here and nowhere else.
/// </summary>
internal sealed class FlightClouds
{
    // How many reads of a resting height are counted, the slack on the settle time, how fast a flight has to be to point
    // its tail, how short a tail has no way of its own and the step of its spring.
    private const int MostHeld = 1000;
    private const float SettleSlack = 0.001f;
    private const float PointsFrom = 0.05f;
    private const float Pointless = 0.1f;
    private const float SpringStep = 1f / 120f;

    private readonly Dictionary<ulong, Track> _tracks = new(16);

    /// <summary>Gets the number of figures remembered.</summary>
    public int Count => _tracks.Count;

    /// <summary>Gets whether a replicated height is the one a flyer rests at. A jump only passes through it.</summary>
    public static bool HoldsFlightHeight(float height) =>
        MathF.Abs(height - CreativeColliders.FlightVisualHeight) <= FlightCloudLook.HeightTolerance;

    /// <summary>Gets how far a flyer and its cloud are lifted by their bob this frame.</summary>
    public static float Bob(ulong key, float animTime, bool reduceMotion) => reduceMotion
        ? 0f
        : MathF.Sin((animTime * FlightCloudLook.BobRadiansPerSecond) + (key % FlightCloudLook.BobPhases)) * FlightCloudLook.BobHeight;

    /// <summary>Gets where <paramref name="footing"/> is for a flyer: over the water, off any mount, boat or bed.</summary>
    public static ActorFooting Aloft(in ActorFooting footing) => footing with
    {
        Wade = default,
        Mount = null,
        Boat = null,
        Aboard = false,
        Rest = default,
        InBed = false,
        Radius = footing.BodyRadius,
    };

    /// <summary>Gets whether <paramref name="key"/> was last seen in flight.</summary>
    public bool IsAloft(ulong key) => _tracks.TryGetValue(key, out Track track) && track.Flying;

    /// <summary>Gets how far the cloud of <paramref name="key"/> has gathered.</summary>
    public float Presence(ulong key) => _tracks.TryGetValue(key, out Track track) ? track.Presence : 0f;

    /// <summary>
    /// Gets whether the pose of a jump is kept from <paramref name="key"/>: one who flies never tucks, and neither does
    /// one whose height has just come to rest where flight holds it.
    /// </summary>
    public bool KeepsFromJumping(ulong key) =>
        _tracks.TryGetValue(key, out Track track) && (track.Flying || track.Held >= 2);

    /// <summary>
    /// Reads whether another player flies from the height replicated for it. It does once the height has rested at
    /// flight's for <see cref="FlightCloudLook.SettleSeconds"/>, and stops as soon as it leaves.
    /// </summary>
    public bool ReadFlight(ulong key, float height, float animTime)
    {
        if (!HoldsFlightHeight(height))
        {
            ref Track known = ref CollectionsMarshal.GetValueRefOrNullRef(_tracks, key);
            if (!System.Runtime.CompilerServices.Unsafe.IsNullRef(ref known))
            {
                known.Held = 0;
                known.Flying = false;
            }

            return false;
        }

        ref Track track = ref CollectionsMarshal.GetValueRefOrAddDefault(_tracks, key, out bool existed);
        // One who flew before a gap and rests at the height after it has flown on: it keeps what it had.
        if (!existed || animTime < track.LastRead || (!track.Flying && animTime - track.LastRead > FlightCloudLook.StaleSeconds))
        {
            track = new Track { LastSeen = animTime };
        }

        if (track.Held == 0)
        {
            track.HeldSince = animTime;
        }

        if (animTime > track.HeldSince || track.Held == 0)
        {
            track.Held = Math.Min(track.Held + 1, MostHeld);
        }

        // A hair of slack, so that summed frame times do not put the moment off by a frame.
        track.Flying |= animTime - track.HeldSince >= FlightCloudLook.SettleSeconds - SettleSlack;
        track.LastRead = animTime;
        return track.Flying;
    }

    /// <summary>Gets how far the knees of <paramref name="key"/> give this frame, in art pixels: at take-off and landing.</summary>
    public float Knees(ulong key, float animTime, bool reduceMotion)
    {
        if (reduceMotion || !_tracks.TryGetValue(key, out Track track) || !track.Drawn)
        {
            return 0f;
        }

        float age = animTime - track.Since;
        return age is >= 0f and < FlightCloudLook.KneeSeconds
            ? (track.Flying ? FlightCloudLook.TakeOffKneePixels : FlightCloudLook.LandingKneePixels)
                * MathF.Sin(MathF.PI * age / FlightCloudLook.KneeSeconds)
            : 0f;
    }

    /// <summary>Gets where the cloud of <paramref name="key"/> is and how far it has gathered, for the light it keeps.</summary>
    public bool TryGlow(ulong key, out Vector2 at, out float presence)
    {
        bool shows = _tracks.TryGetValue(key, out Track track) && track.Drawn && track.Presence > 0f;
        (at, presence) = shows ? (track.Soles, track.Presence) : (Vector2.Zero, 0f);
        return shows;
    }

    /// <summary>
    /// Moves the cloud of <paramref name="key"/> on to this frame and gets what is drawn of it. Nothing is kept for one
    /// who does not fly and has no cloud left.
    /// </summary>
    /// <param name="key">The figure.</param>
    /// <param name="flying">Whether it flies.</param>
    /// <param name="soles">Where its soles stand.</param>
    /// <param name="velocity">World units a second.</param>
    /// <param name="animTime">The animation clock.</param>
    /// <param name="feel">The impact settings.</param>
    /// <param name="plain">Whether the Low preset draws less.</param>
    /// <param name="light">The light of the hour.</param>
    public CloudScene Step(
        ulong key, bool flying, Vector2 soles, Vector2 velocity, float animTime, ImpactFeelOptions feel, bool plain,
        CloudLight light = CloudLight.Day)
    {
        ref Track track = ref CollectionsMarshal.GetValueRefOrNullRef(_tracks, key);
        if (System.Runtime.CompilerServices.Unsafe.IsNullRef(ref track))
        {
            if (!flying)
            {
                return default;
            }

            track = ref CollectionsMarshal.GetValueRefOrAddDefault(_tracks, key, out _);
            track = new Track { LastSeen = animTime, Since = animTime, Flying = true };
        }

        float dt = animTime - track.LastSeen;
        bool leapt = track.Drawn && Vector2.DistanceSquared(soles, track.Soles) > FlightCloudLook.LeapDistance * FlightCloudLook.LeapDistance;
        if (dt < 0f || dt > FlightCloudLook.StaleSeconds || leapt)
        {
            if (dt >= 0f && flying && track.Stepped)
            {
                Settle(ref track, velocity, animTime);
            }
            else
            {
                track = new Track
                {
                    LastSeen = animTime,
                    LastRead = track.LastRead,
                    Held = track.Held,
                    HeldSince = track.HeldSince,
                    Since = animTime,
                    Flying = flying,
                };
            }

            dt = 0f;
        }

        // A remote flight is marked as it is read, before the cloud has seen it.
        if (flying != track.Stepped)
        {
            track.Since = animTime;
        }

        track.Stepped = flying;
        track.Flying = flying;
        track.LastSeen = animTime;
        track.Soles = soles;
        track.Drawn = true;
        track.Presence = flying
            ? MathF.Min(1f, track.Presence + (dt / FlightCloudLook.GatherSeconds))
            : MathF.Max(0f, track.Presence - (dt / FlightCloudLook.PartSeconds));

        float swing = Swing(ref track, velocity, dt);
        Gust(ref track, velocity, animTime, flying && !feel.ReduceMotion && !plain);
        bool still = feel.ReduceMotion;
        float age = animTime - track.Since;
        float speed = velocity.Length();
        if (!still && !plain && flying && speed >= FlightCloudLook.WispsFrom)
        {
            // Puffs break off the trailing end, now to one side and now to the other; a faster flight sheds more.
            float share = MathF.Min(speed / FlightCloudLook.FullStretchAt, FlightCloudLook.MostStretch);
            if (animTime - track.LastWisp >= FlightCloudLook.WispEverySeconds / MathF.Max(FlightCloudLook.LeastShedShare, share * share))
            {
                int turn = track.Turn++;
                Vector2 back = -velocity / speed;
                Vector2 across = new(-back.Y, back.X);
                Vector2 aside = across * (((turn % 3) - 1) * FlightCloudLook.WispAside);
                track.Wisps.Add(new Wisp(soles + (back * FlightCloudLook.WispBehind) + aside + new Vector2(0f, FlightCloudLook.WispBelow), animTime));
                track.LastWisp = animTime;
            }
        }

        float dip = still || !flying || age >= FlightCloudLook.DipSeconds
            ? 0f
            : FlightCloudLook.DipHeight * MathF.Sin(MathF.Tau * age / FlightCloudLook.DipSeconds) * (1f - (age / FlightCloudLook.DipSeconds));
        CloudScene scene = new(key, soles + new Vector2(0f, dip), track.Presence, flying)
        {
            Stretch = still ? Vector2.Zero : -new Vector2(MathF.Cos(track.Angle), MathF.Sin(track.Angle)) * track.Reach,
            Bank = still ? 0f : Math.Clamp(swing * FlightCloudLook.BankPerTurn, -FlightCloudLook.MostBank, FlightCloudLook.MostBank),
            Breath = still ? 0f : animTime + (key % FlightCloudLook.BreathPhases),
            Age = age,
            GustAge = track.Gusted ? animTime - track.GustAt : -1f,
            GustWay = track.GustWay,
            Dip = dip,
            Still = still,
            Plain = plain,
            Light = light,
            Wisps = still || plain ? default : track.Wisps,
            Time = animTime,
        };

        if (track.Presence <= 0f && !flying && track.Held == 0)
        {
            _ = _tracks.Remove(key);
        }

        return scene;
    }

    /// <summary>Drops the cloud of <paramref name="key"/> at once: it died, mounted, went aboard or only looks on.</summary>
    public void Forget(ulong key) => _ = _tracks.Remove(key);

    /// <summary>Drops the figures that are no longer drawn.</summary>
    public void Prune(float animTime)
    {
        foreach (KeyValuePair<ulong, Track> entry in _tracks)
        {
            float last = MathF.Max(entry.Value.LastSeen, entry.Value.LastRead);
            if (animTime - last > FlightCloudLook.ForgetSeconds || animTime < last)
            {
                _ = _tracks.Remove(entry.Key);
            }
        }
    }

    // Swings the tail after the way flown, as on a spring: it comes round a turn and runs on past a stop. Returns how fast
    // it turns.
    private static float Swing(ref Track track, Vector2 velocity, float dt)
    {
        float target = MathF.Min(velocity.Length() / FlightCloudLook.FullStretchAt, FlightCloudLook.MostStretch);
        bool moving = target > PointsFrom;
        float toward = moving ? MathF.Atan2(velocity.Y, velocity.X) : track.Angle;
        if (MathF.Abs(track.Reach) < Pointless && moving)
        {
            track.Angle = toward;
            track.Turning = 0f;
        }

        for (float left = dt; left > 0f; left -= SpringStep)
        {
            float h = MathF.Min(left, SpringStep);
            float pull = FlightCloudLook.SwingPace * FlightCloudLook.SwingPace;
            float drag = 2f * FlightCloudLook.SwingDamping * FlightCloudLook.SwingPace;
            track.Turning += ((pull * MathF.IEEERemainder(toward - track.Angle, MathF.Tau)) - (drag * track.Turning)) * h;
            track.Angle += track.Turning * h;
            track.Reaching += ((pull * (target - track.Reach)) - (drag * track.Reaching)) * h;
            track.Reach += track.Reaching * h;
        }

        return track.Turning;
    }

    // After a gap or a leap in a flight the cloud is there already: no second take-off, the tail at rest along the way,
    // and nothing left over from before.
    private static void Settle(ref Track track, Vector2 velocity, float animTime)
    {
        float reach = MathF.Min(velocity.Length() / FlightCloudLook.FullStretchAt, FlightCloudLook.MostStretch);
        if (reach > PointsFrom)
        {
            track.Angle = MathF.Atan2(velocity.Y, velocity.X);
        }

        track.Reach = reach;
        track.Reaching = 0f;
        track.Turning = 0f;
        track.Presence = 1f;
        track.Since = animTime - FlightCloudLook.ForgetSeconds;
        track.LastWisp = animTime;
        track.Wisps = default;
        track.Gusted = false;
        track.Going = velocity;
    }

    // A sharp turn or a stop: the cloud's momentum throws a puff on the way it was going.
    private static void Gust(ref Track track, Vector2 velocity, float animTime, bool lively)
    {
        float speed = velocity.Length();
        float before = track.Going.Length();
        if (lively && before >= FlightCloudLook.WispsFrom && (!track.Gusted || animTime - track.GustAt >= FlightCloudLook.GustSeconds))
        {
            bool stopped = speed < FlightCloudLook.WispsFrom;
            if (stopped || Vector2.Dot(velocity / speed, track.Going / before) < FlightCloudLook.SharpTurn)
            {
                track.Gusted = true;
                track.GustAt = animTime;
                track.GustWay = track.Going / before;
            }
        }

        track.Going = velocity;
    }

    private struct Track
    {
        public bool Flying;
        public bool Drawn;
        public bool Stepped;
        public bool Gusted;
        public float GustAt;
        public Vector2 GustWay;
        public Vector2 Going;
        public int Held;
        public int Turn;
        public float HeldSince;
        public float LastRead;
        public float LastSeen;
        public float LastWisp;
        public float Presence;
        public float Since;
        public float Angle;
        public float Turning;
        public float Reach;
        public float Reaching;
        public Vector2 Soles;
        public WispTrail Wisps;
    }
}
