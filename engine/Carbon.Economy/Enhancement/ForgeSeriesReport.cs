// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Items.Forge;
using Carbon.Items.Crafting;
using Carbon.Items.Enhancement;

namespace Carbon.Economy.Enhancement;

/// <summary>
/// What a series of forge attempts did and cost (ADR-197 D3). <see cref="ForgeSeries"/> writes it; whoever asked for the
/// series keeps it, so the series itself hands back no object.
/// </summary>
public sealed class ForgeSeriesReport
{
    private readonly List<RecipeIngredient> _materials = new(8);

    /// <summary>Gets the item worked on (also when it broke).</summary>
    public uint ItemId { get; private set; }

    /// <summary>Gets the attempts made.</summary>
    public int Attempts { get; private set; }

    /// <summary>Gets the level before the series.</summary>
    public byte LevelBefore { get; private set; }

    /// <summary>Gets the level after the series (<c>0</c> when the item broke).</summary>
    public byte LevelAfter { get; private set; }

    /// <summary>Gets the level the item had before the last attempt.</summary>
    public byte LastPreviousLevel { get; private set; }

    /// <summary>Gets the outcome of the last attempt.</summary>
    public EnhancementOutcome LastOutcome { get; private set; }

    /// <summary>Gets whether the last attempt spent a protection scroll.</summary>
    public bool LastProtectionSpent { get; private set; }

    /// <summary>Gets the gold paid.</summary>
    public long GoldSpent { get; private set; }

    /// <summary>Gets the protection scrolls spent.</summary>
    public int ScrollsSpent { get; private set; }

    /// <summary>Gets the attempts that raised the item a level, also those that only won a dropped level back.</summary>
    public int Successes { get; private set; }

    /// <summary>Gets the experience those successes earn.</summary>
    public uint Experience { get; private set; }

    /// <summary>Gets why the series ended.</summary>
    public SeriesStop Stop { get; private set; }

    /// <summary>Gets the materials spent, one entry per item.</summary>
    public ReadOnlySpan<RecipeIngredient> Materials => CollectionsMarshal.AsSpan(_materials);

    /// <summary>Forgets the series before.</summary>
    internal void Begin(uint itemId, byte level)
    {
        _materials.Clear();
        this.ItemId = itemId;
        this.LevelBefore = level;
        this.LevelAfter = level;
        this.LastPreviousLevel = level;
        this.LastOutcome = EnhancementOutcome.None;
        this.LastProtectionSpent = false;
        this.Attempts = 0;
        this.GoldSpent = 0L;
        this.ScrollsSpent = 0;
        this.Successes = 0;
        this.Experience = 0U;
        this.Stop = SeriesStop.None;
    }

    /// <summary>Adds an attempt that ran on the row <paramref name="step"/>.</summary>
    internal void Add(in ForgeAttempt attempt, EnhancementStep step)
    {
        this.Attempts++;
        this.LevelAfter = attempt.NewLevel;
        this.LastPreviousLevel = attempt.PreviousLevel;
        this.LastOutcome = attempt.Outcome;
        this.LastProtectionSpent = attempt.ProtectionConsumed;
        this.GoldSpent += attempt.GoldSpent;
        this.ScrollsSpent += attempt.ProtectionConsumed ? 1 : 0;
        if (attempt.Outcome == EnhancementOutcome.Success)
        {
            this.Successes++;
            this.Experience += ForgeEnhancer.ExperienceFor(attempt.NewLevel);
        }

        ReadOnlySpan<RecipeIngredient> taken = step.MaterialSpan;
        for (int i = 0; i < taken.Length; i++)
        {
            this.AddMaterial(taken[i]);
        }
    }

    /// <summary>Closes the series.</summary>
    internal void End(SeriesStop stop) => this.Stop = stop;

    private void AddMaterial(in RecipeIngredient material)
    {
        for (int i = 0; i < _materials.Count; i++)
        {
            if (_materials[i].ItemId == material.ItemId)
            {
                _materials[i] = _materials[i] with { Quantity = _materials[i].Quantity + material.Quantity };
                return;
            }
        }

        _materials.Add(material);
    }
}
