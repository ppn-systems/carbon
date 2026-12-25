// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.S2C;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Abstractions.World.Farming;

/// <summary>
/// The farm plots the server has told of (ADR-103). Between pushes the client counts growth on, under
/// the weather that holds meanwhile; what may be harvested is the server's decision. Thread-safe: pushes arrive on the network thread.
/// </summary>
public sealed class FarmPlotStore
{
    private readonly Lock _gate = new();
    private readonly Dictionary<long, Entry> _plots = [];

    /// <summary>Gets or sets the synced rules; without them nothing is shown.</summary>
    public FarmingRules? Rules { get; set; }

    private long _received;
    private bool _raining;
    private int _answered;
    private int _refused;

    /// <summary>Gets how many farm requests the server has answered.</summary>
    public int AnsweredActions => Volatile.Read(ref _answered);

    /// <summary>Gets how many of them it refused.</summary>
    public int RefusedActions => Volatile.Read(ref _refused);

    /// <summary>Takes the server's answer to one farm request.</summary>
    public void NoteAnswer(bool accepted)
    {
        // The refusal first: a reader that sees the answer must see it too.
        if (!accepted)
        {
            _ = Interlocked.Increment(ref _refused);
        }

        _ = Interlocked.Increment(ref _answered);
    }

    /// <summary>Takes a push; <paramref name="now"/> is the client clock in seconds.</summary>
    public void Apply(FarmPlotSync packet, double now)
    {
        ArgumentNullException.ThrowIfNull(packet);
        int count = Math.Min(packet.TileXs.Length, Math.Min(packet.TileYs.Length, packet.Crops.Length));
        count = Math.Min(count, Math.Min(packet.PlotFlags.Length, Math.Min(packet.GrownSeconds.Length, packet.WateredSeconds.Length)));
        lock (_gate)
        {
            for (int i = 0; i < count; i++)
            {
                long key = Key(packet.TileXs[i], packet.TileYs[i]);
                if ((packet.PlotFlags[i] & FarmPlotSync.FlagRemoved) != 0)
                {
                    _ = _plots.Remove(key);
                    continue;
                }

                _plots[key] = new Entry
                {
                    Crop = (CropKind)packet.Crops[i],
                    Roofed = (packet.PlotFlags[i] & FarmPlotSync.FlagRoofed) != 0,
                    Sprinkled = (packet.PlotFlags[i] & FarmPlotSync.FlagSprinkled) != 0,
                    Grown = packet.GrownSeconds[i],
                    WaterLeft = packet.WateredSeconds[i],
                    At = now,
                    Seen = ++_received,
                };
            }
        }
    }

    /// <summary>Gets a mark of what was received so far, for <see cref="ForgetUnseen"/>.</summary>
    public long Mark()
    {
        lock (_gate)
        {
            return _received;
        }
    }

    /// <summary>
    /// Drops the chunk's plots that no push named since <paramref name="mark"/>: the server answered a request for the
    /// chunk without them, so they are gone.
    /// </summary>
    public void ForgetUnseen(int chunkX, int chunkY, long mark)
    {
        lock (_gate)
        {
            foreach ((long key, Entry entry) in _plots)
            {
                if (entry.Seen <= mark &&
                    Chunk2D.ToChunkCoord((int)(key >> 32)) == chunkX &&
                    Chunk2D.ToChunkCoord((int)key) == chunkY)
                {
                    _ = _plots.Remove(key);
                }
            }
        }
    }

    /// <summary>
    /// Takes a change of weather. Every plot is counted up to <paramref name="now"/> under the weather that held until then:
    /// rain that fell stays in the crop, and the dry time before rain does not count.
    /// </summary>
    public void SetRaining(bool raining, double now)
    {
        lock (_gate)
        {
            if (raining == _raining)
            {
                return;
            }

            foreach (Entry entry in _plots.Values)
            {
                (entry.Grown, entry.WaterLeft) = entry.CountTo(now, _raining);
                entry.At = now;
            }

            _raining = raining;
        }
    }

    /// <summary>Gets the plot of a tile as it looks at <paramref name="now"/>.</summary>
    public bool TryGet(int tileX, int tileY, double now, out FarmPlotView view)
    {
        lock (_gate)
        {
            if (this.Rules is not { } rules || !_plots.TryGetValue(Key(tileX, tileY), out Entry? entry))
            {
                view = default;
                return false;
            }

            (double grown, double waterLeft) = entry.CountTo(now, _raining);
            int stage = entry.Crop == CropKind.None ? 0 : rules.StageOf(entry.Crop, grown);
            bool rained = _raining && !entry.Roofed;
            double toGrow = entry.Crop == CropKind.None ? 0 : Math.Max(0, rules.GrowSeconds(entry.Crop) - grown);
            view = new FarmPlotView(
                tileX, tileY, entry.Crop, stage, waterLeft > 0 || rained || entry.Sprinkled,
                Minutes(toGrow), Minutes(waterLeft), rained, _raining && entry.Roofed, entry.Sprinkled,
                ShareOfStage(rules, entry.Crop, grown, stage));
            return true;
        }
    }

    /// <summary>Forgets every plot: the world they stand in is gone.</summary>
    public void Reset()
    {
        lock (_gate)
        {
            _plots.Clear();
        }
    }

    // A stage is one of the RipeStage equal parts of the growing time; this is how far into its own the crop is.
    private static float ShareOfStage(FarmingRules rules, CropKind crop, double grown, int stage)
    {
        int grow = crop == CropKind.None ? 0 : rules.GrowSeconds(crop);
        return grow <= 0 || stage >= FarmingRules.RipeStage
            ? 0f
            : Math.Clamp((float)((grown * FarmingRules.RipeStage / grow) - stage), 0f, MathF.BitDecrement(1f));
    }

    private static int Minutes(double seconds) => (int)Math.Ceiling(seconds / 60.0);

    private static long Key(int tileX, int tileY) => ((long)tileX << 32) | (uint)tileY;

    private sealed class Entry
    {
        public CropKind Crop { get; init; }

        public bool Roofed { get; init; }

        public bool Sprinkled { get; init; }

        public double Grown { get; set; }

        public double WaterLeft { get; set; }

        public double At { get; set; }

        public long Seen { get; init; }

        public (double Grown, double WaterLeft) CountTo(double now, bool raining)
        {
            double elapsed = Math.Max(0, now - this.At);
            double wet = this.Sprinkled || (raining && !this.Roofed) ? elapsed : Math.Min(elapsed, this.WaterLeft);
            return (this.Grown + wet, Math.Max(0, this.WaterLeft - elapsed));
        }
    }
}
