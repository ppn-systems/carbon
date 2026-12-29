// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Admin;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks.Places;
using Carbon.Progression.Actors;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A lighthouse in a real world: the old angler on its pier and what is traded with him (ADR-210 D5).</summary>
public sealed class LighthouseWorldTests
{
    private const ulong Conn = JourneyWorlds.Conn;
    private const ushort Oarfish = 506;
    private const ushort OldBoot = 545;
    private const ushort WormBait = 550;

    [Fact]
    public async Task Angler_FromEveryPlankBesideHim_Trades()
    {
        (JourneyWorlds worlds, LighthousePlan plan) = await ArriveAsync().ConfigureAwait(true);
        ulong angler = Anglers(worlds).Should().ContainSingle().Which;
        (int ax, int ay) = plan.Angler;
        Piece(worlds, ax, ay).Type.Should().Be(StructureKind.PierDeck, "he stands on the planks");

        int planks = 0;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || !worlds.World.Chunks.Buildings.TryGetStructure(ax + dx, ay + dy, out StructureTile tile) ||
                    tile.Type != StructureKind.PierDeck)
                {
                    continue;
                }

                planks++;
                worlds.StandOn(ax + dx, ay + dy);
                (await OpenAsync(worlds, angler).ConfigureAwait(true)).Should().Be(OpStatus.Ok, "from {0},{1} off him", dx, dy);
            }
        }

        planks.Should().BeGreaterThanOrEqualTo(6, "there is a way round him");
    }

    [Fact]
    public async Task Angler_BuysTheCatchAndSellsBait()
    {
        (JourneyWorlds worlds, LighthousePlan plan) = await ArriveAsync().ConfigureAwait(true);
        ulong angler = Anglers(worlds).Single();
        (int ax, int ay) = plan.Angler;
        worlds.StandOn(ax - 1, ay);
        worlds.Hero.Inventory.SetSlot(10, new ItemSlot(Oarfish, 1));
        worlds.Hero.Inventory.SetSlot(11, new ItemSlot(OldBoot, 2));
        (await OpenAsync(worlds, angler).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
        long before = worlds.Hero.Wallet.GetBalance(CurrencyKind.Gold);

        ValueTask<WorldMutationOutcome> sell = worlds.World.Trade.SubmitTraderSellBatchAsync(Conn, angler, [10, 11], [Oarfish, OldBoot], [1, 2], 8L);
        Step(worlds, 1);
        (await sell.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        // 6 for the fish of the deep, 1 for each piece of rubbish.
        worlds.Hero.Wallet.GetBalance(CurrencyKind.Gold).Should().Be(before + 8);
        worlds.Hero.Inventory.CountItem(Oarfish).Should().Be(0);

        TraderStockSnapshot stock = worlds.Sink.TraderStocks.Last(sent => sent.ConnectionId == Conn).Stock;
        int slot = stock.ItemIds.Span.IndexOf(WormBait);
        slot.Should().BeGreaterThanOrEqualTo(0, "he sells bait");
        long price = stock.UnitPrices.Span[slot];
        price.Should().BeInRange(1L, before + 8);

        ValueTask<WorldMutationOutcome> buy =
            worlds.World.Trade.SubmitTraderBuyBatchAsync(Conn, angler, stock.Epoch, [(byte)slot], [WormBait], [1], price);
        Step(worlds, 1);
        (await buy.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);

        worlds.Hero.Wallet.GetBalance(CurrencyKind.Gold).Should().Be(before + 8 - price);
        worlds.Hero.Inventory.CountItem(WormBait).Should().Be(1);
    }

    [Fact]
    public async Task Angler_WhenHisPierIsLeftAndComeBackTo_IsThereOnceAndTrades()
    {
        (JourneyWorlds worlds, LighthousePlan plan) = await ArriveAsync().ConfigureAwait(true);
        (int cx, int cy) = (Chunk2D.ToChunkCoord(plan.FootX), Chunk2D.ToChunkCoord(plan.FootY));

        worlds.StandOn(plan.FootX + 2000, plan.FootY);
        Step(worlds, 90);
        worlds.World.Chunks.Chunks.TryGet(cx, cy, out _).Should().BeFalse("the pier's ground was let go");
        (int ax, int ay) = plan.Angler;
        worlds.StandOn(ax - 1, ay);
        Step(worlds, 90);

        ulong angler = Anglers(worlds).Should().ContainSingle().Which;
        (await OpenAsync(worlds, angler).ConfigureAwait(true)).Should().Be(OpStatus.Ok);
    }

    [Fact]
    public void Locate_OfALighthouse_AnswersTheNearestOne()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        generator.Places[1].TryFindNearest(0, 0, 4, out PlaceSite site).Should().BeTrue();

        WorldAdminOutcome outcome = WorldLandmarkLocator.LocateTarget(generator, "lighthouse", 0, 0);

        outcome.Should().Be(new WorldAdminOutcome(
            OpStatus.Ok, nameof(PlaceKind.Lighthouse), $"{site.TileX}", $"{site.TileY}",
            $"{(int)MathF.Round(MathF.Sqrt(((float)site.TileX * site.TileX) + ((float)site.TileY * site.TileY)))}"));
    }

    private static async Task<(JourneyWorlds Worlds, LighthousePlan Plan)> ArriveAsync()
    {
        GameEconomy economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);
        JourneyWorlds worlds = await JourneyWorlds.StartAsync(configure: dependencies => dependencies with { Economy = economy })
            .ConfigureAwait(true);
        PlaceSites lighthouses = ((IPlaceWorld)worlds.World.Chunks.Generator).Places[1];
        (int sx, int sy) = worlds.World.Chunks.SpawnTile;
        lighthouses.TryFindNearest(sx, sy, 4, out PlaceSite site).Should().BeTrue();
        LighthousePlan plan = LighthouseSites.PlanOf(in site);
        (int ax, int ay) = plan.Angler;
        worlds.StandOn(ax - 1, ay);
        Step(worlds, 4);
        return (worlds, plan);
    }

    private static async Task<OpStatus> OpenAsync(JourneyWorlds worlds, ulong trader)
    {
        ValueTask<WorldMutationOutcome> open = worlds.World.Trade.SubmitTraderOpenAsync(Conn, trader);
        Step(worlds, 1);
        return (await open.ConfigureAwait(true)).Status;
    }

    private static List<ulong> Anglers(JourneyWorlds worlds) =>
    [
        .. worlds.Sink.Spawns.Select(spawn => spawn.Snapshot)
            .Where(snapshot => snapshot.Kind == EntityKind.Npc && snapshot.ArchetypeId == WorldActorCatalog.OldAngler)
            .Select(snapshot => snapshot.NetworkId).Distinct(),
    ];

    private static StructureTile Piece(JourneyWorlds worlds, int x, int y)
    {
        worlds.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile).Should().BeTrue();
        return tile;
    }

    private static void Step(JourneyWorlds worlds, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            worlds.Directory.StepFixedTick();
        }
    }
}
