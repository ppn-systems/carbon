// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Items.Crafting;

/// <summary>
/// Server-authoritative outcome of a crafting operation: the wire-level <see cref="OpStatus"/> plus a detailed reason.
/// </summary>
/// <param name="Status">Canonical status sent to clients in <see cref="MutationResultEvent"/>.</param>
/// <param name="Failure">Detailed reason code (<see cref="CraftError.None"/> on success).</param>
public readonly record struct CraftOutcome(OpStatus Status, CraftError Failure)
{
    /// <summary>Gets the successful result.</summary>
    public static CraftOutcome Ok => new(OpStatus.Ok, CraftError.None);

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool IsOk => this.Status == OpStatus.Ok;

    /// <summary>
    /// Creates a failed result with the canonical status for <paramref name="failure"/>.
    /// </summary>
    /// <param name="failure">Failure reason.</param>
    /// <returns>The failed result.</returns>
    public static CraftOutcome Fail(CraftError failure) => new(ToStatus(failure), failure);

    private static OpStatus ToStatus(CraftError failure) => failure switch
    {
        CraftError.None => OpStatus.Ok,
        CraftError.InventoryFull => OpStatus.InventoryFull,
        CraftError.WrongStation => OpStatus.OutOfRange,
        CraftError.LevelTooLow or CraftError.SkillTooLow => OpStatus.Forbidden,
        CraftError.MissingIngredients or CraftError.InsufficientFunds => OpStatus.Conflict,
        CraftError.InvalidRecipe => OpStatus.Invalid,
        _ => OpStatus.Invalid
    };
}
