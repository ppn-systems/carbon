// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Application.Chat;
using Carbon.Application.Commands;
using Carbon.Application.Commands.Selectors;
using Carbon.Application.Permissions;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Commands;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class TargetSelectorTests
{
    [Fact]
    public void TargetSelector_TryParse_HandlesAllKindsFiltersAndErrors()
    {
        TargetSelector.TryParse("@s", out TargetSelector? s, out _).Should().BeTrue();
        s!.Kind.Should().Be(TargetSelectorKind.Self);
        s.EffectiveLimit.Should().Be(1);

        TargetSelector.TryParse("@p[r=15,rm=2,name=!Bob]", out TargetSelector? p, out _).Should().BeTrue();
        p!.Kind.Should().Be(TargetSelectorKind.NearestPlayer);
        p.MaxDistanceTiles.Should().Be(15f);
        p.MinDistanceTiles.Should().Be(2f);
        p.NameFilter.Should().Be("Bob");
        p.NegateName.Should().BeTrue();
        p.MatchesPlayer("Alice", 10f).Should().BeTrue();
        p.MatchesPlayer("Bob", 10f).Should().BeFalse();
        p.MatchesPlayer("Alice", 1f).Should().BeFalse();

        TargetSelector.TryParse("@e[type=slime,distance=5..20,limit=3]", out TargetSelector? e, out _).Should().BeTrue();
        e!.Kind.Should().Be(TargetSelectorKind.Entities);
        e.Limit.Should().Be(3);
        e.MatchesMonster("forest_slime", "Forest Slime", 10f).Should().BeTrue();
        e.MatchesMonster("goblin", "Goblin", 10f).Should().BeFalse();
        e.AllowsPlayers.Should().BeFalse();

        TargetSelector.TryParse("@e[type=!player,r=20]", out TargetSelector? nonPlayer, out _).Should().BeTrue();
        nonPlayer!.AllowsPlayers.Should().BeFalse();
        nonPlayer.MatchesMonster("slime", "Slime", 10f).Should().BeTrue();

        TargetSelector.TryParse("@x", out _, out _).Should().BeFalse();
        TargetSelector.TryParse("@e[unknown=1]", out _, out _).Should().BeFalse();
        TargetSelector.TryParse("@e[r=-5]", out _, out _).Should().BeFalse();
        TargetSelector.TryParse("@a[r=5,rm=10]", out _, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("a", null)]
    [InlineData("@", null)]
    [InlineData(" @X[r=1] ", "@X")]
    [InlineData("@a[", "@a[")]
    [InlineData("@a[r=1", "@a[r=1")]
    [InlineData("@a]", "@a]")]
    [InlineData("@a r=1]", "@a r=1]")]
    [InlineData("@a[r=1,]", "@a[r=1,]")]
    [InlineData("@a[,r=1]", "@a[,r=1]")]
    [InlineData("@a[r]", "r")]
    [InlineData("@a[=1]", "=1")]
    [InlineData("@a[r= ]", "r=")]
    [InlineData("@a[ Color =red]", "color")]
    [InlineData("@a[type=a,TYPE=b]", "TYPE=b")]
    [InlineData("@a[name=a,name=!b]", "name=!b")]
    [InlineData("@a[type=! ]", "type=!")]
    [InlineData("@a[r=1e39]", "r=1e39")]
    [InlineData("@a[rm=NaN]", "rm=NaN")]
    [InlineData("@a[distance=-1]", "distance=-1")]
    [InlineData("@a[distance=..]", "distance=..")]
    [InlineData("@a[distance=1..x]", "distance=1..x")]
    [InlineData("@a[distance=1e39..]", "distance=1e39..")]
    [InlineData("@a[distance=9..2]", "distance=9..2")]
    [InlineData("@a[limit=0]", "limit=0")]
    [InlineData("@a[c=99999999999]", "c=99999999999")]
    [InlineData("@a[r=x,color=1]", "r=x")]
    [InlineData("@a[rm=10,r=5,limit=0]", "limit=0")]
    [InlineData("@a[distance=8..,r=2]", "@a[distance=8..,r=2]")]
    public void TryParse_RefusedToken_ReportsTheOffendingPart(string? token, string? expectedError)
    {
        TargetSelector.TryParse(token, out TargetSelector? selector, out string? error).Should().BeFalse();

        selector.Should().BeNull();
        error.Should().Be(expectedError);
    }

    [Theory]
    [InlineData("@S")]
    [InlineData("@S[]")]
    [InlineData("@S[   ]")]
    public void TryParse_NoFilters_KeepsDefaults(string token)
    {
        TargetSelector.TryParse(" " + token + " ", out TargetSelector? selector, out string? error).Should().BeTrue();

        selector.Should().Be(new TargetSelector(TargetSelectorKind.Self, token));
        error.Should().BeNull();
    }

    [Theory]
    [InlineData("@e[r=9,r=4,rm=1,rm=3]", 3f, 4f, null)]
    [InlineData("@e[distance=2..8,distance=..6,distance=3..]", 3f, 6f, null)]
    [InlineData("@e[distance=7,limit=5,c=2,limit=4]", null, 7f, 2)]
    [InlineData("@e[ RM = 2 , Distance = .. 5 ]", 2f, 5f, null)]
    public void TryParse_RepeatedBounds_KeepsTheNarrowest(string token, float? min, float? max, int? limit)
    {
        TargetSelector.TryParse(token, out TargetSelector? selector, out _).Should().BeTrue();

        selector.Should().Be(new TargetSelector(
            TargetSelectorKind.Entities, token, MinDistanceTiles: min, MaxDistanceTiles: max, Limit: limit));
    }

    [Fact]
    public void RelativeCoordinate_TryParse_ParsesRelativeAndAbsolute()
    {
        RelativeCoordinate.TryParse("~", out RelativeCoordinate r0).Should().BeTrue();
        r0.IsRelative.Should().BeTrue();
        r0.Should().Be(new RelativeCoordinate(0f, IsRelative: true));

        RelativeCoordinate.TryParse("~10", out RelativeCoordinate rPos).Should().BeTrue();
        rPos.Should().Be(new RelativeCoordinate(10f, IsRelative: true));

        RelativeCoordinate.TryParse("~-5.5", out RelativeCoordinate rNeg).Should().BeTrue();
        rNeg.Should().Be(new RelativeCoordinate(-5.5f, IsRelative: true));

        RelativeCoordinate.TryParse("100", out RelativeCoordinate abs).Should().BeTrue();
        abs.IsRelative.Should().BeFalse();
        abs.Should().Be(new RelativeCoordinate(100f, IsRelative: false));

        RelativeCoordinate.TryParse("~abc", out _).Should().BeFalse();
        RelativeCoordinate.TryParse("", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Commands_WithSelectorsAndRelativeCoords_ExecuteEndToEndOnWorldTick()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-selector-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            RecordingOutboundSink worldSink = new();
            WorldDirectory directory = TestWorld.CreateDirectoryOfOne(worldSink, d => d with
            {
                ChunkDeltaStore = new SqlChunkDeltaStore(new SqliteDatabase(factory)),
                CharacterStore = new SqlCharacterStore(new SqliteDatabase(factory)),
                WorldRows = new InMemoryWorldRowsStore(characters: new SqlCharacterStore(new SqliteDatabase(factory)), chunks: new SqlChunkDeltaStore(new SqliteDatabase(factory))),
                Entropy = TestGameplayEntropy.Create(1337UL),
            });
            AuthoritativeWorld world = directory.DefaultWorld;
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            RoleCatalog catalog = RoleCatalog.CreateDefault();
            RoleCommandAuthorization auth = new(catalog);
            ConnectionRoleTracker tracker = new(auth);
            ChatParts chat = new(new ChatRules(), worldSink, null);
            List<(ulong ConnId, string Reason)> kicked = [];

            Guid ownerId = Guid.NewGuid();
            Guid modId = Guid.NewGuid();
            Guid aliceId = Guid.NewGuid();
            Guid bobId = Guid.NewGuid();

            InventoryContainer emptyInv = new(PlayerInventoryLayout.TotalCapacity);
            byte[] emptyBlob = InventoryBinaryCodec.Serialize(emptyInv);
            CharacterRecord modChar = new(Guid.NewGuid(), modId, "ModHero", 1, default, 10f * 32f, 10f * 32f, 50f, 100f, 0, emptyBlob, ManualClock.DefaultStart);
            CharacterRecord aliceChar = new(Guid.NewGuid(), aliceId, "Alice", 1, default, 12f * 32f, 10f * 32f, 40f, 100f, 0, emptyBlob, ManualClock.DefaultStart);
            CharacterRecord bobChar = new(Guid.NewGuid(), bobId, "Bob", 1, default, 30f * 32f, 10f * 32f, 40f, 100f, 0, emptyBlob, ManualClock.DefaultStart);

            directory.TryEnterWorld(101UL, modChar).Status.Should().Be(OpStatus.Ok);
            directory.TryEnterWorld(102UL, aliceChar).Status.Should().Be(OpStatus.Ok);
            directory.TryEnterWorld(103UL, bobChar).Status.Should().Be(OpStatus.Ok);
            chat.Presence.OnPlayerEntered(101UL, modChar.Id, modChar.Name, 1UL);
            chat.Presence.OnPlayerEntered(102UL, aliceChar.Id, aliceChar.Name, 2UL);
            chat.Presence.OnPlayerEntered(103UL, bobChar.Id, bobChar.Name, 3UL);

            CompiledRole ownerRole = tracker.RegisterSession(100UL, ownerId, "owneracct", "owner");
            CompiledRole modRole = tracker.RegisterSession(101UL, modId, "modacct", "moderator");
            _ = tracker.RegisterSession(102UL, aliceId, "aliceacct", "player");
            _ = tracker.RegisterSession(103UL, bobId, "bobacct", "player");

            IConnectionDisconnectPort disconnectPort = Substitute.For<IConnectionDisconnectPort>();
            disconnectPort
                .When(x => x.DisconnectSession(Arg.Any<ulong>(), Arg.Any<string>()))
                .Do(call => kicked.Add((call.ArgAt<ulong>(0), call.ArgAt<string>(1))));

            CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
            {
                World = directory.Operator,
                Loop = directory,
                Sessions = directory,
                Roster = chat.Roster,
                ChatModeration = chat.Moderator,
                OutboundSink = worldSink,
                Authorization = auth,
                RoleTracker = tracker,
                Accounts = Substitute.For<IAccountStore>(),
                RememberTokens = new InMemoryRememberTokenStore(),
                Logger = NullLogger.Instance,
                DisconnectPort = disconnectPort,
            });
            CommandCaller ownerCaller = new(100UL, ownerId, "Owner", ownerRole);
            CommandCaller modCaller = new(101UL, modId, "ModHero", modRole);
            CommandCaller consoleCaller = CommandCaller.CreateConsole(ownerRole);

            Task<CommandOutcome> RunWithTicksAsync(CommandCaller caller, string cmd) =>
                TickPump.AnswerAsync(dispatcher.ExecuteAsync(caller, cmd), world.StepFixedTick);

            // 1. /tp ~5 ~-3 resolves relative to ModHero's current tile (10, 10) -> (15, 7).
            CommandOutcome tpRes = await RunWithTicksAsync(new CommandCaller(101UL, modId, "ModHero", ownerRole), "/tp ~5 ~-3").ConfigureAwait(true);
            tpRes.IsError.Should().BeFalse();
            tpRes.Code.Should().Be(CommandFeedbackCode.Teleported);
            tpRes.Args.Should().Equal("ModHero", world.WorldId, "15", "7");

            // 2. Console using @s fails with ConsoleRequiresPlayer.
            CommandOutcome consoleSelf = await RunWithTicksAsync(consoleCaller, "/tp @s").ConfigureAwait(true);
            consoleSelf.IsError.Should().BeTrue();
            consoleSelf.Code.Should().Be(CommandFeedbackCode.ConsoleRequiresPlayer);

            // 3. /heal @a heals every online player.
            CommandOutcome healAll = await RunWithTicksAsync(new CommandCaller(101UL, modId, "ModHero", ownerRole), "/heal @a").ConfigureAwait(true);
            healAll.IsError.Should().BeFalse();
            healAll.Code.Should().Be(CommandFeedbackCode.Healed);

            // 4. /summon wild_slime 2 & /kill @e[type=slime,r=20] kills the nearby spawned slimes.
            CommandOutcome summonRes = await RunWithTicksAsync(new CommandCaller(101UL, modId, "ModHero", ownerRole), "/summon wild_slime 2").ConfigureAwait(true);
            summonRes.IsError.Should().BeFalse();

            CommandOutcome killMobs = await RunWithTicksAsync(new CommandCaller(101UL, modId, "ModHero", ownerRole), "/kill @e[type=slime,r=20]").ConfigureAwait(true);
            killMobs.IsError.Should().BeFalse();
            killMobs.Code.Should().Be(CommandFeedbackCode.MonstersCleared);
            int.Parse(killMobs.Args[0], System.Globalization.CultureInfo.InvariantCulture).Should().BeGreaterThanOrEqualTo(2);

            // 5. /kick @a by moderator enforces RBAC priority per target: kicks Alice & Bob, skips self/higher-priority ModHero.
            CommandOutcome kickAll = await RunWithTicksAsync(modCaller, "/kick @a cleanup").ConfigureAwait(true);
            kickAll.IsError.Should().BeFalse();
            kickAll.Code.Should().Be(CommandFeedbackCode.PlayerKicked);
            kicked.Should().Contain(k => k.ConnId == 102UL);
            kicked.Should().Contain(k => k.ConnId == 103UL);
            kicked.Should().NotContain(k => k.ConnId == 101UL, "moderator cannot kick equal/higher priority self");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
