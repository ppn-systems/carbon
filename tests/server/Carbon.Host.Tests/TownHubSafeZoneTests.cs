// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Security;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Maps.Building;
using Carbon.Progression.Skills;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// ADR-050 D1: a <see cref="WorldKind.TownHub"/> (Skyhaven) is a safe zone. The server rejects combat input, structure
/// placement and prop harvesting there, while the Overworld keeps accepting them.
/// </summary>
public sealed class TownHubSafeZoneTests
{
    private const ulong Conn = 901UL;

    [Fact]
    public async Task EnqueueAttackInput_InTownHub_ReturnsForbidden()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.TownHub);

        f.World.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, 0).Should().Be(OpStatus.Forbidden);
        f.World.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, AbilityInputEncoding.EncodeSkill(SkillCatalog.WhirlwindId))
            .Should().Be(OpStatus.Forbidden);
        f.World.HasPendingAttackForConnection(Conn).Should().BeFalse("a safe-zone attack must not queue for the tick");
    }

    [Fact]
    public async Task TryPlaceStructure_InTownHub_ReturnsForbidden()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.TownHub);

        WorldMutationOutcome outcome = f.World.TryPlaceStructure(Conn, 1, 1, StructureKind.WoodWall);

        outcome.Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task TryPlaceStructureBatch_InTownHub_ReturnsForbidden()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.TownHub);

        WorldMutationOutcome outcome = f.World.TryPlaceStructureBatch(Conn, [(1, 1), (2, 1)], StructureKind.WoodWall);

        outcome.Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task TryHarvestProp_InTownHub_ReturnsForbidden()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.TownHub);

        WorldMutationOutcome outcome = f.World.TryHarvestProp(Conn, 1, 1);

        outcome.Status.Should().Be(OpStatus.Forbidden);
    }

    [Fact]
    public async Task EnqueueAttackInput_InOverworld_ReturnsOk()
    {
        using Fixture f = await Fixture.CreateAsync(WorldKind.Overworld);

        f.World.EnqueueAttackInput(Conn, 0UL, Vector2.Zero, 0).Should().Be(OpStatus.Ok);
        f.World.HasPendingAttackForConnection(Conn).Should().BeTrue();
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string _dbPath;
        private readonly CarbonDatabase _factory;

        private Fixture(string dbPath, CarbonDatabase factory, AuthoritativeWorld world)
        {
            _dbPath = dbPath;
            _factory = factory;
            this.World = world;
        }

        public AuthoritativeWorld World { get; }

        public static async Task<Fixture> CreateAsync(WorldKind kind)
        {
            string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-townhub-safezone-{Guid.NewGuid():N}.db");
            CarbonDatabase factory = CarbonDatabase.CreateInMemory();

            bool isHub = kind == WorldKind.TownHub;
            string worldId = isHub ? "skyhaven" : "overworld";
            CharacterStore characters = factory.Characters;
            AuthoritativeWorld world = TestWorld.Create(new TestSinks(), d => d with
            {
                WorldId = worldId,
                WorldKind = kind,
                GeneratorKind = isHub ? "skyhaven" : "procedural",
                WorldSeed = isHub ? 50501UL : 1337UL,
                Frequency = isHub ? 0.02f : 0.0008f,
                ChunkDeltaStore = factory.ChunkDeltas,
                CharacterStore = characters,
                WorldRows = TestWorld.EphemeralDatabase.WorldRows,
            });
            await world.InitializeFromStoreAsync().ConfigureAwait(true);

            Guid accountId = Guid.NewGuid();
            _ = await factory.Accounts.TryCreateAsync(new AccountRecord(
                accountId,
                "safezone",
                "SAFEZONE",
                new PasswordVerifier(string.Empty),
                ManualClock.DefaultStart,
                false)).ConfigureAwait(true);

            CharacterRecord hero = new(
                Guid.NewGuid(),
                accountId,
                "Guardian",
                1,
                new CharacterLook(1, 0, []),
                0f,
                0f,
                100f,
                100f,
                0,
                [],
                ManualClock.DefaultStart,
                WorldId: worldId);
            _ = await characters.TryCreateAsync(hero).ConfigureAwait(true);

            world.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
            return new Fixture(dbPath, factory, world);
        }

        public void Dispose()
        {
            _factory.Dispose();
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
    }
}
