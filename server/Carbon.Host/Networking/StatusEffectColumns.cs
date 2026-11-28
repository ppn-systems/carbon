// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.World;

namespace Carbon.Host.Networking;

/// <summary>One set of exact-length <c>StatusEffectSync</c> columns.</summary>
internal sealed class StatusEffectColumns
{
    private StatusEffectColumns()
    {
        this.EffectIds = [];
        this.Stacks = [];
        this.RemainingMs = [];
        this.DurationMs = [];
        this.Magnitudes = [];
        this.SourceKinds = [];
        this.SourceIds = [];
        this.Levels = [];
    }

    internal StatusEffectColumns(int count)
    {
        this.EffectIds = new ushort[count];
        this.Stacks = new byte[count];
        this.RemainingMs = new uint[count];
        this.DurationMs = new uint[count];
        this.Magnitudes = new float[count];
        this.SourceKinds = new byte[count];
        this.SourceIds = new ushort[count];
        this.Levels = new byte[count];
    }

    /// <summary>The shared, never-written columns of an empty status-effect snapshot.</summary>
    public static StatusEffectColumns Empty { get; } = new();

    public int Count => this.EffectIds.Length;

    public ushort[] EffectIds { get; }

    public byte[] Stacks { get; }

    public uint[] RemainingMs { get; }

    public uint[] DurationMs { get; }

    public float[] Magnitudes { get; }

    public byte[] SourceKinds { get; }

    public ushort[] SourceIds { get; }

    public byte[] Levels { get; }

    internal void CopyFrom(ReadOnlySpan<StatusEffectEntry> entries)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            StatusEffectEntry entry = entries[i];
            this.EffectIds[i] = entry.EffectId;
            this.Stacks[i] = entry.Stacks;
            this.RemainingMs[i] = entry.RemainingMs;
            this.DurationMs[i] = entry.DurationMs;
            this.Magnitudes[i] = entry.Magnitude;
            this.SourceKinds[i] = entry.SourceKind;
            this.SourceIds[i] = entry.SourceId;
            this.Levels[i] = entry.Level;
        }
    }
}
