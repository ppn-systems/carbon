// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Abstractions.World.Sinks;
using Carbon.Desktop.Networking.Core;
using Carbon.Simulation.Clock;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Economy;
using Carbon.Graphics.Batching.Procedural;
using Carbon.Host.Networking;
using Carbon.Host.Tests;
using Carbon.Host.Configuration;
using Carbon.Host.Configuration.Reload;
using Carbon.Host.Configuration.Snapshots;
using Carbon.Host.Launch;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Host.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Hosting;
using Xunit;

namespace Carbon.Desktop.Tests;

[Collection(LiveHostGroup.Name)]
public sealed class MultiplayerSessionTests
{
    [Fact]
    public void DesktopAbstractionsAndNetworking_MustStayDecoupledFromOpenGlAndWindowing()
    {
        Assembly[] headlessAssemblies =
        [
            typeof(IWorldSession).Assembly,
            typeof(MultiplayerSession).Assembly,
        ];

        foreach (Assembly asm in headlessAssemblies)
        {
            foreach (AssemblyName reference in asm.GetReferencedAssemblies())
            {
                string refName = reference.Name ?? string.Empty;
                refName.Should().NotContain("Silk.NET", $"{asm.GetName().Name} must remain window/OpenGL independent");
                refName.Should().NotContain("Carbon.Graphics.OpenGL", $"{asm.GetName().Name} must remain GPU independent");
            }
        }
    }

    [Fact]
    public async Task ApplyZoneTransfer_ResetsChunkDeltaRequestsAndAdvancesGeneration()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-zone-transfer-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));

                Span<long> keys = stackalloc long[ChunkDeltaRequests.MaxPerCollect];
                _ = session.ChunkFetch.Requests.Collect(0, 0, keys);
                long chunk00 = Chunk2D.PackKey(0, 0);
                long chunk11 = Chunk2D.PackKey(1, 1);
                session.ChunkFetch.Requests.Completed(chunk00, ChunkRequestOutcome.Delta);
                session.ChunkFetch.Requests.Completed(chunk11, ChunkRequestOutcome.Delta);

                int beforeTransferCount = session.ChunkFetch.Requests.Collect(1, 0, keys);
                ContainsKey(keys, beforeTransferCount, chunk00).Should().BeFalse("Skyhaven chunks completed with Delta are cached as loaded");
                ContainsKey(keys, beforeTransferCount, chunk11).Should().BeFalse("Skyhaven chunks completed with Delta are cached as loaded");

                int generationBefore = session.ReplicatedWorld.Generation;
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 42UL,
                    worldId: "overworld",
                    worldKind: WorldKind.Overworld,
                    generatorKind: "procedural",
                    worldSeed: 12345UL,
                    frequency: 0.004f,
                    position: Vector2.Zero));

                session.ReplicatedWorld.Generation.Should().BeGreaterThan(generationBefore);

                int afterTransferCount = session.ChunkFetch.Requests.Collect(0, 0, keys);
                afterTransferCount.Should().Be(ChunkDeltaRequests.MaxPerCollect);
                ContainsKey(keys, afterTransferCount, chunk00).Should().BeTrue("Overworld must re-request chunk (0,0) even though Skyhaven already loaded it");
                ContainsKey(keys, afterTransferCount, chunk11).Should().BeTrue("Overworld must re-request chunk (1,1) even though Skyhaven already loaded it");
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    private static bool ContainsKey(ReadOnlySpan<long> keys, int count, long target)
    {
        for (int i = 0; i < count; i++)
        {
            if (keys[i] == target)
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public async Task MultiplayerSession_OverLiveTcpAndAuthenticatedUdp_ShouldAuthenticateManageCharactersAndSyncWorld()
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-e2e-udp-{Guid.NewGuid():N}.db");
        ushort tcpPort = AllocateFreeTcpPort();
        ushort udpPort = AllocateFreeUdpPort();

        try
        {
            using SqliteConnectionFactory dbFactory = new($"Data Source={dbPath}");
            DatabaseSchema schema = new(dbFactory);
            await schema.EnsureAsync().ConfigureAwait(true);

            SqlAccountStore accounts = new(new SqliteDatabase(dbFactory));
            SqlCharacterStore characters = new(new SqliteDatabase(dbFactory));
            SqlChunkDeltaStore chunkDeltas = new(new SqliteDatabase(dbFactory));
            Pbkdf2PasswordHasher hasher = new();
            using TestAccounts authService = new(accounts, characters, hasher);
            SessionTransportRegistry transportRegistry = new();
            WorldSinks outboundSink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(transportRegistry, NullLogger<StreamSender>.Instance), NullLogger.Instance);

            HostRuntimeOptions file = new() { WorldSeed = 1337UL };
            ListenerSettings listeners = new()
            {
                WebSocketPort = 0,
                TcpPort = tcpPort,
                UdpPort = udpPort,
            };

            string configDirectory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
            WorldDirectory worlds = TestWorld.CreateDirectoryOfOne(outboundSink, d => d with
            {
                WorldSeed = file.WorldSeed,
                TickRate = FixedTickClock.WorldTickRate,
                ChunkDeltaStore = chunkDeltas,
                CharacterStore = characters,
                WorldRows = new InMemoryWorldRowsStore(characters: characters, chunks: chunkDeltas),
                Economy = GameEconomy.LoadFromDirectory(configDirectory),
            });
            AuthoritativeWorld world = worlds.DefaultWorld;

            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            NetworkApplication app = new TestHostNetwork(listeners, authService.Services, worlds, transportRegistry) { Config = GameConfigStore.Load(configDirectory) }.Build(); // the client takes its gameplay config only from the server (ADR-014)

            await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

            DesktopOptions clientOptions = new() { Server = new() { ServerHost = "127.0.0.1", ServerTcpPort = tcpPort, Username = "playerA", Password = "password123", CharacterName = "heroa" } };

            ManualClock clockA = new();
            MultiplayerSession clientA = new(clientOptions.Server, clientOptions.Paths, clockA);
            MultiplayerSession clientB = new(clientOptions.Server, clientOptions.Paths);

            try
            {
                // 1. Unknown user login must fail cleanly over encrypted TCP.
                AuthenticationOutcome badLogin = await clientA.LoginAsync("127.0.0.1", tcpPort, "playerA", "password123").ConfigureAwait(true);
                badLogin.Succeeded.Should().BeFalse();

                // 2. Register both accounts + create hero rosters.
                AuthenticationOutcome regA = await clientA.RegisterAsync("127.0.0.1", tcpPort, "playerA", "password123").ConfigureAwait(true);
                regA.Succeeded.Should().BeTrue();
                clientA.IsAuthenticated.Should().BeTrue();

                // ADR-042: the server rejects a look races.json does not define, and stores a valid one as sent.
                bool createdBadNameUpper = (await clientA.CreateCharacterAsync("HeroA", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded;
                createdBadNameUpper.Should().BeFalse("uppercase letters are not permitted in character names");
                bool createdBadNameUnderscore = (await clientA.CreateCharacterAsync("hero_a", new CharacterLook(1, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded;
                createdBadNameUnderscore.Should().BeFalse("underscores are not permitted in character names");
                bool createdUnknownRace = (await clientA.CreateCharacterAsync("ghost", new CharacterLook(999, 0, [0, 0, 0, 0])).ConfigureAwait(true)).Succeeded;
                createdUnknownRace.Should().BeFalse("race 999 is not in races.json");
                bool createdBadChoice = (await clientA.CreateCharacterAsync("ghost", new CharacterLook(1, 0, [0, 0, 0, 9])).ConfigureAwait(true)).Succeeded;
                createdBadChoice.Should().BeFalse("the human skin tone has four choices");

                CharacterLook lookA = new(1, 0, [1, 2, 3, 0]);
                CharacterLook lookB = new(1, 0, [2, 0, 1, 3]);
                bool createdA = (await clientA.CreateCharacterAsync("heroa", lookA).ConfigureAwait(true)).Succeeded;
                createdA.Should().BeTrue();
                IReadOnlyList<CharacterRosterEntry> rosterA = await clientA.ListCharactersAsync().ConfigureAwait(true);
                rosterA.Should().ContainSingle(c => c.Name == "heroa" && c.Look == lookA, "the roster carries the stored look");

                AuthenticationOutcome regB = await clientB.RegisterAsync("127.0.0.1", tcpPort, "playerB", "password123").ConfigureAwait(true);
                regB.Succeeded.Should().BeTrue();
                bool createdB = (await clientB.CreateCharacterAsync("herob", lookB).ConfigureAwait(true)).Succeeded;
                createdB.Should().BeTrue();
                IReadOnlyList<CharacterRosterEntry> freshRosterB = await clientB.ListCharactersAsync().ConfigureAwait(true);
                freshRosterB.Should().ContainSingle(c => c.Name == "herob" && c.Class == Contracts.Common.Characters.HeroArchetypeClass.None, "new heroes start classless (ADR-030)");

                // herob stands in for a hero created before ADR-030: an Arcanist that kept its class and starter staff.
                InventoryContainer arcanistKit = new(PlayerInventoryLayout.TotalCapacity);
                StarterGameCatalog.GrantStarterLoadout(arcanistKit, (byte)Contracts.Common.Characters.HeroArchetypeClass.Arcanist);
                CharacterRecord? heroBRecord = await characters.FindByIdAsync(freshRosterB[0].CharacterId).ConfigureAwait(true);
                await characters.SaveBatchAsync([heroBRecord! with { Class = Contracts.Common.Characters.HeroArchetypeClass.Arcanist, InventoryBlob = InventoryBinaryCodec.Serialize(arcanistKit) }]).ConfigureAwait(true);
                IReadOnlyList<CharacterRosterEntry> rosterB = await clientB.ListCharactersAsync().ConfigureAwait(true);
                rosterB.Should().ContainSingle(c =>
                    c.Name == "herob" &&
                    c.Look == lookB &&
                    c.Class == Contracts.Common.Characters.HeroArchetypeClass.Arcanist);

                float initialX = rosterA[0].PositionX;

                // Seed a persisted wallet balance (ADR-012) before entering the world.
                CharacterRecord? heroARecord = await characters.FindByIdAsync(rosterA[0].CharacterId).ConfigureAwait(true);
                InventoryContainer freshBag = new(PlayerInventoryLayout.TotalCapacity);
                InventoryBinaryCodec.TryDeserializeInto(heroARecord!.InventoryBlob, freshBag).Should().BeTrue();
                freshBag.Slots.ToArray().Should().OnlyContain(s => s.IsEmpty, "a hero created over the wire arrives with nothing (ADR-030)");
                heroARecord.Class.Should().Be(Contracts.Common.Characters.HeroArchetypeClass.None);

                // The rest of this scenario swings tools and places walls, so HeroA gets the pre-ADR-030 Vanguard kit.
                InventoryContainer vanguardKit = new(PlayerInventoryLayout.TotalCapacity);
                StarterGameCatalog.GrantStarterLoadout(vanguardKit);
                await characters.SaveBatchAsync([heroARecord with { Gold = 321, Diamonds = 4, InventoryBlob = InventoryBinaryCodec.Serialize(vanguardKit) }]).ConfigureAwait(true);

                // 3. Enter world and verify Authenticated UDP (NDP) activates cleanly.
                (bool enteredA, _) = await clientA.EnterWorldAsync(rosterA[0].CharacterId).ConfigureAwait(true);
                enteredA.Should().BeTrue();
                clientA.IsReady.Should().BeTrue();
                clientA.IsUdpActive.Should().BeTrue("DatagramSession should establish Authenticated UDP over NDP");
                clientA.LinkState.Should().Be(SessionLinkState.Online);
                clientA.ActiveCharacterName.Should().Be("heroa");
                clientA.LocalPlayerLook.Should().Be(lookA, "SelectCharacterReply carries the look");
                clientA.LocalPlayerPower.Should().BeGreaterThanOrEqualTo(100UL);
                clientA.LocalPlayerMaxMana.Should().BeGreaterThan(0f);
                clientA.LocalPlayerMaxStamina.Should().BeGreaterThan(0f);

                ItemSlot[] copiedSlots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
                clientA.CopyInventorySlots(copiedSlots);
                copiedSlots[0].ItemId.Should().Be(StarterGameCatalog.WoodAxe);

                await Eventually.UntilAsync(
                    () => clientA.LocalPlayerGold == 321 && clientA.LocalPlayerDiamonds == 4,
                    "the wallet push reaches the client",
                    () =>
                    {
                        clientA.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                        world.StepFixedTick();
                    },
                    pauseMilliseconds: 15).ConfigureAwait(true);

                clientA.CycleNearestHostileTarget(32f).Should().BeFalse();
                clientA.LockedTargetNetworkId.Should().Be(0UL);
                clientA.IsNearForgeStation().Should().BeFalse("spawn clearing is empty and no longer hosts a Sanctuary Master Blacksmith");
                clientA.LocalPlayerGold.Should().Be(321, "WalletChangedEvent pushes the persisted balance on world entry");
                clientA.LocalPlayerDiamonds.Should().Be(4);

                (bool enteredB, _) = await clientB.EnterWorldAsync(rosterB[0].CharacterId).ConfigureAwait(true);
                enteredB.Should().BeTrue();
                clientB.Growth.HeroClass.Should().Be(Contracts.Common.Characters.HeroArchetypeClass.Arcanist);
                clientB.LocalCharacterTraits.HasFlag(Contracts.Common.Characters.CharacterTraits.StarterLoadoutGranted).Should().BeTrue();
                clientB.IsUdpActive.Should().BeTrue();
                clientB.CopyInventorySlots(copiedSlots);
                copiedSlots[2].ItemId.Should().Be(StarterGameCatalog.ArcaneStaff);
                clientB.Bag.SelectHotbarSlot(2);
                _ = clientB.TryTriggerPrimaryAction(clientB.LocalPlayerInterpolatedPosition + new Vector2(64f, 0f));
                clientB.Pose.Action.Kind.Should().Be(ActionAnimationKind.StaffCast);

                // 4. Drive UDP movement + fixed server ticks until peer spawns and moves over AoI.
                await Eventually.UntilAsync(
                    () => clientB.RemoteEntities.Any(e => e.Name == "heroa" && e.Position.X > initialX + 32f) && clientA.Needs.Food < 100f,
                    "clientB sees heroa walk away and clientA's needs are synced",
                    () =>
                    {
                        clientA.Update(1.0 / 30.0, new Vector2(1f, 0f), sprint: true);
                        world.StepFixedTick();
                    },
                    pauseMilliseconds: 15).ConfigureAwait(true);

                clientA.Needs.MaxFood.Should().Be(100f);
                clientA.Needs.Food.Should().BeLessThan(100f, "the server's hunger decay is synced in PlayerStatsChangedEvent").And.BeGreaterThan(99f);
                clientA.Needs.HungerState.Should().Be(0, "a fresh hero is fed");
                clientA.Needs.EatProgress.Should().BeLessThan(0f);

                clientB.RemoteEntities.Should().Contain(
                    e => e.Name == "heroa",
                    "peer spawn over encrypted TCP and UDP delta updates should replicate heroa to clientB");
                RemoteEntityView heroA = clientB.RemoteEntities.First(e => e.Name == "heroa");
                heroA.Position.X.Should().BeGreaterThan(initialX + 32f);
                heroA.Look.Should().Be(lookA, "EntityEnteredViewEvent replicates a player's look to observers");
                heroA.ArchetypeId.Should().Be(0, "players carry their look, not an archetype");

                // 4b. Verify hotbar slots classify distinct client animations for Axe, Pickaxe, and Sword.
                Vector2 swingAim = clientA.LocalPlayerInterpolatedPosition + new Vector2(32f, 0f);
                clientA.Bag.SelectHotbarSlot(0);
                _ = clientA.TryTriggerPrimaryAction(swingAim);
                clientA.Pose.Action.Kind.Should().Be(ActionAnimationKind.AxeChop);
                clientA.Pose.SwingTimer.Should().BeGreaterThan(0f);

                clientA.Bag.SelectHotbarSlot(1);
                _ = clientA.TryTriggerPrimaryAction(swingAim);
                clientA.Pose.Action.Kind.Should().Be(ActionAnimationKind.PickaxeMine);
                clientA.Pose.SwingTimer.Should().BeGreaterThan(0f);

                clientA.Bag.SelectHotbarSlot(2);
                _ = clientA.TryTriggerPrimaryAction(swingAim);
                clientA.Pose.Action.Kind.Should().Be(ActionAnimationKind.SwordSlash);
                clientA.Pose.SwingTimer.Should().BeGreaterThan(0f);

                for (int i = 0; i < 18; i++)
                {
                    world.StepFixedTick();
                    await Task.Delay(10).ConfigureAwait(true);
                }

                clientA.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

                // 5. Place wood wall via Architect Build Palette + Builder's Hammer (slot 4) over encrypted TCP.
                Vector2 posA = clientA.LocalPlayerInterpolatedPosition;
                int ptx = (int)MathF.Floor(posA.X / 32f);
                int pty = (int)MathF.Floor(posA.Y / 32f);
                int placeX = ptx + 1;
                int placeY = pty;
                bool foundPlaceTile = false;
                for (int radius = 1; radius <= 2 && !foundPlaceTile; radius++)
                {
                    for (int dy = -radius; dy <= radius && !foundPlaceTile; dy++)
                    {
                        for (int dx = -radius; dx <= radius; dx++)
                        {
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
                            {
                                continue;
                            }

                            int tx = ptx + dx;
                            int ty = pty + dy;
                            MapTile tile = clientA.ChunkWorld.Chunks.LoadTile(tx, ty);
                            if (tile.Biome is not BiomeKind.DeepOcean and not BiomeKind.ShallowWater &&
                                !clientA.ChunkWorld.Props.HasActivePropAt(tx, ty) &&
                                !clientA.ChunkWorld.Buildings.TryGetStructure(tx, ty, out _))
                            {
                                placeX = tx;
                                placeY = ty;
                                foundPlaceTile = true;
                                break;
                            }
                        }
                    }
                }

                clientA.PreviewPlacement(placeX, placeY, StructureKind.WoodWall, StructureRotation.North, out _, out _)
                    .Should().Be(BuildOutcomeCode.Ok, "the client preview runs the same rules as the server");
                clientA.Building.TryPlaceStructure(placeX, placeY, StructureKind.WoodWall, StructureRotation.North).Should().BeTrue();

                // The Builder's Hammer places a blueprint; the 3 starter wood logs are delivered and 120 work takes 60 ticks.
                // Meanwhile both clients receive the site and its progress as MapConstructionChangedEvent pushes.
                List<ConstructionMarker> markers = [];
                bool sawSite = false;
                float maxProgress = 0f;
                await Eventually.UntilAsync(
                    () =>
                    {
                        // Network world updates are applied on the client's frame update (audit TS-2), as in the game loop.
                        clientB.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                        clientB.CopyConstructionMarkers(markers);
                        foreach (ConstructionMarker marker in markers.Where(m => m.AnchorX == placeX && m.AnchorY == placeY && !m.IsDeconstruction))
                        {
                            sawSite = true;
                            maxProgress = MathF.Max(maxProgress, marker.Progress);
                        }

                        return clientB.ChunkWorld.Buildings.TryGetStructure(placeX, placeY, out _);
                    },
                    "the wall the builder works on reaches clientB",
                    world.StepFixedTick,
                    pauseMilliseconds: 20).ConfigureAwait(true);

                clientB.ChunkWorld.Buildings.TryGetStructure(placeX, placeY, out StructureTile placed).Should().BeTrue();
                placed.Type.Should().Be(StructureKind.WoodWall);
                sawSite.Should().BeTrue("the blueprint/frame was pushed before the wall completed");
                maxProgress.Should().BeGreaterThan(0.3f, "construction progress is pushed while the builder works");

                await Eventually.UntilAsync(
                    () =>
                    {
                        clientB.Update(1.0 / 30.0, Vector2.Zero, sprint: false);
                        clientB.CopyConstructionMarkers(markers);
                        return !markers.Any(m => m.AnchorX == placeX && m.AnchorY == placeY && !m.IsDeconstruction);
                    },
                    "the finished site's marker is cleared on clientB",
                    world.StepFixedTick,
                    pauseMilliseconds: 20).ConfigureAwait(true);

                clientB.CopyConstructionMarkers(markers);
                markers.Should().NotContain(m => m.AnchorX == placeX && m.AnchorY == placeY && !m.IsDeconstruction, "the site marker is cleared on completion");
                clientB.PreviewPlacement(placeX, placeY, StructureKind.WoodWall, StructureRotation.North, out _, out _)
                    .Should().Be(BuildOutcomeCode.BlockedByExistingStructure);

                // 5.5 Drop UDP transport and verify Update() automatically reconnects UDP on the next heartbeat.
                await clientA.Connection.CutDatagramForTestingAsync().ConfigureAwait(true);
                clientA.IsUdpActive.Should().BeFalse();

                await Eventually.UntilAsync(
                    () => clientA.IsUdpActive,
                    "UDP reconnects by itself",
                    () =>
                    {
                        clockA.Advance(TimeSpan.FromSeconds(0.25));
                        clientA.Update(0.25, Vector2.Zero, sprint: false);
                        world.StepFixedTick();
                    },
                    pauseMilliseconds: 35).ConfigureAwait(true);

                clientA.IsUdpActive.Should().BeTrue("UDP offline state must automatically reconnect without manual login");
                clientA.LinkState.Should().Be(SessionLinkState.Online);

                // 5.6 Drop ALL transports (OFFLINE) and verify Update() automatically reconnects TCP, re-authenticates, re-enters world, and restores UDP.
                await clientA.Connection.CutLinksForTestingAsync().ConfigureAwait(true);
                clientA.IsConnected.Should().BeFalse();
                clientA.IsUdpActive.Should().BeFalse();
                clientA.LinkState.Should().Be(SessionLinkState.Reconnecting, "the hero is not back, so the player is told it is being brought back");
                clientA.IsReady.Should().BeTrue("local world simulation stays alive while reconnecting");

                await Eventually.UntilAsync(
                    () => clientA.IsConnected && clientA.IsAuthenticated && clientA.IsUdpActive,
                    "the client reconnects, signs in again and restores UDP",
                    async () =>
                    {
                        clockA.Advance(TimeSpan.FromSeconds(0.25));
                        clientA.Update(0.25, Vector2.Zero, sprint: false);
                        world.StepFixedTick();
                        // The host saves as it runs. A world alone refuses the stored row while a newer one waits (ADR-138).
                        await world.FlushDirtyPersistenceAsync().ConfigureAwait(true);
                    },
                    pauseMilliseconds: 35).ConfigureAwait(true);

                clientA.IsConnected.Should().BeTrue("OFFLINE state must automatically reconnect TCP");
                clientA.IsAuthenticated.Should().BeTrue("reconnect must re-authenticate session");
                clientA.IsUdpActive.Should().BeTrue("reconnect must restore authenticated UDP");
                clientA.LinkState.Should().Be(SessionLinkState.Online);

                // 6. Logout disconnects UDP cleanly and allows subsequent re-login.
                await clientA.LogoutAsync().ConfigureAwait(true);
                clientA.IsReady.Should().BeFalse();
                clientA.IsUdpActive.Should().BeFalse();
                clientA.IsAuthenticated.Should().BeFalse();

                AuthenticationOutcome relogin = await clientA.LoginAsync("127.0.0.1", tcpPort, "playerA", "password123").ConfigureAwait(true);
                relogin.Succeeded.Should().BeTrue();
            }
            finally
            {
                await clientA.DisposeAsync().ConfigureAwait(true);
                await clientB.DisposeAsync().ConfigureAwait(true);
                await app.DeactivateAsync(CancellationToken.None).ConfigureAwait(true);
                await app.DisposeAsync().ConfigureAwait(true);
            }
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

    [Fact]
    public async Task StreamAndMaterialize_OverworldAndCaverns_PopulatesCavePortalsAndBakesNonEmptyGeometry()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-cave-portal-render-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));

                ProceduralWorldGenerator probeGen = new(1337UL);
                probeGen.Caves.TryFindNearest(0, 0, maxCellRadius: 8, out CaveEntranceSite site).Should().BeTrue();
                Vector2 portalWorldPos = new((site.TileX + 0.5f) * 32f, (site.TileY + 1 + 0.5f) * 32f);

                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 7UL,
                    worldId: "overworld",
                    worldKind: WorldKind.Overworld,
                    generatorKind: "procedural",
                    worldSeed: 1337UL,
                    frequency: 0.0008f,
                    position: portalWorldPos));

                ChunkWorld2D overworld = session.ReplicatedWorld.ChunkWorld!;
                overworld.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile entranceTile).Should().BeTrue();
                entranceTile.Type.Should().Be(StructureKind.CaveEntrance);
                overworld.Records.TryGetRecord(site.TileX, site.TileY, out StructureRecord entranceRecord).Should().BeTrue();
                entranceRecord.FloorBeneath.Should().Be(StructureKind.None);
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        overworld.Buildings.TryGetStructure(site.TileX + dx, site.TileY + dy, out _).Should().BeFalse(
                            "natural cave entrances must not pave surrounding terrain with StoneFloor");
                    }
                }

                int portalCx = Chunk2D.ToChunkCoord(site.TileX);
                int portalCy = Chunk2D.ToChunkCoord(site.TileY);
                session.ReplicatedWorld.Changed.Whole.Should().Contain((portalCx, portalCy));

                IVectorArtLibrary? art = VectorArtLibrary.LoadOrDefault();
                art.Should().NotBeNull();
                ChunkGeometryBaker baker = new();
                ChunkMeshBuilder builder = new();
                baker.Bake(builder, overworld.Chunks.GetOrCreate(portalCx, portalCy), overworld, art);
                builder.VertexCount.Should().BeGreaterThan(0);

                // Verify subterranean CaveExit materializes and bakes cleanly in "caverns".
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 8UL,
                    worldId: "caverns",
                    worldKind: WorldKind.Dungeon,
                    generatorKind: "cavern",
                    worldSeed: 1337UL,
                    frequency: 0.0008f,
                    position: portalWorldPos));

                ChunkWorld2D caverns = session.ReplicatedWorld.ChunkWorld!;
                caverns.Buildings.TryGetStructure(site.TileX, site.TileY, out StructureTile exitTile).Should().BeTrue();
                exitTile.Type.Should().Be(StructureKind.CaveExit);
                caverns.Records.TryGetRecord(site.TileX, site.TileY, out StructureRecord exitRecord).Should().BeTrue();
                exitRecord.FloorBeneath.Should().Be(StructureKind.None);

                ChunkMeshBuilder cavernBuilder = new();
                baker.Bake(cavernBuilder, caverns.Chunks.GetOrCreate(portalCx, portalCy), caverns, art);
                cavernBuilder.VertexCount.Should().BeGreaterThan(0);
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ZoneTransfer_OutOfTheTower_ClearsTheRunDisplay()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), "carbon-tower-" + Guid.NewGuid().ToString("N"));
        MultiplayerSession session = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = cacheDir });
        await using (session.ConfigureAwait(true))
        {
            using Contracts.Adventures.Towers.S2C.TowerChangedEvent push = new() { Phase = Contracts.Adventures.Towers.TowerPhase.Fighting, Floor = 3, SecondsLeft = 100 };
            session.Feature<TowerSession>().OnStatus(push);
            session.Tower.View.IsRunning.Should().BeTrue();

            using Contracts.Maps.Travel.S2C.WorldZoneTransferredEvent home = new()
            {
                PlayerNetworkId = 10UL,
                WorldId = "skyhaven",
                WorldKind = WorldKind.TownHub,
                GeneratorKind = "skyhaven",
                WorldSeed = 50501UL,
                Frequency = 0.02f,
            };
            session.Feature<WorldJourney>().OnWorldZoneTransferredEvent(home);

            session.Tower.View.IsRunning.Should().BeFalse();
        }
    }

    [Fact]
    public async Task EnterWorldAndZoneTransfer_PreserveInitialEntitySpawnsWhenSpawnArrivesConcurrently()
    {
        string cacheDir = Path.Combine(Path.GetTempPath(), $"carbon-spawn-race-{Guid.NewGuid():N}");
        try
        {
            MultiplayerSession session = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = cacheDir });
            await using (session.ConfigureAwait(true))
            {
                session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));

                // Enter an initial world so IsReady is true, then trigger OnWorldZoneTransferForTesting followed
                // immediately by an EntityEnteredViewEvent on the network thread before the main thread drains ApplyZoneTransfer.
                session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
                    playerNetworkId: 9UL,
                    worldId: "skyhaven",
                    worldKind: WorldKind.TownHub,
                    generatorKind: "skyhaven",
                    worldSeed: 50501UL,
                    frequency: 0.02f,
                    position: Vector2.Zero));

                using Contracts.Maps.Travel.S2C.WorldZoneTransferredEvent transfer = new()
                {
                    PlayerNetworkId = 10UL,
                    WorldId = "overworld",
                    WorldKind = WorldKind.Overworld,
                    GeneratorKind = "procedural",
                    WorldSeed = 1337UL,
                    Frequency = 0.0008f,
                    PositionX = 100f,
                    PositionY = 100f,
                    ServerTick = 50UL,
                };
                session.Feature<WorldJourney>().OnWorldZoneTransferredEvent(transfer);

                using Contracts.Entities.Presence.S2C.EntityEnteredViewEvent spawn = new()
                {
                    NetworkId = 9001UL,
                    Kind = Contracts.Entities.Presence.EntityKind.Monster,
                    ArchetypeId = 101,
                    Name = "Wild Slime",
                    PositionX = 132f,
                    PositionY = 100f,
                    Radius = 7f,
                    CurrentHealth = 50f,
                    MaxHealth = 50f,
                    Level = 1,
                };
                session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);

                session.Update(1.0 / 30.0, Vector2.Zero, sprint: false);

                session.RemoteEntities.Should().ContainSingle(e => e.NetworkId == 9001UL && e.Kind == Contracts.Entities.Presence.EntityKind.Monster);
            }
        }
        finally
        {
            if (Directory.Exists(cacheDir))
            {
                Directory.Delete(cacheDir, recursive: true);
            }
        }
    }

    private static ushort AllocateFreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort AllocateFreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}
