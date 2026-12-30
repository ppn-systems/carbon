// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.World;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Common;
using Carbon.Items.Crafting;
using Carbon.Progression.Quests;

namespace Carbon.Application.World.Inventory.Forge;

/// <summary>A player's craft: the recipe asked for, and what a crafter earns by it.</summary>
internal sealed class CraftWork(
    BagWorkRunner runner, WorldTables tables, BagCraft craft, PowerAwardService power, CodexDiscoveries codex, PlayerDeeds deeds,
    CraftingVenueQuery venues)
    : IBagWork<NothingMore>, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.CraftRecipe];

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command)
    {
        ushort recipeId = command.Arg0;
        ushort quantity = command.Arg1;
        return recipeId == 0 || quantity == 0 || quantity > CraftingLimits.MaxPerRequest
            ? new WorldMutationOutcome(OpStatus.Invalid, 0U)
            : runner.Run(this, in command);
    }

    /// <inheritdoc/>
    public OpStatus CheckLocked(in WorldCommand command) =>
        tables.ItemRules.Recipes.TryGet(command.Arg0, out _) ? OpStatus.Ok : OpStatus.NotFound;

    /// <inheritdoc/>
    public WorkDone<NothingMore> DoLocked(PlayerState state, Vector2 position, in WorldCommand command)
    {
        ArgumentNullException.ThrowIfNull(state);
        _ = tables.ItemRules.Recipes.TryGet(command.Arg0, out CraftingRecipe? recipe);
        ulong purseBefore = state.Wallet.Sequence;
        OpStatus status = craft.CraftLocked(state, recipe!, command.Arg1, position, out int crafted);
        if (status != OpStatus.Ok)
        {
            return WorkDone<NothingMore>.Refuse(status);
        }

        power.Grant(state, (ulong)Math.Round(15 * crafted * venues.GetCraftExperienceScale(position)));
        codex.RecordItemDiscoveredLocked(state, recipe!.Output.ItemId);
        deeds.RecordDeed(state, AchievementDeed.ItemCrafted, recipe.Output.ItemId, (uint)Math.Max(0, crafted));
        deeds.RecordQuestDeed(state, PlayerDeed.Craft, recipe.Output.ItemId, crafted * recipe.Output.Quantity);
        return new WorkDone<NothingMore>(
            new WorldMutationOutcome(OpStatus.Ok, 0U),
            new BagChange(Recomputes: false, SendsStats: true, TellsLevelUp: true, PurseChanged: state.Wallet.Sequence != purseBefore));
    }
}
