// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.Chat;
using Carbon.Application.World;
using Carbon.Application.World.Persistence;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>One hero is played by one connection (ADR-138): what the world, its observers and the chat evidence see.</summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class OneHeroOneConnectionTests
{
    private const ulong First = 1UL;
    private const ulong Second = 2UL;

    [Fact]
    public void SecondConnection_EndsTheFirst_AndObserversHearItLeftBeforeTheNewOneEntered()
    {
        Server server = new();
        CharacterRecord hero = server.Hero("Aria");
        server.Enter(First, hero).EndedConnections.Should().BeEmpty();

        EnterWorldOutcome again = server.Enter(Second, hero);

        again.Status.Should().Be(OpStatus.Ok);
        again.EndedConnections.Should().Equal(First);
        server.Heard.Should().Equal("entered 1", "left 1", "entered 2");
    }

    [Fact]
    public void Observer_ThatMakesTheConnectionLeaveAsItEnters_LeavesNobodyOnline()
    {
        Server server = new();
        server.OnEntered = connection => server.Directory.LeaveWorld(connection).Should().BeTrue();

        _ = server.Enter(First, server.Hero("Aria"));

        server.Heard.Should().Equal("entered 1", "left 1");
        server.Online.Should().BeEmpty();
    }

    [Fact]
    public async Task Observer_IsToldOutsideTheGateOfTheSessions()
    {
        Server server = new();
        CharacterRecord other = server.Hero("Bram");
        bool? otherPlayerGotIn = null;
        Task? entry = null;
        server.OnEntered = connection =>
        {
            if (connection == First)
            {
                entry = Task.Run(() => server.Directory.TryEnterWorld(Second, other));
                otherPlayerGotIn = SpinWait.SpinUntil(
                    () => server.Town.TryGetSessionByConnection(Second, out _), TimeSpan.FromSeconds(10));
            }
        };

        _ = server.Enter(First, server.Hero("Aria"));
        await entry!.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(true);

        otherPlayerGotIn.Should().BeTrue("an observer may take its time, and another player still enters the world");
    }

    [Fact]
    public async Task WorldsEntry_WithARecordOlderThanTheOneWaitingToBeSaved_IsRefused()
    {
        Server server = new();
        CharacterRecord read = server.Hero("Aria");
        _ = server.Enter(First, read);
        server.Directory.LeaveWorld(First).Should().BeTrue(); // what they held now waits to be saved

        // The world itself, with what a caller read before the departure.
        EnterWorldOutcome stale = server.Town.TryEnterWorld(Second, read);

        stale.Status.Should().Be(OpStatus.Conflict);
        server.Town.TryGetPendingCharacterSnapshot(read.Id, out CharacterRecord? waiting).Should().BeTrue();
        server.Directory.TryEnterWorld(Second, waiting!).Status.Should().Be(OpStatus.Ok);
        await server.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
    }

    [Fact]
    public async Task WorldsEntry_WithACopyReadBeforeACommitPatchedTheWaitingRecord_IsRefused()
    {
        Server server = new();
        CharacterRecord hero = server.Hero("Aria");
        _ = server.Enter(First, hero);
        server.Directory.LeaveWorld(First).Should().BeTrue();
        server.Town.TryGetPendingCharacterSnapshot(hero.Id, out CharacterRecord? read).Should().BeTrue();

        // A vault, auction or mail commit that ends between that read and the entry (ADR-103 D9).
        CharacterPersistenceService persistence = (CharacterPersistenceService)typeof(AuthoritativeWorld)
            .GetField("_persistence", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(server.Town)!;
        persistence.TryPatchPending(hero.Id, record => record with { Gold = record.Gold + 5L }).Should().BeTrue();

        server.Town.TryEnterWorld(Second, read!).Status.Should().Be(OpStatus.Conflict, "the copy lacks the goods");
        server.Town.TryGetPendingCharacterSnapshot(hero.Id, out CharacterRecord? patched).Should().BeTrue();
        server.Directory.TryEnterWorld(Second, patched!).Status.Should().Be(OpStatus.Ok);
        await server.Directory.FlushDirtyPersistenceAsync().ConfigureAwait(true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReportEvidence_OfAHeroTakenOver_KeepsItsLines_WhicheverSideIsClosedFirst(bool newOneEntersFirst)
    {
        ChatEvidenceLog log = new();
        Guid character = Guid.NewGuid();
        log.Entered(First, character, "Aria");
        log.LineSent(First, ChatChannel.World, "before", Guid.Empty);

        if (newOneEntersFirst)
        {
            log.Entered(Second, character, "Aria");
            log.Left(First);
        }
        else
        {
            log.Left(First);
            log.Entered(Second, character, "Aria");
        }

        log.LineSent(Second, ChatChannel.World, "after", Guid.Empty);

        log.DepartedCount.Should().Be(0, "the hero is online");
        log.TryGetReportSubject("Aria", Guid.NewGuid(), out ReportSubject subject).Should().BeTrue();
        subject.ConnectionId.Should().Be(Second);
        subject.Lines.Select(line => line.Text).Should().Equal("before", "after");
    }

    private sealed class Server : IPlayerPresenceObserver
    {
        public Server()
        {
            this.Directory = new WorldDirectory(WorldTemplateCatalog.LoadEmbedded(), template => TestWorld.Dependencies(template, new RecordingOutboundSink()))
            {
                Presence = this,
            };
        }

        public WorldDirectory Directory { get; }

        public AuthoritativeWorld Town => this.Directory.DefaultWorld;

        public List<string> Heard { get; } = [];

        public HashSet<ulong> Online { get; } = [];

        public Action<ulong>? OnEntered { get; set; }

        public CharacterRecord Hero(string name)
        {
            Vector2 at = this.Town.DefaultSpawnWorldPosition;
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            return new CharacterRecord(
                Guid.NewGuid(), Guid.NewGuid(), name, 100UL, default, at.X, at.Y, 100f, 100f, 0,
                InventoryBinaryCodec.Serialize(bag), DateTimeOffset.UnixEpoch, WorldId: this.Town.WorldId);
        }

        public EnterWorldOutcome Enter(ulong connectionId, CharacterRecord hero) => this.Directory.TryEnterWorld(connectionId, hero);

        public void OnPlayerEntered(ulong connectionId, Guid characterId, string characterName, ulong networkId, ulong power = 100UL, byte classId = 255)
        {
            // The callback first: it stands for an earlier observer of the fanout, and this one still hears the arrival.
            this.OnEntered?.Invoke(connectionId);
            this.Heard.Add($"entered {connectionId}");
            _ = this.Online.Add(connectionId);
        }

        public void OnPlayerLevelChanged(ulong connectionId, Guid characterId, ulong power)
        {
        }

        public void OnPlayerLeft(ulong connectionId)
        {
            this.Heard.Add($"left {connectionId}");
            _ = this.Online.Remove(connectionId);
        }
    }
}
