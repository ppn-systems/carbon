// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Animation.Directions;

namespace Carbon.Desktop.Rendering.World.Actors.Mounts;

/// <summary>
/// The changes under way: at most <see cref="Capacity"/>, begun only for a rider who was already on screen. It answers
/// when and how strong; it draws nothing.
/// </summary>
internal sealed class MountChange
{
    /// <summary>Changes that can play at once.</summary>
    public const int Capacity = 8;

    internal const float MountSeconds = 0.22f;
    internal const float DismountSeconds = 0.18f;
    internal const float FlightSeconds = 0.3f;
    internal const float DownSeconds = 0.2f;
    internal const float RearSeconds = 0.25f;
    internal const float FleeSeconds = 0.4f;
    internal const float ReducedSeconds = 0.15f;
    private const float FadeInShare = 0.55f;
    private const float RiseFrom = 0.75f;
    private const float HopHeight = 9f;
    private const float ArcHeight = 15f;
    private const float DipDepth = 3f;
    private const float FleeDistance = 60f;
    private const float DustSeconds = 0.25f;

    // Getting off raises its dust as the feet touch down; the change lasts until that dust has settled.
    private const float DismountDustAt = DismountSeconds * 0.7f;

    private struct Entry
    {
        public bool Used;
        public ulong Key;
        public MountChangeKind Kind;
        public CompiledRideArt Mount;
        public Vector2 Foot;
        public Direction8 Facing;
        public float Start;
        public bool Stood;
    }

    private readonly Entry[] _entries = new Entry[Capacity];

    /// <summary>Gets how many changes are held.</summary>
    internal int Count
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _entries.Length; i++)
            {
                count += _entries[i].Used ? 1 : 0;
            }

            return count;
        }
    }

    /// <summary>Begins a change for <paramref name="rider"/>; the oldest one gives way when the table is full.</summary>
    public void Begin(ulong rider, MountChangeKind kind, CompiledRideArt mount, Vector2 foot, Direction8 facing, float now)
    {
        ArgumentNullException.ThrowIfNull(mount);
        int slot = this.SlotFor(rider);
        _entries[slot] = new Entry { Used = true, Key = rider, Kind = kind, Mount = mount, Foot = foot, Facing = facing, Start = now };
    }

    // The rider's own slot, else a free one, else the oldest change's.
    private int SlotFor(ulong rider)
    {
        int free = -1;
        int oldest = 0;
        for (int i = 0; i < _entries.Length; i++)
        {
            if (!_entries[i].Used)
            {
                free = free < 0 ? i : free;
            }
            else if (_entries[i].Key == rider)
            {
                return i;
            }
            else if (_entries[i].Start < _entries[oldest].Start)
            {
                oldest = i;
            }
        }

        return free >= 0 ? free : oldest;
    }

    /// <summary>Gets the change of <paramref name="rider"/>, or <see langword="false"/> when none plays.</summary>
    /// <param name="rider">The rider.</param>
    /// <param name="now">Render clock in seconds.</param>
    /// <param name="acted">Whether the rider steps or acts, which gets a thrown rider up at once.</param>
    /// <param name="reduceMotion">Only fade.</param>
    /// <param name="sample">The moment.</param>
    public bool TrySample(ulong rider, float now, bool acted, bool reduceMotion, out MountChangeSample sample)
    {
        for (int i = 0; i < _entries.Length; i++)
        {
            ref Entry entry = ref _entries[i];
            if (!entry.Used || entry.Key != rider)
            {
                continue;
            }

            float age = MathF.Max(0f, now - entry.Start);
            float length = reduceMotion
                ? ReducedSeconds
                : entry.Kind switch
                {
                    MountChangeKind.Mount => DustSeconds,
                    MountChangeKind.Dismount => DismountDustAt + DustSeconds,
                    MountChangeKind.Thrown or _ => MathF.Max(FlightSeconds + DownSeconds, RearSeconds + FleeSeconds),
                };
            entry.Stood |= entry.Kind == MountChangeKind.Thrown && acted && age >= FlightSeconds;
            if (age >= length)
            {
                entry.Used = false;
                break;
            }

            sample = reduceMotion ? Faded(in entry, age) : Moved(in entry, age);
            return true;
        }

        sample = default;
        return false;
    }

    // With reduced motion only the animal's opacity changes: no hop, arc, rearing or run.
    private static MountChangeSample Faded(in Entry entry, float age)
    {
        float p = age / ReducedSeconds;
        bool arriving = entry.Kind == MountChangeKind.Mount;
        return new MountChangeSample(
            entry.Kind, entry.Mount, entry.Foot, entry.Facing,
            arriving ? p : 1f - p, 1f, 0f, arriving ? 1f : 0f, 0f, false, 0f, 0f, -1f);
    }

    private static MountChangeSample Moved(in Entry entry, float age) => entry.Kind switch
    {
        MountChangeKind.Mount => Saddled(in entry, MathF.Min(1f, age / MountSeconds), age),
        MountChangeKind.Dismount => Dismounted(in entry, MathF.Min(1f, age / DismountSeconds), age),
        MountChangeKind.Thrown or _ => Thrown(in entry, age),
    };

    private static MountChangeSample Saddled(in Entry entry, float p, float age) => new(
        entry.Kind, entry.Mount, entry.Foot, entry.Facing,
        Alpha: Math.Clamp(p / FadeInShare, 0f, 1f),
        Height: RiseFrom + ((1f - RiseFrom) * UiMotion.EaseOutCubic(MathF.Min(1f, p / FadeInShare))),
        Dip: p > 0.75f ? MathF.Sin(MathF.PI * (p - 0.75f) / 0.25f) * DipDepth : 0f,
        Seated: UiMotion.EaseOutCubic(p),
        Hop: HopOf(p),
        Sitting: false,
        Rear: 0f,
        Run: 0f,
        Dust: age / DustSeconds);

    // The way up, run backwards.
    private static MountChangeSample Dismounted(in Entry entry, float p, float age) => new(
        entry.Kind, entry.Mount, entry.Foot, entry.Facing,
        Alpha: Math.Clamp((1f - p) / FadeInShare, 0f, 1f),
        Height: RiseFrom + ((1f - RiseFrom) * UiMotion.EaseOutCubic(MathF.Min(1f, (1f - p) / FadeInShare))),
        Dip: p < 0.25f ? MathF.Sin(MathF.PI * p / 0.25f) * DipDepth : 0f,
        Seated: UiMotion.EaseOutCubic(1f - p),
        Hop: HopOf(1f - p),
        Sitting: false,
        Rear: 0f,
        Run: 0f,
        Dust: (age - DismountDustAt) / DustSeconds);

    private static MountChangeSample Thrown(in Entry entry, float age)
    {
        float flight = Math.Clamp(age / FlightSeconds, 0f, 1f);
        float flee = Math.Clamp((age - RearSeconds) / FleeSeconds, 0f, 1f);
        return new MountChangeSample(
            entry.Kind, entry.Mount, entry.Foot, entry.Facing,
            Alpha: 1f - flee,
            Height: 1f,
            Dip: 0f,
            Seated: 1f - flight,
            Hop: ArcHeight * 4f * flight * (1f - flight),
            Sitting: !entry.Stood && age >= FlightSeconds && age < FlightSeconds + DownSeconds,
            Rear: age < RearSeconds ? MathF.Sin(MathF.PI * age / RearSeconds) : 0f,
            Run: FleeDistance * flee * flee * (3f - (2f * flee)),
            Dust: (age - FlightSeconds) / DustSeconds);
    }

    // 6 cells up (ease-out cubic), then down onto the saddle (ease-in cubic).
    private static float HopOf(float p) =>
        p < 0.5f ? HopHeight * UiMotion.EaseOutCubic(p * 2f) : HopHeight * (1f - UiMotion.EaseInCubic((p * 2f) - 1f));
}
