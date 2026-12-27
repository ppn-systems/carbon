// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Items.Crafting;
using Carbon.Primitives.Random;

namespace Carbon.Items.Enhancement;

/// <summary>
/// One compiled attempt row for one item tier: from <see cref="FromLevel"/> to <c>FromLevel + 1</c>. Weights are per mille and sum to
/// <see cref="WeightTotal"/>.
/// </summary>
/// <param name="FromLevel">Current item level.</param>
/// <param name="SuccessPermille">Chance to gain a level.</param>
/// <param name="NoChangePermille">Chance to keep the level.</param>
/// <param name="DowngradePermille">Chance to lose a level.</param>
/// <param name="DestroyPermille">Chance to destroy the item.</param>
/// <param name="Gold">Gold fee of every attempt (the level's gold times the item tier's multiplier).</param>
/// <param name="Materials">Materials spent on every attempt (the tier's ingots and catalysts included).</param>
public sealed record EnhancementStep(
    byte FromLevel,
    int SuccessPermille,
    int NoChangePermille,
    int DowngradePermille,
    int DestroyPermille,
    long Gold,
    RecipeIngredient[] Materials)
{
    /// <summary>The outcome weights of every row sum to this (per mille).</summary>
    public const int WeightTotal = 1000;

    /// <summary>Gets the materials as a span.</summary>
    public ReadOnlySpan<RecipeIngredient> MaterialSpan => this.Materials;

    /// <summary>Gets whether a failure here can cost the item anything (a level or the item).</summary>
    public bool IsRisky => this.DowngradePermille > 0 || this.DestroyPermille > 0;

    /// <summary>Rolls one attempt and applies <paramref name="protection"/> (when given) to a failure.</summary>
    /// <param name="random">Server-side deterministic stream.</param>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The outcome.</returns>
    public EnhancementOutcome Roll(ref DeterministicRandom random, EnhancementProtection? protection = null) =>
        this.Resolve(random.NextInt(0, WeightTotal), protection);

    /// <summary>Maps a roll in <c>[0, 1000)</c> to its outcome, then applies <paramref name="protection"/>.</summary>
    /// <param name="roll">Roll in <c>[0, <see cref="WeightTotal"/>)</c>.</param>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The outcome.</returns>
    public EnhancementOutcome Resolve(int roll, EnhancementProtection? protection = null)
    {
        EnhancementOutcome raw = roll < this.SuccessPermille
            ? EnhancementOutcome.Success
            : roll < this.SuccessPermille + this.NoChangePermille
                ? EnhancementOutcome.NoChange
                : roll < this.SuccessPermille + this.NoChangePermille + this.DowngradePermille
                    ? EnhancementOutcome.Downgrade
                    : EnhancementOutcome.Destroyed;
        return Guarded(raw, protection);
    }

    /// <summary>
    /// Returns the weights, in per mille, that <see cref="Roll"/> gives each outcome with <paramref name="protection"/>
    /// spent: what a window may show the player before the attempt.
    /// </summary>
    /// <param name="protection">The scroll spent on the attempt, if any.</param>
    /// <returns>The four weights; they sum to <see cref="WeightTotal"/>.</returns>
    public (int Success, int NoChange, int Downgrade, int Destroy) GetOdds(EnhancementProtection? protection = null)
    {
        Span<int> odds = stackalloc int[(int)EnhancementOutcome.Destroyed + 1];
        odds[(int)Guarded(EnhancementOutcome.Success, protection)] += this.SuccessPermille;
        odds[(int)Guarded(EnhancementOutcome.NoChange, protection)] += this.NoChangePermille;
        odds[(int)Guarded(EnhancementOutcome.Downgrade, protection)] += this.DowngradePermille;
        odds[(int)Guarded(EnhancementOutcome.Destroyed, protection)] += this.DestroyPermille;
        return (odds[(int)EnhancementOutcome.Success], odds[(int)EnhancementOutcome.NoChange],
            odds[(int)EnhancementOutcome.Downgrade], odds[(int)EnhancementOutcome.Destroyed]);
    }

    private static EnhancementOutcome Guarded(EnhancementOutcome outcome, EnhancementProtection? protection) =>
        protection is { } scroll ? scroll.Apply(outcome) : outcome;
}
