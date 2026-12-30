// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Economy.Rules;
using Carbon.Handlers.Gates;
using Carbon.Host.Lifecycle;
using Carbon.Progression.Config;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Primitives;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>One life (ADR-202 D8–D12): the end is held whatever happens next, and who looks on touches nothing.</summary>
public sealed class OneLifeTests
{
    private const ulong Conn = 4_001UL;
    private const ulong Guest = 4_002UL;

    private static readonly WorldRules s_oneLife = new() { Difficulty = Difficulty.OneLife };

    // D10: the host is stopped right after the death, before any save, and the database alone is read.
    [Fact]
    public async Task Death_HostKilledBeforeAnySave_TheEndIsStoredAndNoLaterSaveTakesItBack()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        CharacterRecord alive = await StoredAsync(stores, "LOCAL", "Mortal").ConfigureAwait(true);
        AuthoritativeWorld world = World(new TestSinks(), stores.Characters);
        world.TryEnterWorld(Conn, alive).Status.Should().Be(OpStatus.Ok);

        await SlayAsync(world, Conn, "Mortal").ConfigureAwait(true);

        // The process is gone: nothing is flushed, a second server reads what is on disk.
        CharacterRecord stored = (await database.Characters.FindByIdAsync(alive.Id).ConfigureAwait(true))!;
        stored.IsLifeEnded.Should().BeTrue("the end is written before anything else of the death");
        stored.CurrentHealth.Should().Be(0f);

        // A save from before the death, arriving late, and a regular one of the living state.
        await database.Characters.SaveBatchAsync([alive]).ConfigureAwait(true);
        stored = (await database.Characters.FindByIdAsync(alive.Id).ConfigureAwait(true))!;
        stored.LifeEndedOnDay.Should().BeGreaterThan(0, "a regular save cannot clear the end");

        // A return: nothing heals them, and they come back looking on.
        AuthoritativeWorld again = World(new TestSinks(), stores.Characters);
        again.TryEnterWorld(Conn, stored).Status.Should().Be(OpStatus.Ok);
        ShouldLookOn(again, Conn);
    }

    [Fact]
    public async Task Death_TheEndIsStoredBeforeAnyoneIsToldOrAnythingElseIsSaved()
    {
        using CarbonDatabase stores = CarbonDatabase.CreateInMemory();
        DeathSinks sinks = new();
        List<LifeEnd> ends = [];
        (int Told, bool Saved) atTheWrite = default;
        AuthoritativeWorld world = null!;
        CharacterRecord mortal = Character("Mortal");
        _ = await stores.Characters.TryCreateAsync(mortal).ConfigureAwait(true);
        world = World(sinks, stores.Characters, life =>
        {
            atTheWrite = (
                sinks.Deaths.Count,
                world.TryGetPendingCharacterSnapshot(mortal.Id, out CharacterRecord? pending) && pending!.CurrentHealth <= 0f);
            ends.Add(life);
            return Task.CompletedTask;
        });
        world.TryEnterWorld(Conn, mortal).Status.Should().Be(OpStatus.Ok);

        await SlayAsync(world, Conn, "Mortal").ConfigureAwait(true);

        ends.Should().ContainSingle();
        atTheWrite.Should().Be((0, false), "the player is told and the body saved only after the end is on disk");
        sinks.Deaths.Should().ContainSingle().Which.EndedOnDay.Should().Be(ends[0].Day);
    }

    [Fact]
    public async Task Death_ThenQuit_ComesBackLookingOn()
    {
        using CarbonDatabase stores = CarbonDatabase.CreateInMemory();
        AuthoritativeWorld world = World(new TestSinks(), stores.Characters);
        CharacterRecord mortal = Character("Mortal");
        _ = await stores.Characters.TryCreateAsync(mortal).ConfigureAwait(true);
        world.TryEnterWorld(Conn, mortal).Status.Should().Be(OpStatus.Ok);
        await SlayAsync(world, Conn, "Mortal").ConfigureAwait(true);

        world.LeaveWorld(Conn).Should().BeTrue();
        world.Players.Count.Should().Be(0, "an onlooker leaves at once, however fresh the fight");
        world.TryGetPendingCharacterSnapshot(mortal.Id, out CharacterRecord? saved).Should().BeTrue();
        world.StepFixedTick();
        world.TryEnterWorld(Conn, saved!).Status.Should().Be(OpStatus.Ok);

        ShouldLookOn(world, Conn);
    }

    [Theory]
    [InlineData(RespawnMode.Sanctuary)]
    [InlineData(RespawnMode.InPlaceWithDiamond)]
    public async Task Respawn_AfterTheEnd_IsRefused(RespawnMode mode)
    {
        using CarbonDatabase stores = CarbonDatabase.CreateInMemory();
        AuthoritativeWorld world = World(new TestSinks(), stores.Characters);
        CharacterRecord mortal = Character("Mortal") with { Diamonds = 100L };
        _ = await stores.Characters.TryCreateAsync(mortal).ConfigureAwait(true);
        world.TryEnterWorld(Conn, mortal).Status.Should().Be(OpStatus.Ok);
        await SlayAsync(world, Conn, "Mortal").ConfigureAwait(true);

        ValueTask<WorldMutationOutcome> respawn = world.SubmitRespawnAsync(Conn, mode);
        world.StepFixedTick();

        (await respawn.ConfigureAwait(true)).Status.Should().Be(OpStatus.Forbidden);
        ShouldLookOn(world, Conn);
    }

    // The end is the character's: who else is in the world goes on, and only the owner's end ends the world.
    [Fact]
    public async Task GuestDies_TheOwnerPlaysOnAndTheWorldIsNotMarked()
    {
        using TestDatabase database = TestDatabase.Create();
        using CarbonDatabase stores = database.Open();
        CharacterRecord owner = await StoredAsync(stores, "LOCAL", "Owner").ConfigureAwait(true);
        CharacterRecord guest = await StoredAsync(stores, "FRIEND", "Guest").ConfigureAwait(true);
        string marker = Path.Combine(Path.GetTempPath(), $"carbon-end-{Guid.NewGuid():N}.ini");
        try
        {
            OwnerEnd ownerEnd = new(stores.Accounts, stores.Characters, marker, ProgressionConfig.LoadShippedDefaults().PowerRealms, NullLogger.Instance);
            AuthoritativeWorld world = World(new TestSinks(), stores.Characters, ownerEnd.TakeAsync);
            world.TryEnterWorld(Conn, owner).Status.Should().Be(OpStatus.Ok);
            world.TryEnterWorld(Guest, guest).Status.Should().Be(OpStatus.Ok);

            await SlayAsync(world, Guest, "Guest").ConfigureAwait(true);

            File.Exists(marker).Should().BeFalse("the world goes on for its owner");
            world.LivingCount.Should().Be(1);
            world.Players.TryGetByConnection(Conn, out PlayerState? living).Should().BeTrue();
            living!.IsSpectator.Should().BeFalse();
            world.Players.TryGetByConnection(Guest, out PlayerState? fallen).Should().BeTrue();
            fallen!.IsSpectator.Should().BeTrue();

            await SlayAsync(world, Conn, "Owner").ConfigureAwait(true);

            ownerEnd.HasEnded.Should().BeTrue();
            (await File.ReadAllTextAsync(marker).ConfigureAwait(true)).Should().Contain("day = ").And.Contain("realm = ");

            // A lost file is written again from the database when the world is next opened.
            File.Delete(marker);
            await ownerEnd.ReconcileAsync().ConfigureAwait(true);
            File.Exists(marker).Should().BeTrue();
        }
        finally
        {
            File.Delete(marker);
        }
    }

    [Fact]
    public async Task Onlooker_IsNotAmongTheLivingAndHoldsNothingUp()
    {
        using CarbonDatabase stores = CarbonDatabase.CreateInMemory();
        AuthoritativeWorld world = World(new TestSinks(), stores.Characters);
        CharacterRecord mortal = Character("Mortal");
        _ = await stores.Characters.TryCreateAsync(mortal).ConfigureAwait(true);
        world.TryEnterWorld(Conn, mortal).Status.Should().Be(OpStatus.Ok);
        await SlayAsync(world, Conn, "Mortal").ConfigureAwait(true);

        world.LivingCount.Should().Be(0);
        world.Players.Values.Should().BeEmpty("needs, weather, quests and monsters walk the living");
        world.Players.Count.Should().Be(1);
    }

    // Every command of the game is on one of the two lists, so a new one cannot be forgotten.
    [Fact]
    public void Commands_EveryOneIsEitherAllowedOrRefused()
    {
        ushort[] handled =
        [
            .. typeof(SpectatorGate).Assembly.GetTypes()
                .SelectMany(static t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                .SelectMany(static m => m.GetCustomAttributesData())
                .Where(static a => a.AttributeType.Name == "PacketOpcodeAttribute")
                .Select(static a => Convert.ToUInt16(a.ConstructorArguments[0].Value, System.Globalization.CultureInfo.InvariantCulture)),
        ];

        handled.Should().NotBeEmpty();
        SpectatorCommands.Allowed.Should().NotIntersectWith(SpectatorCommands.Refused);
        SpectatorCommands.Allowed.Union(SpectatorCommands.Refused).Should().BeEquivalentTo(
            handled.Distinct(), "a new command is put on a list in SpectatorCommands");
    }

    [Fact]
    public async Task Gate_AnOnlookersRefusedCommand_NeverReachesItsHandler()
    {
        IWorldSpectators spectators = Substitute.For<IWorldSpectators>();
        spectators.IsSpectator(Arg.Any<ulong>()).Returns(true);
        SpectatorGate gate = new(spectators, Substitute.For<ISessionTransportRegistry>());

        foreach (ushort opCode in SpectatorCommands.Refused.Concat(SpectatorCommands.Allowed))
        {
            IPacketContext<IPacket> context = Context(opCode);
            bool handled = false;

            await gate.InvokeAsync(context, _ =>
            {
                handled = true;
                return ValueTask.CompletedTask;
            }).ConfigureAwait(true);

            handled.Should().Be(SpectatorCommands.Allowed.Contains(opCode), $"opcode 0x{opCode:X4}");
        }
    }

    [Fact]
    public async Task Death_TheListCannotBeTold_TheWorldStillHoldsTheEnd()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        db.BeforeReadHook = () => throw new InvalidOperationException("no accounts to read");
        OwnerEnd owner = new(
            db.Accounts, db.Characters, path: null, ProgressionConfig.LoadShippedDefaults().PowerRealms, NullLogger.Instance);
        AuthoritativeWorld world = World(new DeathSinks(), db.Characters, owner.TakeAsync);
        CharacterRecord walker = Character("Walker");
        world.TryEnterWorld(1UL, walker).Status.Should().Be(OpStatus.Ok);

        await SlayAsync(world, 1UL, walker.Name).ConfigureAwait(true);

        ShouldLookOn(world, 1UL);
    }

    [Theory]
    [InlineData("CHEATS 1")]
    [InlineData("GAMEMODE 1")]
    public void ControlChannel_InAOneLifeWorld_RefusesCheatsAndCreative(string command)
    {
        ISingleplayerCheatsOverride cheats = Substitute.For<ISingleplayerCheatsOverride>();
        cheats.IsSingleplayerAllowCheatsEnabled.Returns(true);
        IWorldAdminService admin = Substitute.For<IWorldAdminService>();
        SingleplayerControlChannel channel = new(
            cheats, Substitute.For<ICommandTreeSynchronizer>(), NullLogger.Instance, admin, new SidecarWorldTerms(default, CheatsNever: true));

        channel.HandleLine(command);

        cheats.ReceivedCalls().Should().OnlyContain(c => c.GetMethodInfo().Name.StartsWith("get_", StringComparison.Ordinal));
        admin.ReceivedCalls().Should().BeEmpty();
    }

    private static IPacketContext<IPacket> Context(ushort opCode)
    {
        IPacketContext<IPacket> context = Substitute.For<IPacketContext<IPacket>>();
        IPacket packet = Substitute.For<IPacket>();
        PacketHeader header = packet.Header;
        header.OpCode = opCode;
        packet.Header.Returns(header);
        context.Packet.Returns(packet);
        return context;
    }

    private static AuthoritativeWorld World(TestSinks sinks, CharacterStore lives, Func<LifeEnd, Task>? afterLifeEnded = null) =>
        TestWorld.Create(sinks, d => d with { Rules = s_oneLife, Lives = lives, AfterLifeEnded = afterLifeEnded });

    private static CharacterRecord Character(string name) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 100UL, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

    private static async Task<CharacterRecord> StoredAsync(CarbonDatabase stores, string username, string name)
    {
        AccountRecord account = new(
            Guid.NewGuid(), username, username, new PasswordVerifier(string.Empty), ManualClock.DefaultStart, false);
        (await stores.Accounts.TryCreateAsync(account).ConfigureAwait(true)).Should().BeTrue();
        CharacterRecord character = Character(name) with { AccountId = account.Id };
        (await stores.Characters.TryCreateAsync(character).ConfigureAwait(true)).Should().BeTrue();
        return character;
    }

    private static async Task SlayAsync(AuthoritativeWorld world, ulong connection, string name)
    {
        Task<WorldAdminOutcome> slain = world.Features.Admin.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.KillTarget, connection, StringArg0: name)).AsTask();
        world.StepFixedTick();
        await Eventually.CompletesAsync(slain, "the tick answers the command").ConfigureAwait(true);
        (await slain.ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        world.StepFixedTick();
    }

    private static void ShouldLookOn(AuthoritativeWorld world, ulong connection)
    {
        world.Players.TryGetByConnection(connection, out PlayerState? state).Should().BeTrue();
        state!.IsSpectator.Should().BeTrue();
        state.SourceCharacter.CurrentHealth.Should().Be(0f);
    }

    private sealed class DeathSinks : TestSinks
    {
        public List<PlayerDeathSnapshot> Deaths { get; } = [];

        public override void SendPlayerDiedEvent(ulong connectionId, in PlayerDeathSnapshot death) => this.Deaths.Add(death);
    }
}
