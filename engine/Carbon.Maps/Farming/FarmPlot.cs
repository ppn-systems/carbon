// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Farming;

namespace Carbon.Maps.Farming;

/// <summary>
/// A farm plot and the rules of what happens to it (ADR-103, ADR-113, ADR-125). Times are UTC unix seconds. Everything
/// that changes how the crop grows first counts the growth up to now under what held until now. A plot broken in a
/// battle takes no hand and grows nothing. A method that answers <see langword="true"/> changed the plot.
/// </summary>
public sealed class FarmPlot
{
    /// <summary>A new plot: nothing planted, and no time counted before <paramref name="now"/>.</summary>
    public FarmPlot(int tileX, int tileY, ulong ownerId, long now, bool roofed, bool sprinkled)
    {
        this.TileX = tileX;
        this.TileY = tileY;
        this.OwnerId = ownerId;
        this.SettledAt = now;
        this.Roofed = roofed;
        this.Sprinkled = sprinkled;
    }

    /// <summary>A plot as it was stored.</summary>
    public FarmPlot(int tileX, int tileY, ulong ownerId, in StoredCrop crop, bool roofed, bool sprinkled)
        : this(tileX, tileY, ownerId, crop.SettledAt, roofed, sprinkled)
    {
        this.Crop = crop.Kind;
        this.PlantedAt = crop.PlantedAt;
        this.GrownSeconds = crop.GrownSeconds;
        this.WateredUntil = crop.WateredUntil;
    }

    /// <summary>Gets the tile's X.</summary>
    public int TileX { get; }

    /// <summary>Gets the tile's Y.</summary>
    public int TileY { get; }

    /// <summary>Gets whose plot it is.</summary>
    public ulong OwnerId { get; }

    /// <summary>Gets what stands in it.</summary>
    public CropKind Crop { get; private set; }

    /// <summary>Gets when the latest crop was planted.</summary>
    public long PlantedAt { get; private set; }

    /// <summary>Gets the growth counted at <see cref="SettledAt"/>.</summary>
    public long GrownSeconds { get; private set; }

    /// <summary>Gets when <see cref="GrownSeconds"/> was counted.</summary>
    public long SettledAt { get; private set; }

    /// <summary>Gets when the latest watering dries.</summary>
    public long WateredUntil { get; private set; }

    /// <summary>Gets whether a roof keeps rain off. Not stored: the buildings give it back.</summary>
    public bool Roofed { get; private set; }

    /// <summary>Gets whether a sprinkler keeps it wet. Not stored: the structures give it back.</summary>
    public bool Sprinkled { get; private set; }

    /// <summary>Gets whether a battle broke the structure and it waits to be rebuilt. Not stored: the ruin says it.</summary>
    public bool IsBroken { get; private set; }

    /// <summary>Gets the seconds of growth at <see cref="GrowthConditions.Now"/>.</summary>
    public long GrownAt(in GrowthConditions conditions) =>
        this.Crop == CropKind.None || this.IsBroken
            ? this.GrownSeconds
            : CropGrowth.GrownAt(
                this.GrownSeconds,
                this.SettledAt,
                // A sprinkler keeps the soil wet for as long as it stands (ADR-125 D3).
                this.Sprinkled ? long.MaxValue : this.WateredUntil,
                conditions.Now,
                conditions.Rules.GrowSeconds(this.Crop),
                this.Roofed,
                conditions.RainPeriodSeconds,
                conditions.RainsIn);

    /// <summary>Gets whether a seed can go in: the plot is empty and stands.</summary>
    public bool TakesSeed => this.Crop == CropKind.None && !this.IsBroken;

    /// <summary>Puts a seed in an empty plot.</summary>
    public bool Plant(CropKind crop, in GrowthConditions conditions)
    {
        if (!this.TakesSeed || crop == CropKind.None)
        {
            return false;
        }

        this.Settle(conditions);
        this.Crop = crop;
        this.PlantedAt = conditions.Now;
        this.GrownSeconds = 0;
        return true;
    }

    /// <summary>Waters the soil. A sprinkled plot is wet already and takes no water.</summary>
    public bool Water(in GrowthConditions conditions)
    {
        if (this.Sprinkled || this.IsBroken)
        {
            return false;
        }

        this.Settle(conditions);
        this.WateredUntil = conditions.Now + conditions.Rules.WaterSeconds;
        return true;
    }

    /// <summary>Counts the growth of a standing crop and says whether it is ripe.</summary>
    public bool Ripen(in GrowthConditions conditions)
    {
        if (this.Crop == CropKind.None || this.IsBroken)
        {
            return false;
        }

        this.Settle(conditions);
        return this.GrownSeconds >= conditions.Rules.GrowSeconds(this.Crop);
    }

    /// <summary>Takes a ripe crop out. An unripe one stays.</summary>
    public bool Harvest(in GrowthConditions conditions)
    {
        if (!this.Ripen(conditions))
        {
            return false;
        }

        this.Empty();
        return true;
    }

    /// <summary>Pulls the crop out, however far it is.</summary>
    public bool Clear(in GrowthConditions conditions)
    {
        if (this.Crop == CropKind.None || this.IsBroken)
        {
            return false;
        }

        this.Settle(conditions);
        this.Empty();
        return true;
    }

    /// <summary>A battle broke the structure: the crop stays as far as it got.</summary>
    public bool Break(in GrowthConditions conditions)
    {
        if (this.IsBroken)
        {
            return false;
        }

        this.Settle(conditions);
        this.IsBroken = true;
        return true;
    }

    /// <summary>The broken structure was built again: the time in ruins grew nothing.</summary>
    public bool StandAgain(long now)
    {
        if (!this.IsBroken)
        {
            return false;
        }

        this.IsBroken = false;
        this.SkipGrowthUntil(now);
        return true;
    }

    /// <summary>Counts no growth before <paramref name="now"/>: for a plot that lay in ruins while the server was down.</summary>
    public void SkipGrowthUntil(long now) => this.SettledAt = Math.Max(this.SettledAt, now);

    /// <summary>A roof came or went.</summary>
    public bool SetRoofed(bool roofed, in GrowthConditions conditions)
    {
        if (roofed == this.Roofed)
        {
            return false;
        }

        this.Settle(conditions);
        this.Roofed = roofed;
        return true;
    }

    /// <summary>A sprinkler began or stopped to reach the plot.</summary>
    public bool SetSprinkled(bool sprinkled, in GrowthConditions conditions)
    {
        if (sprinkled == this.Sprinkled)
        {
            return false;
        }

        this.Settle(conditions);
        this.Sprinkled = sprinkled;
        return true;
    }

    /// <summary>
    /// Says what held since the growth was last counted, without counting: for a plot just read from the store, about
    /// which nothing changed while the server was down.
    /// </summary>
    public void RecallSprinkled(bool sprinkled) => this.Sprinkled = sprinkled;

    /// <summary>
    /// Passes <paramref name="seconds"/> that did not run on the real clock, as over a night that was slept (ADR-200 D9):
    /// the crop grows for as long as the soil's own water lasts, and that water dries by as much. The rain follows the
    /// real clock and is not counted here.
    /// </summary>
    public bool Pass(long seconds, in GrowthConditions conditions)
    {
        if (seconds <= 0 || this.IsBroken)
        {
            return false;
        }

        this.Settle(conditions);
        long wetFor = this.Sprinkled ? seconds : Math.Clamp(this.WateredUntil - conditions.Now, 0L, seconds);
        bool grows = this.Crop != CropKind.None && wetFor > 0;
        if (grows)
        {
            this.GrownSeconds = Math.Min(conditions.Rules.GrowSeconds(this.Crop), this.GrownSeconds + wetFor);
        }

        bool dries = this.WateredUntil > conditions.Now;
        if (dries)
        {
            this.WateredUntil = Math.Max(conditions.Now, this.WateredUntil - seconds);
        }

        return grows || dries;
    }

    /// <summary>Stands a crop that has grown to <paramref name="grownSeconds"/>, for a field that is made ready.</summary>
    public void Prepare(CropKind crop, long grownSeconds, long wateredUntil, long now)
    {
        this.Crop = crop;
        this.GrownSeconds = grownSeconds;
        this.SettledAt = now;
        this.WateredUntil = wateredUntil;
    }

    private void Empty()
    {
        this.Crop = CropKind.None;
        this.GrownSeconds = 0;
    }

    // A clock set back must not give the same interval twice.
    private void Settle(in GrowthConditions conditions)
    {
        this.GrownSeconds = this.GrownAt(conditions);
        this.SettledAt = Math.Max(this.SettledAt, conditions.Now);
    }
}
