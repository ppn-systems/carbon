// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Items.Crafting.C2S;
using Carbon.Contracts.Items.Creative;
using Carbon.Contracts.Items.Creative.C2S;
using Carbon.Contracts.Items.Inventory.C2S;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>
/// The nine requests of the bag, each once accepted and once held back by the client, with what the server got
/// (prompt 315). A packet that was held back would show up before the next accepted one: the link keeps the order.
/// </summary>
[Collection(LiveHostGroup.Name)]
public sealed class BagRequestsLiveTests
{
    private readonly List<string> _asked = [];
    private readonly ConcurrentQueue<string> _got = new();

    [Fact]
    public async Task EveryRequestOfTheBag_IsSentOrHeldBackAsBefore()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint ore = live.Item("copper_ore");
            uint sword = live.Item("wood_sword");
            uint log = live.Item("wood_log");
            (int x, int y) = live.SpawnTile(LiveWorld.Skyhaven);
            LiveHeroClient hero = await live.JoinAsync("alice", new HeroSeed
            {
                Tile = (x, y),
                Bag = bag =>
                {
                    bag.SetSlot(0, new ItemSlot(ore, 10));
                    bag.SetSlot(1, new ItemSlot(sword, 1, InstanceId: 1, Durability: 40f));
                    bag.SetSlot(9, new ItemSlot(log, 20));
                },
            }).ConfigureAwait(true);
            LiveHeroClient creator = await live.JoinAsync("bea", new HeroSeed { Tile = (x, y), Traits = CharacterTraits.CreativeMode })
                .ConfigureAwait(true);
            await live.UntilAsync(() => hero.Count(ore) == 10, "the bag arrived").ConfigureAwait(true);
            live.World(LiveWorld.Skyhaven).ItemRules.RecipeCatalog.TryGetByCode("wood_plank", out CraftingRecipe? planks).Should().BeTrue();
            this.Listen(live);

            await this.AskAsync(live, "select 2", () => { hero.Client.Bag.SelectHotbarSlot(2); return true; }, 1).ConfigureAwait(true);
            this.Held("select 9", () => { hero.Client.Bag.SelectHotbarSlot(9); return false; });
            await this.AskAsync(live, "move 0 to 10", () => hero.Client.Bag.TryMoveInventorySlot(0, 10), 1).ConfigureAwait(true);
            await live.UntilAsync(() => hero.SlotOf(ore) == 10, "the move came back").ConfigureAwait(true);
            this.Held("move of an empty slot", () => hero.Client.Bag.TryMoveInventorySlot(20, 21));
            await this.AskAsync(live, "quick move 9", () => hero.Client.Bag.TryQuickMoveInventorySlot(9), 1).ConfigureAwait(true);
            await live.UntilAsync(() => hero.SlotOf(log) == 0, "the quick move came back").ConfigureAwait(true);
            this.Held("quick move of an empty slot", () => hero.Client.Bag.TryQuickMoveInventorySlot(30));
            await this.AskAsync(live, "split 10", () => hero.Client.Bag.TrySplitInventorySlot(10, 4), 1).ConfigureAwait(true);
            await live.UntilAsync(() => hero.Client.GetInventorySlot(10).Quantity == 6, "the split came back").ConfigureAwait(true);
            this.Held("split of a sword", () => hero.Client.Bag.TrySplitInventorySlot(1, 1));
            await this.AskAsync(live, "drop 10", () => hero.Client.Bag.TryDropInventoryItem(10, 2), 1).ConfigureAwait(true);
            this.Held("drop of an empty slot", () => hero.Client.Bag.TryDropInventoryItem(30, 1));
            await this.AskAsync(live, "sort", hero.Client.Bag.TrySortInventory, 1).ConfigureAwait(true);
            await this.AskAsync(live, "destroy 1", () => hero.Client.Bag.TryDestroyInventoryItem(1, 0), 1).ConfigureAwait(true);
            this.Held("destroy of an empty slot", () => hero.Client.Bag.TryDestroyInventoryItem(30, 1));
            await this.AskAsync(live, "craft planks", () => hero.Client.Bag.TryCraftRecipe((ushort)planks!.Id), 1).ConfigureAwait(true);
            this.Held("craft of an unknown recipe", () => hero.Client.Bag.TryCraftRecipe(9999));
            this.Held("craft of none", () => hero.Client.Bag.TryCraftRecipe((ushort)planks!.Id, 0));
            await this.AskAsync(
                live, "creative add", () => creator.Client.Bag.TryCreativeSpawnItem((ushort)log, 1, 0, CreativeInventoryOp.AddToBag), 1)
                .ConfigureAwait(true);
            this.Held("creative without the trait", () => hero.Client.Bag.TryCreativeSpawnItem((ushort)log, 1, 0, CreativeInventoryOp.AddToBag));

            MultiplayerSession device = await live.SignInAgainAsync(0).ConfigureAwait(true);
            this.Held("move outside the world", () => device.Bag.TryMoveInventorySlot(0, 1));
            this.Held("quick move outside the world", () => device.Bag.TryQuickMoveInventorySlot(0));
            this.Held("split outside the world", () => device.Bag.TrySplitInventorySlot(0, 1));
            this.Held("drop outside the world", () => device.Bag.TryDropInventoryItem(0, 1));
            this.Held("sort outside the world", device.Bag.TrySortInventory);
            this.Held("destroy outside the world", () => device.Bag.TryDestroyInventoryItem(0, 1));
            this.Held("creative outside the world", () => device.Bag.TryCreativeSpawnItem((ushort)log, 1, 0, CreativeInventoryOp.AddToBag));
            this.Held("craft outside the world", () => device.Bag.TryCraftRecipe((ushort)planks!.Id));
            await this.AskAsync(live, "sort at the end", creator.Client.Bag.TrySortInventory, 1).ConfigureAwait(true);

            _asked.Should().Equal(
                "select 2: sent",
                "select 9: held",
                "move 0 to 10: sent",
                "move of an empty slot: held",
                "quick move 9: sent",
                "quick move of an empty slot: held",
                "split 10: sent",
                "split of a sword: held",
                "drop 10: sent",
                "drop of an empty slot: held",
                "sort: sent",
                "destroy 1: sent",
                "destroy of an empty slot: held",
                "craft planks: sent",
                "craft of an unknown recipe: held",
                "craft of none: held",
                "creative add: sent",
                "creative without the trait: held",
                "move outside the world: held",
                "quick move outside the world: held",
                "split outside the world: held",
                "drop outside the world: held",
                "sort outside the world: held",
                "destroy outside the world: held",
                "creative outside the world: held",
                "craft outside the world: held",
                "sort at the end: sent");
            _got.Should().Equal(
                "SelectHotbarSlot SlotIndex=2",
                $"MoveInventorySlot FromSlot=0 ToSlot=10 ExpectedItemId={ore} SequenceId=1",
                $"MoveInventorySlot FromSlot=9 ToSlot=0 ExpectedItemId={log} SequenceId=2",
                $"SplitInventorySlot FromSlot=10 ToSlot=9 Quantity=4 ExpectedItemId={ore} SequenceId=3",
                $"DropInventoryItem SlotIndex=10 Quantity=2 ExpectedItemId={ore} SequenceId=4",
                "SortInventory SequenceId=5",
                $"DestroyInventoryItem SlotIndex=1 Quantity=0 ExpectedItemId={sword} SequenceId=6",
                $"CraftItem RecipeId={planks!.Id} Quantity=1",
                $"CreativeSpawnItem ItemId={log} Quantity=1 TargetSlot=0 Operation=AddToBag",
                "SortInventory SequenceId=1");
        }
    }

    private void Listen(LiveWorld live) =>
        live.Server.Sent.Arrives = context =>
        {
            object packet = context.Packet;
            Type type = packet.GetType();
            if (type.Assembly == typeof(SortInventory).Assembly && type.Namespace!.EndsWith(".C2S", StringComparison.Ordinal))
            {
                IEnumerable<string> members = type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                    .Where(static p => p.Name is not ("StaticOpCode" or "Header" or "Length"))
                    .OrderBy(static p => p.MetadataToken)
                    .Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Name}={p.GetValue(packet)}"));
                // The number of an item request travels in the packet's header.
                ushort number = context.Packet.Header.SequenceId;
                IEnumerable<string> numbered = type == typeof(SelectHotbarSlot) || type == typeof(CraftItem) || type == typeof(CreativeSpawnItem)
                    ? members
                    : members.Append(string.Create(CultureInfo.InvariantCulture, $"SequenceId={number}"));
                _got.Enqueue(string.Join(' ', numbered.Prepend(type.Name)));
            }

            return ValueTask.CompletedTask;
        };

    private void Held(string what, Func<bool> ask) => _asked.Add(what + (ask() ? ": sent" : ": held"));

    private async Task AskAsync(LiveWorld live, string what, Func<bool> ask, int packets)
    {
        int before = _got.Count;
        this.Held(what, ask);
        await live.UntilAsync(() => _got.Count >= before + packets, $"the server got {what}").ConfigureAwait(true);
    }
}
