// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Economy.Enchanting;
using Carbon.Economy.Gems;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// Every command of a player's bag and forge: refused one way after another, asked by a dead player, in an arena, in a
/// trade and with the bag locked; a craft that chests help to pay, one that stops for want of room, a crafted tool that
/// lands in the hand, and an item that breaks in the hand at the forge.
/// </summary>
internal sealed class BagScene(TranscriptSink text, ManualClock clock, GameEconomy economy)
{
    private const ulong Ann = 7001UL;
    private const ulong Bo = 7002UL;
    private const ushort Plank = 1;
    private const ushort Axe = 3;
    private const ushort Pickaxe = 13;
    private const ushort FurnaceRecipe = 27;
    private const ushort SaberSlot = 2;
    private const ushort AxeSlot = 3;
    private const ushort SpareSlot = 31;

    private readonly ScriptCast _cast = new(clock, economy, scene: 20);

    public async Task PlayAsync(ICollection<string> marks)
    {
        await this.WildAsync().ConfigureAwait(false);
        await this.ArenaAsync().ConfigureAwait(false);
        foreach (string mark in (string[])
            [
                "refused select Invalid", "refused craft NotFound", "refused craft OutOfRange", "refused move Conflict",
                "chest craft Ok", "crowded craft Ok", "tool craft Ok", "dead select Forbidden", "trade move Forbidden",
                "arena drop Forbidden", "arena craft Ok", "locked drop Forbidden", "broke in the hand", "shattered True",
            ])
        {
            marks.Add(mark);
        }
    }

    private static (AuthoritativeWorld World, ScriptStage Stage) Open(
        TranscriptSink text, ManualClock clock, GameEconomy economy, Func<AuthoritativeWorldDependencies, AuthoritativeWorldDependencies> shape)
    {
        AuthoritativeWorld world = TestWorld.Create(text, d => shape(d with
        {
            Economy = economy,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(344UL),
            Time = clock,
        }));
        return (world, new ScriptStage(clock, world.StepFixedTick));
    }

    private static (int X, int Y) Clear(AuthoritativeWorld world)
    {
        Vector2 spawn = world.DefaultSpawnWorldPosition;
        int x = (int)MathF.Floor(spawn.X / 32f);
        int y = (int)MathF.Floor(spawn.Y / 32f);
        for (int ty = y - 6; ty <= y + 6; ty++)
        {
            for (int tx = x - 8; tx <= x + 8; tx++)
            {
                world.Chunks.LayTile(tx, ty, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            }
        }

        return (x, y);
    }

    private (int Slot, ItemSlot Item)[] Kit() =>
    [
        (0, _cast.Item("iron_hammer")),
        (SaberSlot, _cast.Item("emberite_saber") with { Durability = 20f, InstanceId = 91UL }),
        (AxeSlot, _cast.Item("wood_axe") with { Durability = 5f }),
        (9, _cast.Item("wood_log", 40)),
        (10, _cast.Item("enchant_scroll_ancient", 9)),
        (11, _cast.Item("emberite_ingot", 99)),
        (12, _cast.Item("rootwarden_heart", 30)),
        (13, _cast.Item("ruby_1", 3)),
        (14, _cast.Item("rough_gem", 9)),
        (15, _cast.Item("iron_ingot", 30)),
        (16, _cast.Item("stone_chunk", 30)),
        (17, _cast.Item("rope", 10)),
    ];

    private void Note(AuthoritativeWorld world, ulong who, string step)
    {
        PlayerState state = ScriptStage.State(world, who);
        text.Note($"after {step}", state.Wallet.Gold, state.Session.SelectedHotbarSlot, state.Session.SelectedHarvestTier, state.Power);
        ScriptNotes.Bag(text, world, who);
    }

    // Each kind of command once, at once and unchecked by the gates of the queue.
    private void Now(AuthoritativeWorld world, ScriptStage stage, ulong who, string label)
    {
        uint saber = _cast.Id("emberite_saber");
        ushort scroll = (ushort)_cast.Id("enchant_scroll_ancient");
        void Did(string name, OpStatus status)
        {
            text.Note($"{label} {name} {status}");
            stage.Step(1);
        }

        void Forged(string name, WorldMutationOutcome outcome)
        {
            text.Note($"{label} {name} {outcome.Status}", outcome);
            stage.Step(1);
        }

        Did("select", world.TrySelectHotbarSlot(who, 1));
        Did("craft", world.TryCraftRecipe(who, Plank, 1));
        Did("move", world.TryMoveInventorySlot(who, 9, 30));
        Did("split", world.TrySplitInventorySlot(who, 30, SpareSlot, 4));
        Did("destroy", world.TryDestroyInventoryItem(who, SpareSlot, 1));
        Did("drop", world.TryDropInventoryItem(who, SpareSlot, 1));
        Did("sort", world.TrySortInventory(who));
        Forged("upgrade", world.TryEnhanceInventoryItem(who, SaberSlot, 0));
        Forged("enchant", world.TryEnchantItem(who, SaberSlot, (ushort)saber, EnchantAction.Enchant, scroll, 0));
        Forged("socket", world.TrySocketItem(who, SocketAction.Insert, SaberSlot, 0, 13));
        Forged("repair", world.TryRepairItem(who, AxeSlot, (ushort)_cast.Id("wood_axe"), 1, RepairVenue.Station));
        text.Note($"{label} pickup", world.EnqueuePickupLoot(who, 1UL));
        stage.Step(1);
        this.Note(world, who, label);
    }

    // The same through the queue of the tick, where the gates of each kind stand before the handler.
    private async Task QueuedAsync(AuthoritativeWorld world, ScriptStage stage, ulong who, string label)
    {
        uint saber = _cast.Id("emberite_saber");
        ushort scroll = (ushort)_cast.Id("enchant_scroll_ancient");
        async Task RunAsync(string name, ValueTask<WorldMutationOutcome> pending)
        {
            WorldMutationOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            text.Note($"{label} {name} {outcome.Status}", outcome);
        }

        await RunAsync("select", world.SubmitSelectHotbarSlotAsync(who, 2)).ConfigureAwait(false);
        await RunAsync("craft", world.SubmitCraftRecipeAsync(who, Plank, 1)).ConfigureAwait(false);
        await RunAsync("move", world.SubmitMoveInventorySlotAsync(who, 30, 9, 0)).ConfigureAwait(false);
        await RunAsync("split", world.SubmitSplitInventorySlotAsync(who, 9, SpareSlot, 3, 0)).ConfigureAwait(false);
        await RunAsync("destroy", world.SubmitDestroyInventoryItemAsync(who, SpareSlot, 1, 0)).ConfigureAwait(false);
        await RunAsync("drop", world.SubmitDropInventoryItemAsync(who, SpareSlot, 1, 0)).ConfigureAwait(false);
        await RunAsync("sort", world.SubmitSortInventoryAsync(who)).ConfigureAwait(false);
        await RunAsync("upgrade", world.SubmitUpgradeInventoryItemAsync(who, SaberSlot, 0)).ConfigureAwait(false);
        await RunAsync("enchant", world.SubmitEnchantItemAsync(who, SaberSlot, (ushort)saber, EnchantAction.Reroll, scroll, 0)).ConfigureAwait(false);
        await RunAsync("socket", world.SubmitSocketItemAsync(who, SocketAction.Remove, SaberSlot, 0, 0)).ConfigureAwait(false);
        await RunAsync("repair", world.SubmitRepairItemAsync(who, AxeSlot, (ushort)_cast.Id("wood_axe"), 1, RepairVenue.Station)).ConfigureAwait(false);
        this.Note(world, who, $"queued {label}");
    }

    private void Refusals(AuthoritativeWorld world, ScriptStage stage)
    {
        ushort saber = (ushort)_cast.Id("emberite_saber");
        ushort axe = (ushort)_cast.Id("wood_axe");
        ushort log = (ushort)_cast.Id("wood_log");
        ushort scroll = (ushort)_cast.Id("enchant_scroll_ancient");
        const ushort Empty = 25;
        const ushort Out = 200;
        void Did(string name, OpStatus status) => text.Note($"refused {name} {status}");
        void Forged(string name, WorldMutationOutcome outcome) => text.Note($"refused {name} {outcome.Status}", outcome);

        Did("select", world.TrySelectHotbarSlot(Ann, PlayerInventoryLayout.HotbarCount));
        Did("select", world.TrySelectHotbarSlot(999UL, 1));
        Did("craft", world.TryCraftRecipe(Ann, 0, 1));
        Did("craft", world.TryCraftRecipe(Ann, Plank, 0));
        Did("craft", world.TryCraftRecipe(Ann, Plank, ushort.MaxValue));
        Did("craft", world.TryCraftRecipe(Ann, ushort.MaxValue, 1));
        Did("craft", world.TryCraftRecipe(999UL, Plank, 1));
        Did("craft", world.TryCraftRecipe(Ann, FurnaceRecipe, 1));
        Did("move", world.TryMoveInventorySlot(Ann, Out, 30));
        Did("move", world.TryMoveInventorySlot(Ann, 9, Out));
        Did("move", world.TryMoveInventorySlot(Ann, Empty, 30));
        Did("move", world.TryMoveInventorySlot(Ann, 9, PlayerInventoryLayout.ChestSlot));
        Did("move", world.TryMoveInventorySlot(Ann, 9, 30, axe));
        Did("move", world.TryMoveInventorySlot(999UL, 9, 30));
        Did("split", world.TrySplitInventorySlot(Ann, Out, 30, 1));
        Did("split", world.TrySplitInventorySlot(Ann, Empty, 30, 1));
        Did("split", world.TrySplitInventorySlot(Ann, 9, 11, 1));
        Did("split", world.TrySplitInventorySlot(Ann, 9, 30, ushort.MaxValue));
        Did("split", world.TrySplitInventorySlot(Ann, 9, 30, 1, axe));
        Did("destroy", world.TryDestroyInventoryItem(Ann, Out, 1));
        Did("destroy", world.TryDestroyInventoryItem(Ann, Empty, 1));
        Did("destroy", world.TryDestroyInventoryItem(Ann, 9, 1, axe));
        Did("drop", world.TryDropInventoryItem(Ann, Out, 1));
        Did("drop", world.TryDropInventoryItem(Ann, Empty, 1));
        Did("drop", world.TryDropInventoryItem(Ann, 9, 1, axe));
        Did("sort", world.TrySortInventory(999UL));
        Forged("upgrade", world.TryEnhanceInventoryItem(Ann, Out, 0));
        Forged("upgrade", world.TryEnhanceInventoryItem(Ann, Empty, 0));
        Forged("upgrade", world.TryEnhanceInventoryItem(Ann, 9, 0));
        Forged("upgrade", world.TryEnhanceInventoryItem(Ann, SaberSlot, log));
        Forged("enchant", world.TryEnchantItem(Ann, Out, saber, EnchantAction.Enchant, scroll, 0));
        Forged("enchant", world.TryEnchantItem(Ann, SaberSlot, axe, EnchantAction.Enchant, scroll, 0));
        Forged("enchant", world.TryEnchantItem(Ann, 9, log, EnchantAction.Enchant, scroll, 0));
        Forged("enchant", world.TryEnchantItem(Ann, SaberSlot, saber, EnchantAction.Cleanse, scroll, 9));
        Forged("socket", world.TrySocketItem(Ann, SocketAction.Insert, SaberSlot, 0, 9));
        Forged("socket", world.TrySocketItem(Ann, SocketAction.Remove, SaberSlot, 0, 0));
        Forged("socket", world.TrySocketItem(Ann, SocketAction.Cut, 9, 0, 0));
        Forged("repair", world.TryRepairItem(Ann, Out, axe, 1, RepairVenue.Station));
        Forged("repair", world.TryRepairItem(Ann, AxeSlot, saber, 1, RepairVenue.Station));
        Forged("repair", world.TryRepairItem(Ann, Empty, axe, 1, RepairVenue.Station));
        Forged("repair", world.TryRepairItem(Ann, AxeSlot, axe, 1, RepairVenue.Blacksmith));
        stage.Step(2);
        this.Note(world, Ann, "refusals");
    }

    private async Task WildAsync()
    {
        (AuthoritativeWorld world, ScriptStage stage) = Open(text, clock, economy, static d => d);
        (int x, int y) = Clear(world);
        Vector2 stand = ScriptStage.Centre(x, y);
        text.Note("enter", world.TryEnterWorld(Ann, _cast.Character("Ann", "overworld", stand, 2_000_000L, this.Kit())));
        text.Note("enter", world.TryEnterWorld(Bo, _cast.Character("Bo", "overworld", stand + new Vector2(32f, 0f), 100L, (0, _cast.Item("wood_log", 3)))));
        stage.Step(2 * TestWorld.TickRate);

        // Away from every station.
        ScriptStage.Move(world, Ann, stand + new Vector2(0f, 4000f));
        stage.Step(1);
        this.Now(world, stage, Ann, "away");
        ScriptStage.Move(world, Ann, stand);
        stage.Step(1);

        world.Chunks.Buildings.ForcePlaceStructure(x - 1, y, StructureKind.ForgeAnvil);
        world.Chunks.Buildings.ForcePlaceStructure(x - 2, y + 1, StructureKind.Workbench);
        this.Refusals(world, stage);
        this.Crafts(world, stage, x, y);
        this.Now(world, stage, Ann, "standing");
        await this.QueuedAsync(world, stage, Ann, "standing").ConfigureAwait(false);
        await this.DeadAsync(world, stage).ConfigureAwait(false);
        await this.TradeAsync(world, stage).ConfigureAwait(false);
        await this.LockedAsync(world, stage).ConfigureAwait(false);
        this.BreakInTheHand(world, stage);
    }

    private void Crafts(AuthoritativeWorld world, ScriptStage stage, int x, int y)
    {
        InventoryContainer bag = ScriptStage.State(world, Ann).Inventory;

        // The chest pays what the bag is short of.
        world.Chunks.Buildings.ForcePlaceStructure(x + 2, y, StructureKind.WoodChest);
        world.ChestContents.SeedLootIfEmptyLocked(
            x + 2, y, [new StoredItemSlot((ushort)_cast.Id("wood_log"), 5, 0UL, 0f, 0, 0f, 0UL, 0)]);
        ItemSlot logs = bag.GetSlot(9);
        bag.SetSlot(9, logs with { Quantity = 1 });
        text.Note($"chest craft {world.TryCraftRecipe(Ann, Axe, 1)}");
        stage.Step(2);
        this.Note(world, Ann, "chest craft");
        bag.SetSlot(9, in logs);

        // No slot is free but one, so a craft of many stops half way.
        List<int> filled = [];
        for (int slot = 0; slot < PlayerInventoryLayout.BagLimit; slot++)
        {
            if (bag.GetSlot(slot).IsEmpty)
            {
                bag.SetSlot(slot, _cast.Item("wood_sword") with { InstanceId = 500UL + (ulong)slot });
                filled.Add(slot);
            }
        }

        int free = filled[^1];
        bag.SetSlot(free, ItemSlot.Empty);
        filled.RemoveAt(filled.Count - 1);
        text.Note($"crowded craft {world.TryCraftRecipe(Ann, Axe, 4)}");
        stage.Step(2);
        this.Note(world, Ann, "crowded craft");
        text.Note($"crowded craft {world.TryCraftRecipe(Ann, Axe, 1)}");
        stage.Step(2);
        foreach (int slot in filled)
        {
            bag.SetSlot(slot, ItemSlot.Empty);
        }

        bag.SetSlot(free, ItemSlot.Empty);

        // The tool lands in the hand, which is empty.
        text.Note("select", world.TrySelectHotbarSlot(Ann, 1));
        bag.SetSlot(1, ItemSlot.Empty);
        bag.SetSlot(17, _cast.Item("rope", 10));
        bag.SetSlot(18, _cast.Item("wood_plank", 30));
        bag.SetSlot(19, _cast.Item("stone_chunk", 60));
        text.Note($"tool craft {world.TryCraftRecipe(Ann, Pickaxe, 1)}");
        stage.Step(2);
        this.Note(world, Ann, "tool craft");
        bag.SetSlot(9, _cast.Item("wood_log", 40));
    }

    private async Task DeadAsync(AuthoritativeWorld world, ScriptStage stage)
    {
        WorldProbe.Kill(world, ScriptStage.State(world, Ann));
        stage.Step(2);
        this.Now(world, stage, Ann, "dead");
        await this.QueuedAsync(world, stage, Ann, "dead").ConfigureAwait(false);
        await stage.AnswerAsync(world.SubmitRespawnAsync(Ann, RespawnMode.Sanctuary)).ConfigureAwait(false);
        stage.Step(2);
    }

    private async Task TradeAsync(AuthoritativeWorld world, ScriptStage stage)
    {
        Vector2 stand = ScriptStage.Position(world, Ann);
        ScriptStage.Move(world, Bo, stand + new Vector2(32f, 0f));
        stage.Step(61 * TestWorld.TickRate);
        ulong IdOf(ulong connection) => ScriptStage.State(world, connection).Session.PlayerNetworkId;
        async Task RunAsync(ValueTask<WorldMutationOutcome> pending)
        {
            WorldMutationOutcome outcome = await stage.AnswerAsync(pending).ConfigureAwait(false);
            text.Note($"trade asked {outcome.Status}", outcome);
        }

        await RunAsync(world.PlayerTrade.SubmitTradeRequestAsync(Ann, IdOf(Bo))).ConfigureAwait(false);
        await RunAsync(world.PlayerTrade.SubmitTradeRespondAsync(Bo, IdOf(Ann), accept: true)).ConfigureAwait(false);
        await this.QueuedAsync(world, stage, Ann, "trade").ConfigureAwait(false);
        uint id = world.TradeTable.TryGet(Ann, out Carbon.Application.World.PlayerTrade.ActivePlayerTrade? session) ? session.Id : 0U;
        await RunAsync(world.PlayerTrade.SubmitTradeCommandAsync(Ann, id, PlayerTradeAction.Cancel, 0U)).ConfigureAwait(false);
        stage.Step(2);
    }

    private async Task LockedAsync(AuthoritativeWorld world, ScriptStage stage)
    {
        Guid id = ScriptStage.State(world, Ann).Session.CharacterId;
        world.HoldSaves(id, hold: true);
        await this.QueuedAsync(world, stage, Ann, "locked").ConfigureAwait(false);
        world.HoldSaves(id, hold: false);
        stage.Step(2);
    }

    // A piece at the top of the forge breaks sooner or later while it is held.
    private void BreakInTheHand(AuthoritativeWorld world, ScriptStage stage)
    {
        ScriptStage.Move(world, Ann, world.DefaultSpawnWorldPosition);
        InventoryContainer bag = ScriptStage.State(world, Ann).Inventory;
        text.Note("select", world.TrySelectHotbarSlot(Ann, (byte)SaberSlot));
        bool shattered = false;
        for (int i = 0; i < 80 && !shattered; i++)
        {
            bag.SetSlot(SaberSlot, _cast.Item("emberite_saber") with { UpgradeLevel = 9, InstanceId = 92UL });
            bag.SetSlot(11, _cast.Item("emberite_ingot", 99));
            bag.SetSlot(12, _cast.Item("rootwarden_heart", 20));
            WorldMutationOutcome outcome = world.TryEnhanceInventoryItem(Ann, SaberSlot, 0);
            text.Note($"broke in the hand {outcome.Status}", outcome);
            stage.Step(1);
            shattered = bag.GetSlot(SaberSlot).IsEmpty;
        }

        text.Note($"shattered {shattered}");
        this.Note(world, Ann, "shattered");
    }

    private async Task ArenaAsync()
    {
        (AuthoritativeWorld world, ScriptStage stage) = Open(
            text, clock, economy, static d => d with { WorldKind = WorldKind.Dungeon, GeneratorKind = WorldGeneratorFactory.TowerKind });
        (int x, int y) = Clear(world);
        text.Note("enter", world.TryEnterWorld(Ann, _cast.Character("Ann", "tower", ScriptStage.Centre(x, y), 2_000_000L, this.Kit())));
        stage.Step(2 * TestWorld.TickRate);
        world.Chunks.Buildings.ForcePlaceStructure(x - 1, y, StructureKind.ForgeAnvil);
        this.Now(world, stage, Ann, "arena");
        await this.QueuedAsync(world, stage, Ann, "arena").ConfigureAwait(false);
    }
}
