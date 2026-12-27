// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Crafting.C2S;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>What one real client crafts and throws down, another sees.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class CraftLiveTests
{
    [Fact]
    public async Task Craft_WithOnlyAnEnchantedLantern_TheServerRefusesAndTheClientSaysWhy()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint lantern = live.Item("iron_lantern");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            live.Place(LiveWorld.Overworld, x + 1, y, StructureKind.AlchemyBench);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                // The station fee is paid, so only the lantern can refuse.
                Gold = 100_000,
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(lantern, 1, Enchantments: new ItemEnchantments(0x0101UL, 1)));
                    bag.SetSlot(1, new ItemSlot(live.Item("ectoplasm"), 2));
                    bag.SetSlot(2, new ItemSlot(live.Item("mana_crystal"), 2));
                },
            }).ConfigureAwait(true);
            live.World(LiveWorld.Overworld).ItemRules.RecipeCatalog.TryGetByCode("craft_soul_lantern", out CraftingRecipe? recipe).Should().BeTrue();

            alice.Client.Bag.TryCraftRecipe((ushort)recipe!.Id).Should().BeTrue("the server alone says whether the materials suffice");
            HudNotice missing = HudNotice.Warning(GameText.Get("refusal.craft.conflict"));
            await live.UntilAsync(() => alice.Notices.Contains(missing), "the craft is refused out loud").ConfigureAwait(true);
            alice.Count(lantern).Should().Be(1);
        }
    }

    [Fact]
    public async Task Craft_FromAChestAlone_TheRequestIsSentAndTheServerCrafts()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            uint plank = live.Item("wood_plank");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            live.Place(LiveWorld.Overworld, x + 1, y, StructureKind.WoodChest);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag => bag.SetSlot(0, new ItemSlot(log, 3)),
            }).ConfigureAwait(true);
            alice.Client.Storage.TryOpen(x + 1, y).Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Storage.Active is not null, "the chest is open").ConfigureAwait(true);
            alice.Client.Storage.TryPut(0, 0, 3, (ushort)log).Should().BeTrue();
            await live.UntilAsync(() => alice.Count(log) == 0 && alice.Client.Storage.Active?.Slots[0].Quantity == 3, "the logs are in the chest").ConfigureAwait(true);
            alice.Client.Storage.Close();
            live.World(LiveWorld.Overworld).ItemRules.RecipeCatalog.TryGetByCode("wood_plank", out CraftingRecipe? planks).Should().BeTrue();

            alice.Client.Bag.TryCraftRecipe((ushort)planks!.Id).Should().BeTrue();

            await live.UntilAsync(() => alice.Count(plank) > 0, "the planks come from the chest's logs").ConfigureAwait(true);
            live.ShouldHaveSent(typeof(CraftItem));
        }
    }

    [Fact]
    public async Task Craft_TheOtherClientSeesWhatWasMade_AndABenchRecipeIsRefusedWithoutOne()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            uint plank = live.Item("wood_plank");
            (int x, int y) = live.SpawnTile(LiveWorld.Overworld);
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed
            {
                WorldId = LiveWorld.Overworld,
                Tile = (x, y),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(log, 3));
                    bag.SetSlot(1, new ItemSlot(live.Item("stone_chunk"), 10));
                    bag.SetSlot(2, new ItemSlot(live.Item("rope"), 2));
                    bag.SetSlot(3, new ItemSlot(plank, 5));
                },
            }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = (x + 1, y) }).ConfigureAwait(true);
            RecipeCatalog recipes = live.World(LiveWorld.Overworld).ItemRules.RecipeCatalog;
            recipes.TryGetByCode("wood_plank", out CraftingRecipe? planks).Should().BeTrue();
            recipes.TryGetByCode("stone_pickaxe", out CraftingRecipe? pickaxe).Should().BeTrue();

            alice.Client.Bag.TryCraftRecipe((ushort)pickaxe!.Id).Should().BeTrue();
            HudNotice noBench = HudNotice.Warning(GameText.Get("refusal.craft.out_of_range"));
            await live.UntilAsync(() => alice.Notices.Contains(noBench), "the bench recipe is refused").ConfigureAwait(true);
            alice.Count(plank).Should().Be(5);

            alice.Client.Bag.TryCraftRecipe((ushort)planks!.Id, 3).Should().BeTrue();
            await live.UntilAsync(() => alice.Count(plank) == 11 && alice.Count(log) == 0, "alice has the planks").ConfigureAwait(true);

            alice.Client.Bag.TryDropInventoryItem(alice.SlotOf(plank), 5).Should().BeTrue();
            await live.UntilAsync(() => bob.Client.RemoteEntities.Any(e => e.Kind == EntityKind.LootDrop && e.ArchetypeId == plank), "bob sees the planks on the ground").ConfigureAwait(true);
            RemoteEntityView drop = bob.Client.RemoteEntities.Single(e => e.Kind == EntityKind.LootDrop);
            (drop.LootCount, drop.IsLootLocked).Should().Be((5, true), "what a player throws stays theirs for a while (economy.json)");
            alice.Count(plank).Should().Be(6);

            live.ShouldHaveSent(typeof(CraftItem), typeof(DropInventoryItem));
        }
    }
}
