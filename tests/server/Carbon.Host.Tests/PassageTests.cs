// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity.Characters;
using Carbon.Maps.Caverns;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Worlds;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A way out of a world leads to one world (ADR-227 D3): what a hand-made packet names is checked against it, and the way
/// home is written on entering from the surface alone (D4).
/// </summary>
public sealed class PassageTests
{
    private const ulong Conn = 72UL;

    // A second land under a roof that no cave mouth leads to: it grows the town, on a seed of its own.
    private const string Vault =
        """{ "worldId": "vault", "worldKind": "Dungeon", "generatorKind": "skyhaven", "worldSeed": 9, "tileSize": 32, "frequency": 0.02 },""";

    [Fact]
    public async Task ACaveMouth_AskedForAWorldItDoesNotLeadTo_IsRefused()
    {
        WorldDirectory directory = await CreateAsync(CatalogWithAVault()).ConfigureAwait(true);
        AuthoritativeWorld overworld = World(directory, "overworld");
        CaveEntranceSite site = FindCave();
        Enter(directory, "overworld", Mouth(site));

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "vault", site.TileX, site.TileY).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Invalid);
        directory.ResolveForConnection(Conn).Should().BeSameAs(overworld);
    }

    [Fact]
    public async Task ACaveMouth_AskedForByTheTileBesideIt_IsRefused()
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld overworld = World(directory, "overworld");
        CaveEntranceSite site = FindCave();
        Enter(directory, "overworld", Mouth(site));

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "caverns", site.TileX + 1, site.TileY).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.NotFound);
        directory.ResolveForConnection(Conn).Should().BeSameAs(overworld);
    }

    [Fact]
    public async Task ACaveMouth_AskedForFromAfar_IsRefused()
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        AuthoritativeWorld overworld = World(directory, "overworld");
        CaveEntranceSite site = FindCave();
        Enter(directory, "overworld", Mouth(site) + new Vector2(0f, 20f * 32f));

        WorldTransferOutcome outcome = await directory.SubmitPortalInteractAsync(Conn, "caverns", site.TileX, site.TileY).ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.OutOfRange);
        directory.ResolveForConnection(Conn).Should().BeSameAs(overworld);
    }

    [Fact]
    public async Task MovedFromTheTownIntoTheMine_KeepsTheStoredWayHome()
    {
        WorldDirectory directory = await CreateAsync(WorldTemplateCatalog.LoadEmbedded()).ConfigureAwait(true);
        CharacterRecord hero = Enter(directory, "skyhaven", new Vector2(16f, 16f), home: new Vector2(64f, 96f));

        WorldTransferOutcome outcome = await directory.Operator.SubmitAdminWorldTransferAsync(Conn, "caverns").ConfigureAwait(true);

        outcome.Status.Should().Be(OpStatus.Ok);
        World(directory, "caverns").TrySnapshotAndLeaveForTransfer(Conn, out CharacterRecord? left, out _, out _).Should().BeTrue();
        left!.ReturnWorldId.Should().Be(hero.ReturnWorldId);
        (left.ReturnPositionX, left.ReturnPositionY).Should().Be((64f, 96f));
    }

    private static async Task<WorldDirectory> CreateAsync(WorldTemplateCatalog catalog)
    {
        WorldDirectory directory = new(catalog, template => TestWorld.Dependencies(template, new TestSinks()));
        await directory.InitializeAllFromStoreAsync().ConfigureAwait(true);
        return directory;
    }

    private static WorldTemplateCatalog CatalogWithAVault()
    {
        using Stream stream = typeof(WorldTemplateCatalog).Assembly.GetManifestResourceStream("Carbon.Maps.Worlds.worlds.json")!;
        using StreamReader reader = new(stream);
        return WorldTemplateCatalog.LoadFromJson(reader.ReadToEnd().Replace("\"worlds\": [", "\"worlds\": [" + Vault, StringComparison.Ordinal));
    }

    private static AuthoritativeWorld World(WorldDirectory directory, string worldId)
    {
        directory.TryGetWorld(worldId, out AuthoritativeWorld? world).Should().BeTrue();
        return world!;
    }

    private static Vector2 Mouth(CaveEntranceSite site) => new((site.TileX + 0.5f) * 32f, (site.TileY + 1.35f) * 32f);

    private static CharacterRecord Enter(WorldDirectory directory, string worldId, Vector2 position, Vector2? home = null)
    {
        CharacterRecord hero = new(
            Guid.NewGuid(), Guid.NewGuid(), "Traveller", 1, new CharacterLook(1, 0, []), position.X, position.Y, 100f, 100f, 0, [],
            ManualClock.DefaultStart, WorldId: worldId);
        if (home is { } place)
        {
            hero = hero with { ReturnWorldId = "overworld", ReturnPositionX = place.X, ReturnPositionY = place.Y, HasReturnPosition = true };
        }

        directory.TryEnterWorld(Conn, hero).Status.Should().Be(OpStatus.Ok);
        return hero;
    }

    private static CaveEntranceSite FindCave()
    {
        CaveEntranceResolver caves = new ProceduralWorldGenerator(1337UL).Caves;
        for (int cy = -5; cy <= 5; cy++)
        {
            for (int cx = -5; cx <= 5; cx++)
            {
                if (caves.GetCell(cx, cy) is { Exists: true } site)
                {
                    return site;
                }
            }
        }

        throw new InvalidOperationException("No cave near the origin.");
    }
}
