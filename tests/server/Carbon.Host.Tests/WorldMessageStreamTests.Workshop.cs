// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps.S2C;
using Carbon.Creatures;
using Carbon.Items.Catalog;
using Carbon.Simulation.ECS;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Carbon.Host.Tests;

/// <content>Inventory, the forge, repairs and building, each both at once and through the tick's command queue.</content>
public sealed partial class WorldMessageStreamTests
{
    private sealed partial class Run
    {
        private const ulong Smith = 41UL;
        private const ulong Onlooker = 42UL;

        private static uint Id(string code) => s_economy.Value.ItemRules.ItemCatalog.ResolveId(code);

        private static ItemSlot Item(string code, int count = 1, float wear = 1f)
        {
            uint id = Id(code);
            float durability = s_economy.Value.ItemRules.Items.TryGet(id, out ItemArchetype? def) ? def.MaxDurability * wear : 0f;
            return new ItemSlot(id, (ushort)count, Durability: durability);
        }

        private CharacterRecord Crafter(string name, string worldId, Vector2 at, params (int Slot, ItemSlot Item)[] items)
        {
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            foreach ((int slot, ItemSlot item) in items)
            {
                bag.SetSlot(slot, in item);
            }

            return new CharacterRecord(
                this.NextGuid(), this.NextGuid(), name, Power: 90_000UL, Look: default, PositionX: at.X, PositionY: at.Y,
                CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0, InventoryBlob: InventoryBinaryCodec.Serialize(bag),
                UpdatedAtUtc: _clock.Now, Flags: CharacterTraits.StarterLoadoutGranted, WorldId: worldId, Gold: 500_000L);
        }

        private (ushort SlotIndex, ItemSlot Slot)[] Bag(AuthoritativeWorld world, ulong connection)
        {
            List<(ushort SlotIndex, ItemSlot Slot)> slots = [];
            this.Sink.Note("snapshot", world.TryGetInventorySnapshot(connection, slots));
            this.Sink.Note("bag", [.. slots.Select(s => (object)s)]);
            return [.. slots];
        }

        private async Task QueuedAsync(Action<int> step, string label, ValueTask<WorldMutationOutcome> pending)
        {
            step(1);
            WorldMutationOutcome outcome = await pending.ConfigureAwait(true);
            this.Sink.Note($"{label} {outcome.Status}", outcome);
        }

        private async Task PlayWorkshopAsync()
        {
            CreatureContent creatures = CreatureContent.LoadDefault();
            creatures.Spawning.PlayerBudget = 0;
            AuthoritativeWorld world = new(new AuthoritativeWorldDependencies
            {
                WorldSeed = 1337UL,
                TileSize = 32f,
                Frequency = 0.0008f,
                TickRate = TickRate,
                ChunkDeltaStore = Substitute.For<IChunkDeltaStore>(),
                CharacterStore = _characters,
                OutboundSink = this.Sink,
                Economy = s_economy.Value,
                Creatures = creatures,
                Entropy = TestGameplayEntropy.Create(91UL),
                Time = _clock,
                Logger = NullLogger.Instance,
            });

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Tick();
                    world.StepFixedTick();
                    this.Ticks++;
                }
            }

            void Now(string label, WorldMutationOutcome outcome) => this.Sink.Note($"{label} {outcome.Status}", outcome);
            void Did(string label, OpStatus status) => this.Sink.Note($"{label} {status}");

            Vector2 spawn = world.DefaultSpawnWorldPosition;
            int standX = (int)MathF.Floor(spawn.X / 32f);
            int standY = (int)MathF.Floor(spawn.Y / 32f);
            for (int y = standY - 5; y <= standY + 5; y++)
            {
                for (int x = standX - 6; x <= standX + 6; x++)
                {
                    world.Chunks.SetTileAtWorld(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }

            Vector2 stand = new((standX + 0.5f) * 32f, (standY + 0.5f) * 32f);
            ushort minor = (ushort)Id("enchant_scroll_minor");
            ItemSlot plate = Item("iron_chestplate", wear: 0.5f) with
            {
                Enchantments = new ItemEnchantments(28UL | (3UL << 8), 1),
            };
            (int, ItemSlot)[] kit =
            [
                (0, Item("iron_hammer")), (1, Item("emberite_saber", wear: 0.4f) with { InstanceId = 31UL }), (2, Item("wood_axe", wear: 0.6f)),
                (9, Item("wood_log", 99)), (10, Item("stone_chunk", 99)), (11, Item("iron_ingot", 99)), (12, Item("wood_plank", 99)),
                (13, Item("iron_ore", 99)), (14, Item("mana_crystal", 99)), (15, Item("emberite_ingot", 99)), (16, Item("rootwarden_heart", 20)),
                (17, Item("enchant_scroll_minor", 20)), (18, Item("cleansing_scroll", 5)), (19, Item("reroll_scroll", 5)), (20, Item("ruby_1", 2)),
                (21, Item("rough_gem", 30)), (22, Item("forge_ward_scroll", 10)), (23, Item("plant_fiber", 99)), (24, Item("sapling", 3)),
                (25, Item("enchant_scroll_ancient", 10)), (26, Item("copper_ingot", 50)), (27, Item("wolf_fang", 50)), (28, Item("stone_core", 50)),
                (PlayerInventoryLayout.ChestSlot, plate),
            ];
            this.Sink.Note("enter", world.TryEnterWorld(Smith, this.Crafter("Smith", "overworld", stand, kit)));
            this.Sink.Note("enter", world.TryEnterWorld(Onlooker, this.Crafter("Onlooker", "overworld", stand + new Vector2(0f, 64f))));
            Step(TickRate);
            this.Sink.Note("wallet", world.Wallets.TryGetWalletBalances(Smith, out long gold, out long diamonds), gold, diamonds);

            // Refusals before any station stands.
            Now("enchant", world.TryEnchantItem(Smith, 1, (ushort)Id("emberite_saber"), EnchantAction.Enchant, minor, 0));
            Now("socket", world.TrySocketItem(Smith, SocketAction.Insert, 1, 0, 20));
            Now("repair", world.TryRepairItem(Smith, 2, (ushort)Id("wood_axe"), 1, RepairVenue.Station));
            Now("upgrade", world.TryEnhanceInventoryItem(Smith, 1, 0));

            world.Chunks.Buildings.ForcePlaceStructure(standX - 1, standY, StructureKind.ForgeAnvil);
            world.Chunks.Buildings.ForcePlaceStructure(standX - 2, standY + 1, StructureKind.Workbench);
            world.Chunks.Buildings.ForcePlaceStructure(standX - 1, standY + 1, StructureKind.Campfire);

            // Inventory: select, move, split, sort, destroy, drop and pick up.
            for (byte slot = 0; slot < 4; slot++)
            {
                Did("select", world.TrySelectHotbarSlot(Smith, slot));
                await this.QueuedAsync(Step, "queued select", world.SubmitSelectHotbarSlotAsync(Smith, (byte)(3 - slot))).ConfigureAwait(true);
            }

            Did("move", world.TryMoveInventorySlot(Smith, 9, 30));
            Did("move", world.TryMoveInventorySlot(Smith, 30, 9));
            Did("move", world.TryMoveInventorySlot(Smith, PlayerInventoryLayout.ChestSlot, 31));
            Did("move", world.TryMoveInventorySlot(Smith, 31, PlayerInventoryLayout.ChestSlot));
            Did("split", world.TrySplitInventorySlot(Smith, 9, 32, 7));
            Did("destroy", world.TryDestroyInventoryItem(Smith, 32, 3));
            Did("drop", world.TryDropInventoryItem(Smith, 32, 2));
            await this.QueuedAsync(Step, "queued move", world.SubmitMoveInventorySlotAsync(Smith, 10, 33, 0)).ConfigureAwait(true);
            await this.QueuedAsync(Step, "queued split", world.SubmitSplitInventorySlotAsync(Smith, 33, 34, 5, 0)).ConfigureAwait(true);
            await this.QueuedAsync(Step, "queued destroy", world.SubmitDestroyInventoryItemAsync(Smith, 34, 1, 0)).ConfigureAwait(true);
            await this.QueuedAsync(Step, "queued drop", world.SubmitDropInventoryItemAsync(Smith, 34, 2, 0)).ConfigureAwait(true);
            Step(3);
            ulong[] loot = [.. LootOnGround(world)];
            this.Sink.Note("loot", [.. loot.Select(l => (object)l)]);
            foreach (ulong drop in loot)
            {
                for (int i = 0; i < 40; i++)
                {
                    this.Sink.Note("pickup", world.EnqueuePickupLoot(Smith, drop));
                    Step(2);
                    if (!LootOnGround(world).Contains(drop))
                    {
                        break;
                    }
                }
            }

            Did("sort", world.TrySortInventory(Smith));
            await this.QueuedAsync(Step, "queued sort", world.SubmitSortInventoryAsync(Smith)).ConfigureAwait(true);

            // Crafting: every recipe once, then a few through the queue.
            for (ushort recipe = 1; recipe <= 200; recipe++)
            {
                Did("craft", world.TryCraftRecipe(Smith, recipe, 1));
            }

            for (ushort recipe = 1; recipe <= 12; recipe++)
            {
                await this.QueuedAsync(Step, "queued craft", world.SubmitCraftRecipeAsync(Smith, recipe, 2)).ConfigureAwait(true);
            }

            // Forge: enchant, re-roll, cleanse, sockets, repairs and enhancements.
            ushort Slot(string code) => this.Bag(world, Smith).FirstOrDefault(s => s.Slot.ItemId == Id(code)).SlotIndex;
            ushort saber = Slot("emberite_saber");
            ushort sword = (ushort)Id("emberite_saber");
            ushort ancient = (ushort)Id("enchant_scroll_ancient");
            Now("enchant", world.TryEnchantItem(Smith, saber, sword, EnchantAction.Enchant, ancient, 0));
            Now("enchant", world.TryEnchantItem(Smith, saber, sword, EnchantAction.Reroll, (ushort)Id("reroll_scroll"), 0));
            await this.QueuedAsync(Step, "queued enchant", world.SubmitEnchantItemAsync(Smith, saber, sword, EnchantAction.Enchant, ancient, 0)).ConfigureAwait(true);
            Now("enchant", world.TryEnchantItem(Smith, saber, sword, EnchantAction.Cleanse, (ushort)Id("cleansing_scroll"), 1));
            await this.QueuedAsync(Step, "queued enchant", world.SubmitEnchantItemAsync(Smith, saber, sword, EnchantAction.Cleanse, (ushort)Id("cleansing_scroll"), 0)).ConfigureAwait(true);
            Now("enchant", world.TryEnchantItem(Smith, PlayerInventoryLayout.ChestSlot, (ushort)Id("iron_chestplate"), EnchantAction.Enchant, minor, 0));

            Now("socket", world.TrySocketItem(Smith, SocketAction.Insert, saber, 0, Slot("ruby_1")));
            await this.QueuedAsync(Step, "queued socket", world.SubmitSocketItemAsync(Smith, SocketAction.Insert, saber, 1, Slot("ruby_1"))).ConfigureAwait(true);
            Now("socket", world.TrySocketItem(Smith, SocketAction.Remove, saber, 0, 0));
            await this.QueuedAsync(Step, "queued socket", world.SubmitSocketItemAsync(Smith, SocketAction.Remove, saber, 1, 0)).ConfigureAwait(true);
            Now("socket", world.TrySocketItem(Smith, SocketAction.Cut, Slot("rough_gem"), 0, 0));
            await this.QueuedAsync(Step, "queued socket", world.SubmitSocketItemAsync(Smith, SocketAction.Cut, Slot("rough_gem"), 0, 0)).ConfigureAwait(true);

            Now("repair", world.TryRepairItem(Smith, saber, sword, 1, RepairVenue.Station));
            await this.QueuedAsync(Step, "queued repair", world.SubmitRepairItemAsync(Smith, saber, sword, 1, RepairVenue.Station)).ConfigureAwait(true);
            Now("repair", world.TryRepairItem(Smith, Slot("wood_axe"), (ushort)Id("wood_axe"), 2, RepairVenue.Station));
            Now("repair", world.TryRepairItem(Smith, saber, sword, 1, RepairVenue.Blacksmith));

            ushort ward = (ushort)Id("forge_ward_scroll");
            for (int i = 0; i < 24; i++)
            {
                if (i % 2 == 0)
                {
                    Now("upgrade", world.TryEnhanceInventoryItem(Smith, saber, i > 8 ? ward : (ushort)0));
                }
                else
                {
                    await this.QueuedAsync(Step, "upgrade", world.SubmitUpgradeInventoryItemAsync(Smith, saber, i > 8 ? ward : (ushort)0)).ConfigureAwait(true);
                }
            }

            // A minute of worn gear mending itself.
            float before = this.Bag(world, Smith).First(s => s.SlotIndex == PlayerInventoryLayout.ChestSlot).Slot.Durability;
            Step(61 * TickRate);
            float after = this.Bag(world, Smith).First(s => s.SlotIndex == PlayerInventoryLayout.ChestSlot).Slot.Durability;
            after.Should().BeGreaterThan(before);
            this.Sink.Note("mended", before, after);

            await this.BuildAsync(world, standX, standY, stand, Step, Now).ConfigureAwait(true);

            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.Sink.Note("leave", world.LeaveWorld(Onlooker));
            this.Sink.Note("leave", world.LeaveWorld(Smith));
            Step(5);
            await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }

        private static IEnumerable<ulong> LootOnGround(AuthoritativeWorld world)
        {
            List<ulong> found = [];
            for (ulong id = 1000UL; id < 1200UL; id++)
            {
                if (!Actors(world).ContainsKey(id) && world.Simulation.TryGetEntityByNetworkId(id, out Entity entity) &&
                    world.Simulation.Entities.IsAlive(entity) && world.Simulation.Entities.HasTransform(entity) &&
                    !world.Players.TryGetByNetworkId(id, out _))
                {
                    found.Add(id);
                }
            }

            return found;
        }

        private async Task BuildAsync(
            AuthoritativeWorld world,
            int standX,
            int standY,
            Vector2 stand,
            Action<int> Step,
            Action<string, WorldMutationOutcome> now)
        {
            Move(world, State(world, Smith).Entity, stand);
            this.Sink.Note("select", world.TrySelectHotbarSlot(Smith, 0));
            this.Bag(world, Smith);
            int x = standX + 1;
            int y = standY - 2;

            now("place", world.TryPlaceStructure(Smith, x, y, StructureKind.WoodFloor));
            Step(3 * TickRate);
            now("place", world.TryPlaceStructure(Smith, x, y, StructureKind.WoodWall, requireBuildTool: true));
            now("place", world.TryPlaceStructure(Smith, x + 40, y, StructureKind.WoodWall));
            now("place", world.TryPlaceStructure(Smith, x, y, StructureKind.None));
            Step(3 * TickRate);
            await this.QueuedAsync(Step, "queued place", world.SubmitPlaceStructureAsync(Smith, x + 1, y, StructureKind.WoodDoor)).ConfigureAwait(true);
            Step(5 * TickRate);
            world.Chunks.Buildings.ForcePlaceStructure(x, y - 1, StructureKind.WoodDoor);
            now("door", world.TryToggleDoor(Smith, x, y - 1));
            await this.QueuedAsync(Step, "queued door", world.SubmitToggleDoorAsync(Smith, x, y - 1)).ConfigureAwait(true);
            now("door", world.TryToggleDoor(Smith, x, y));
            now("place batch", world.TryPlaceStructureBatch(Smith, [(x, y + 1), (x + 1, y + 1), (x + 2, y + 1), (x + 60, y)], StructureKind.WoodFloor));
            Step(8 * TickRate);
            await this.QueuedAsync(Step, "queued batch", world.SubmitPlaceStructureBatchAsync(Smith, [(x + 2, y), (x + 2, y - 1)], StructureKind.WoodWall)).ConfigureAwait(true);
            Step(8 * TickRate);
            now("repair structure", world.TryRepairStructure(Smith, x, y));
            this.Sink.Note("monster damage", world.Building.DamageStructureFromMonster(x, y, 40f));
            Step(5);
            now("repair structure", world.TryRepairStructure(Smith, x, y));
            Step(3 * TickRate);
            this.Sink.Note("monster damage", world.Building.DamageStructureFromMonster(x, y, 40f));
            await this.QueuedAsync(Step, "queued repair structure", world.SubmitRepairStructureAsync(Smith, x, y)).ConfigureAwait(true);
            Step(3 * TickRate);
            now("no roof", world.TryToggleNoRoof(Smith, x, y + 1, noRoof: true));
            await this.QueuedAsync(Step, "queued no roof", world.SubmitToggleNoRoofAsync(Smith, x, y + 1, noRoof: false)).ConfigureAwait(true);
            this.Sink.Note($"permission {world.TryUpdateBuildPermission(Smith, "Onlooker", allow: true)}");
            await this.QueuedAsync(Step, "queued permission", world.SubmitBuildPermissionUpdateAsync(Smith, "Onlooker", allow: false)).ConfigureAwait(true);
            now("demolish", world.TryDemolishStructure(Smith, x + 2, y));
            Step(5 * TickRate);
            await this.QueuedAsync(Step, "queued demolish", world.SubmitDemolishStructureAsync(Smith, x + 2, y - 1)).ConfigureAwait(true);
            Step(5 * TickRate);
            now("uninstall", world.TryUninstallStructure(Smith, standX - 1, standY + 1));
            now("uninstall", world.TryUninstallStructure(Smith, standX - 2, standY + 1));
            await this.QueuedAsync(Step, "queued uninstall", world.SubmitUninstallStructureAsync(Smith, standX - 1, standY)).ConfigureAwait(true);

            // A placeable kit in hand plants and places through the primary action.
            ushort sapling = this.Bag(world, Smith).FirstOrDefault(s => s.Slot.ItemId == Id("sapling")).SlotIndex;
            this.Sink.Note("move", world.TryMoveInventorySlot(Smith, sapling, 3));
            this.Sink.Note("select", world.TrySelectHotbarSlot(Smith, 3));
            this.Sink.Note("plant", world.EnqueueAttackInput(Smith, 0UL, stand + new Vector2(-64f, -64f), 0));
            Step(TickRate);

            // Harvest: the nearest trees and stones, by the key and by a swing.
            this.Sink.Note("select", world.TrySelectHotbarSlot(Smith, 2));
            int harvested = 0;
            for (int radius = 2; radius < 90 && harvested < 4; radius++)
            {
                for (int tx = standX - radius; tx <= standX + radius && harvested < 4; tx++)
                {
                    int ty = standY + radius;
                    if (!world.Chunks.TryGetPropAt(tx, ty, out MapProp prop) || prop.Type == MapPropKind.None || !prop.Destructibility.IsDestructible)
                    {
                        continue;
                    }

                    harvested++;
                    Move(world, State(world, Smith).Entity, new Vector2((tx + 0.5f) * 32f, (ty - 1.5f) * 32f));
                    Step(TickRate);
                    now("harvest", world.TryHarvestProp(Smith, tx, ty));
                    Step(2 * TickRate);
                    await this.QueuedAsync(Step, "queued harvest", world.SubmitHarvestPropAsync(Smith, tx, ty)).ConfigureAwait(true);
                    for (int swing = 0; swing < 30; swing++)
                    {
                        this.Sink.Note("swing", world.EnqueueAttackInput(Smith, 0UL, new Vector2((tx + 0.5f) * 32f, (ty + 0.5f) * 32f), 0));
                        Step(20);
                    }
                }
            }

            now("harvest", world.TryHarvestProp(Smith, standX + 500, standY));
            Move(world, State(world, Smith).Entity, stand);
            Step(5);
            int cx = (int)MathF.Floor(standX / 32f);
            int cy = (int)MathF.Floor(standY / 32f);
            this.Sink.Note("chunk", world.ChunkDeltas.TryCreateChunkDeltaPacket(Smith, cx, cy, 0U, out MapChunkDelta? packet), packet?.Revision);
            packet?.Dispose();
            this.Sink.Note("chunk far", world.ChunkDeltas.TryCreateChunkDeltaPacket(Smith, cx + 40, cy, 0U, out MapChunkDelta? far));
            far?.Dispose();
        }

        // ---- town: a blacksmith repairs, and building is refused --------------------------------------------------

        private async Task PlaySmithAsync()
        {
            const ulong Hero = 51UL;
            WorldDirectory directory = this.Directory(out _, out _);
            _ = directory.TryGetWorld("skyhaven", out AuthoritativeWorld? found);
            AuthoritativeWorld town = found!;

            void Step(int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    _clock.Tick();
                    directory.StepFixedTick();
                    this.Ticks++;
                }
            }

            this.Sink.Note("enter", directory.TryEnterWorld(Hero, this.Crafter(
                "Patron", "skyhaven", new Vector2(16f, 80f), (0, Item("emberite_saber", wear: 0.3f)), (9, Item("emberite_ingot", 50)), (10, Item("iron_ingot", 50)))));
            Step(TickRate);
            foreach (KeyValuePair<ulong, NpcActorProfile> npc in Actors(town).Where(a => a.Value.Kind == Carbon.Contracts.Entities.EntityKind.Npc).OrderBy(a => a.Key).ToArray())
            {
                Move(town, State(town, Hero).Entity, NpcPosition(town, npc.Key));
                WorldMutationOutcome repair = town.TryRepairItem(Hero, 0, (ushort)Id("emberite_saber"), 1, RepairVenue.Blacksmith);
                this.Sink.Note($"repair {repair.Status}", repair);
                if (repair.Status == OpStatus.Ok)
                {
                    break;
                }
            }

            Did(town.TryPlaceStructure(Hero, 1, 1, StructureKind.WoodFloor));
            void Did(WorldMutationOutcome outcome) => this.Sink.Note($"town build {outcome.Status}");
            Step(2);
            this.Sink.Note("leave", directory.LeaveWorld(Hero));
            await directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
            this.NoteSaved();
        }
    }
}
