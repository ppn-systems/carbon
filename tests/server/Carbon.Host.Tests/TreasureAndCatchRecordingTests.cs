// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using static Carbon.Testing.TestWorld;

namespace Carbon.Host.Tests;

/// <summary>
/// Catches, broken casts, hunts and the rolls for maps, with every packet and, after each step, the hunt's row, the bag and
/// the ground, recorded before fishing and treasure were split into parts. A difference is a change of behaviour.
/// After an intended change of shipped numbers, record anew: copy the file a failing case names over the one in Recordings/.
/// </summary>
public sealed partial class TreasureAndCatchRecordingTests
{
    private const ulong Conn = 71UL;
    private const ulong PartnerConn = 72UL;
    private const int DigTicks = 6 * TickRate;

    private static readonly string s_configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;

    [Fact]
    public async Task Catches_InRainAndIntoAFullBag_AreThoseRecorded()
    {
        StringBuilder text = new();
        foreach (bool roofed in new[] { false, true })
        {
            Scene s = new(text, rain: true);
            if (roofed)
            {
                s.BuildRoom();
            }

            text.Append(CultureInfo.InvariantCulture, $"# rain, roofed={s.World.Chunks.Buildings.Roofs.IsRoofedAt(s.StandX, s.StandY)}\n");
            for (int round = 0; round < 3; round++)
            {
                s.Note($"cast {s.Cast()}");
                await s.StepToBiteAsync().ConfigureAwait(true);
                s.Note($"reel {s.World.TryFishingReel(Conn)}");
                await s.LandAsync().ConfigureAwait(true);
                await s.StepAsync(1, "caught").ConfigureAwait(true);
            }
        }

        Scene full = new(text, fillBag: true);
        text.Append("# a full bag\n");
        for (int round = 0; round < 3; round++)
        {
            full.Note($"cast {full.Cast()}");
            await full.StepToBiteAsync().ConfigureAwait(true);
            full.Note($"reel {full.World.TryFishingReel(Conn)}");
            await full.LandAsync().ConfigureAwait(true);
            await full.StepAsync(1, "caught").ConfigureAwait(true);
        }

        Verify("catches", text);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("hotbar")]
    [InlineData("rod_moved")]
    [InlineData("hit")]
    [InlineData("death")]
    [InlineData("leave")]
    [InlineData("trade")]
    [InlineData("missed")]
    [InlineData("reel_early")]
    public async Task Casts_BrokenOff_AreThoseRecorded(string cause)
    {
        StringBuilder text = new();
        Scene s = new(text, partner: cause == "trade");
        s.Note($"cast {s.Cast()}");
        await s.StepAsync(5, "waiting").ConfigureAwait(true);
        switch (cause)
        {
            case "move":
                s.Move(s.Stand + new Vector2(0f, 2f));
                await s.StepAsync(1, "nudged by the drift allowed").ConfigureAwait(true);
                s.Move(s.Stand + new Vector2(0f, 2.5f));
                break;
            case "hotbar":
                s.Note($"select {s.World.TrySelectHotbarSlot(Conn, 1)}");
                break;
            case "rod_moved":
                s.Note($"move {s.World.TryMoveInventorySlot(Conn, 0, 20, s.RodId)}");
                break;
            case "hit":
                s.SetHealth(99f);
                s.Note($"reel before the tick saw it {s.World.TryFishingReel(Conn)}");
                break;
            case "death":
                s.Hero.IsDead = true;
                break;
            case "leave":
                s.Note($"leave {s.World.LeaveWorld(Conn)}");
                break;
            case "trade":
                s.OpenTrade();
                break;
            case "reel_early":
                s.Note($"reel {s.World.TryFishingReel(Conn)}");
                break;
            default:
                await s.StepToBiteAsync().ConfigureAwait(true);
                await s.StepAsync(50, "the window").ConfigureAwait(true);
                break;
        }

        await s.StepAsync(1, "broken").ConfigureAwait(true);
        await s.StepAsync(13 * TickRate, "after").ConfigureAwait(true);
        s.Note($"reel {s.World.TryFishingReel(Conn)}");
        Verify($"casts-{cause}", text);
    }

    [Fact]
    public async Task Hunts_LeftWhileStudyingOrDigging_AreThoseRecorded()
    {
        StringBuilder text = new();
        Scene studying = new(text);
        text.Append("# leaves while the map is studied\n");
        await studying.UseMapAsync().ConfigureAwait(true);
        await studying.LeaveAndReturnAsync().ConfigureAwait(true);
        await studying.StepAsync(3 * TickRate, "back").ConfigureAwait(true);

        text.Append("# dig broken by leaving\n");
        Scene leaving = new(text);
        await leaving.StartHuntAsync().ConfigureAwait(true);
        leaving.StandFromTreasure(20f);
        await leaving.StepAsync(2, "stands far").ConfigureAwait(true);
        leaving.Note($"dig {leaving.Dig()}");
        await leaving.StepAsync(DigTicks / 4, "digging").ConfigureAwait(true);
        await leaving.LeaveAndReturnAsync().ConfigureAwait(true);
        await leaving.StepAsync(DigTicks, "after").ConfigureAwait(true);

        text.Append("# dig broken by death\n");
        Scene dying = new(text);
        await dying.StartHuntAsync().ConfigureAwait(true);
        dying.StandFromTreasure(10f);
        await dying.StepAsync(2, "stands near").ConfigureAwait(true);
        dying.Note($"dig {dying.Dig()}");
        await dying.StepAsync(DigTicks / 4, "digging").ConfigureAwait(true);
        dying.Hero.IsDead = true;
        await dying.StepAsync(2, "dead").ConfigureAwait(true);
        dying.Note($"dig {dying.Dig()}");

        text.Append("# answers by distance\n");
        Scene far = new(text);
        await far.StartHuntAsync().ConfigureAwait(true);
        foreach (float tiles in new[] { 40f, 10f, 3f })
        {
            far.StandFromTreasure(tiles);
            await far.StepAsync(2, "stands").ConfigureAwait(true);
            far.Note($"dig {far.Dig()}");
            await far.StepAsync(DigTicks + 1, $"dug {tiles} tiles away").ConfigureAwait(true);
        }

        far.Note($"give up {far.World.TryTreasureAction(Conn, WorldAsks.Treasure.GiveUp)}");
        await far.StepAsync(1, "given up").ConfigureAwait(true);
        await far.FlushAsync("flushed").ConfigureAwait(true);
        Verify("hunts-left", text);
    }

    [Fact]
    public async Task Guards_WhenTheOwnerDiesOrLeaves_AreThoseRecorded()
    {
        StringBuilder text = new();
        Scene s = new(text);
        await s.StartHuntAsync().ConfigureAwait(true);
        await s.RaiseGuardsAsync().ConfigureAwait(true);
        await s.StepAsync(1, "guards").ConfigureAwait(true);
        s.Hero.IsDead = true;
        await s.StepAsync(2, "dies").ConfigureAwait(true);
        s.Hero.IsDead = false;
        s.SetHealth(100f);
        await s.RaiseGuardsAsync().ConfigureAwait(true);
        s.Move(s.Position + new Vector2(200f * 32f, 0f)); // out of the guards' reach, so the fight ends
        await s.LeaveAndReturnAsync().ConfigureAwait(true);
        await s.StepAsync(2, "returned").ConfigureAwait(true);
        await s.RaiseGuardsAsync().ConfigureAwait(true);
        await s.StepAsync(1, "guards again").ConfigureAwait(true);
        Verify("guards", text);
    }

    [Fact]
    public async Task Wins_WhileTheBagIsHeldOrTheStoreFails_AreThoseRecorded()
    {
        StringBuilder text = new();
        Scene held = new(text);
        text.Append("# won while a commit holds the bag\n");
        await held.StartHuntAsync().ConfigureAwait(true);
        await held.RaiseGuardsAsync().ConfigureAwait(true);
        held.World.SaveHolds.Hold(held.CharacterId);
        held.KillGuards();
        await held.StepAsync(2, "guards down").ConfigureAwait(true);
        await held.FlushAsync("flushed").ConfigureAwait(true);
        await held.StepAsync(2, "nothing paid").ConfigureAwait(true);
        held.World.SaveHolds.Release(held.CharacterId);
        await held.StepAsync(1, "commit over").ConfigureAwait(true);
        await held.FlushAsync("flushed").ConfigureAwait(true);
        await held.StepAsync(2, "paid").ConfigureAwait(true);

        text.Append("# won while the store fails once\n");
        Scene failing = new(text);
        await failing.StartHuntAsync().ConfigureAwait(true);
        await failing.FlushAsync("hunt stored").ConfigureAwait(true);
        await failing.RaiseGuardsAsync().ConfigureAwait(true);
        failing.Store.FailNextDelete = true;
        failing.KillGuards();
        await failing.StepAsync(1, "won").ConfigureAwait(true);
        await Eventually.UntilAsync(() => failing.Store.Failures == 1, "the flush of the win met the failing store").ConfigureAwait(true);
        await failing.StepAsync(2, "not stored, so not paid").ConfigureAwait(true);
        await failing.FlushAsync("flushed").ConfigureAwait(true);
        await failing.StepAsync(2, "paid").ConfigureAwait(true);
        Verify("wins", text);
    }

    [Fact]
    public async Task Maps_FromAKillACatchAndACryptChest_AreThoseRecorded()
    {
        StringBuilder text = new();
        Scene s = new(text, mapChance: 0.5f);
        for (int i = 0; i < 6; i++)
        {
            int x = s.StandX - 3 - i;
            s.World.Chunks.LayTile(x, s.StandY, Scene.Ground(water: false));
            s.World.CryptFill.SeedLocked(x, s.StandY);
            s.World.Chunks.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(s.StandY), out ChunkDelta? delta).Should().BeTrue();
            delta!.Contents.TryGetChest(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(s.StandY), out ChestState? chest).Should().BeTrue();
            text.Append(CultureInfo.InvariantCulture, $"chest {i}:");
            for (int slot = 0; slot < ChestState.SlotCount; slot++)
            {
                if (!chest!.GetSlot(slot).IsEmpty)
                {
                    text.Append(CultureInfo.InvariantCulture, $" {chest.GetSlot(slot).ItemId}x{chest.GetSlot(slot).Quantity}");
                }
            }

            text.Append('\n');
        }

        for (int i = 0; i < 6; i++)
        {
            s.Strike(s.SpawnMonster(i % 2 == 0 ? MonsterRank.Boss : MonsterRank.Elite));
            await s.StepAsync(20, "killed").ConfigureAwait(true);
        }

        for (int i = 0; i < 4; i++)
        {
            s.Move(s.Stand);
            s.Note($"cast {s.Cast()}");
            await s.StepToBiteAsync().ConfigureAwait(true);
            s.Note($"reel {s.World.TryFishingReel(Conn)}");
            await s.LandAsync().ConfigureAwait(true);
            await s.StepAsync(2, "caught").ConfigureAwait(true);
        }

        Verify("map-sources", text);
    }

    // The recording is read from the test's output.
    private static void Verify(string name, StringBuilder actual)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "treasure-" + name + ".txt");
        string expected = File.Exists(path) ? File.ReadAllText(path).ReplaceLineEndings("\n") : string.Empty;
        string now = actual.ToString();
        if (now != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), $"carbon-recording-treasure-{name}.txt");
            File.WriteAllText(written, now);
            now.Should().Be(expected, $"the behaviour recorded in Recordings/treasure-{name}.txt stays; what happens now is in {written}");
        }
    }
}
