// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Security;
using Carbon.Application.World;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Economy;
using Carbon.Infrastructure.Persistence;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>
/// The world of the building scenes: laid plain south and east of the spawn, players with any bag, and what is written
/// down about the pieces, frames, records, chunk revisions, bags, ground stacks, plots and chunk rows.
/// </summary>
internal sealed class BuildYard(TranscriptSink text, ManualClock clock, GameEconomy economy, int scene)
{
    private readonly ScriptCast _cast = new(clock, economy, scene);
    private readonly HashSet<(int X, int Y)> _chunks = [];
    private PersistenceStores _stores = null!;

    public AuthoritativeWorld World { get; private set; } = null!;

    public ScriptStage Stage { get; private set; } = null!;

    public StructureCatalog Catalog { get; set; } = StructureCatalog.LoadEmbedded();

    public async Task OpenAsync(PersistenceStores stores)
    {
        _stores = stores;
        await this.RestartAsync().ConfigureAwait(false);
    }

    /// <summary>Starts the next world on the store, as the host does after a stop.</summary>
    public async Task RestartAsync()
    {
        string config = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        string farming = await File.ReadAllTextAsync(Path.Combine(config, "farming.json")).ConfigureAwait(false);
        string odds = await File.ReadAllTextAsync(Path.Combine(config, "farming_odds.json")).ConfigureAwait(false);
        this.World = TestWorld.Create(text, d => d with
        {
            WorldKind = WorldKind.Overworld,
            Economy = economy,
            ChunkDeltaStore = _stores.ChunkDeltas,
            CharacterStore = _stores.Characters,
            FarmPlots = _stores.FarmPlots,
            WorldRows = _stores.WorldRows,
            Farming = FarmingRules.LoadFromJson(farming),
            FarmingOdds = FarmingRules.LoadOdds(odds),
            StructureCatalog = this.Catalog,
            Creatures = TestCreatures.WithoutWanderers(),
            Entropy = TestGameplayEntropy.Create(302UL),
            Time = clock,
        });
        await this.World.InitializeFromStoreAsync().ConfigureAwait(false);
        this.Stage = new ScriptStage(clock, this.World.StepFixedTick);
    }

    public async Task<CharacterRecord> CreateAsync(string name, bool creative, params (string Code, int Count)[] bag)
    {
        CharacterRecord record = _cast.Character(
            name, "overworld", this.World.DefaultSpawnWorldPosition, 0L,
            [.. bag.Select((stock, slot) => (slot, _cast.Item(stock.Code, stock.Count)))]);
        if (creative)
        {
            record = record with { Flags = record.Flags | CharacterTraits.CreativeMode };
        }

        (await _stores.Accounts.TryCreateAsync(new AccountRecord(record.AccountId, name, name, new PasswordVerifier(string.Empty), clock.Now, false))
            .ConfigureAwait(false)).Should().BeTrue();
        (await _stores.Characters.TryCreateAsync(record).ConfigureAwait(false)).Should().BeTrue();
        return record;
    }

    /// <summary>Enters a character, as the store holds them.</summary>
    public async Task EnterAsync(ulong who, CharacterRecord record)
    {
        await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        CharacterRecord saved = (await _stores.Characters.FindByIdAsync(record.Id).ConfigureAwait(false))!;
        text.Note("enter", this.World.TryEnterWorld(who, saved));
        this.Stage.Step(2);
    }

    public void Grant(CharacterRecord owner, CharacterRecord guest) =>
        this.World.LoadBuildPermissions([(StructureOwners.OwnerIdOf(owner.Id), StructureOwners.OwnerIdOf(guest.Id))]);

    /// <summary>Lays flat plain over the rectangle.</summary>
    public void Plain(int left, int top, int width, int height)
    {
        for (int y = top; y < top + height; y++)
        {
            for (int x = left; x < left + width; x++)
            {
                if (!this.World.Chunks.Buildings.TryGetStructure(x, y, out _))
                {
                    this.World.Chunks.LayTile(x, y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
                }
            }
        }
    }

    public void Lay(int x, int y, BiomeKind biome, byte height = 0) =>
        this.World.Chunks.LayTile(x, y, new MapTile(biome, 0.5f, 0.5f, 0.5f, false, height));

    /// <summary>
    /// Finds the first rectangle at or south of the given one without a tree or a rock on it, and lays it flat.
    /// </summary>
    public (int X, int Y) Open(int left, int top, int width, int height)
    {
        for (int tries = 0; tries < 400; tries++, top++)
        {
            if (this.IsOpen(left, top, width, height))
            {
                this.Plain(left, top, width, height);
                return (left, top);
            }
        }

        throw new InvalidOperationException($"no open ground south of ({left},{top})");
    }

    private bool IsOpen(int left, int top, int width, int height)
    {
        for (int y = top; y < top + height; y++)
        {
            for (int x = left; x < left + width; x++)
            {
                if (this.World.Chunks.Props.TryGetPropAt(x, y, out _) || this.World.Chunks.Buildings.TryGetStructure(x, y, out _))
                {
                    return false;
                }
            }
        }

        return true;
    }

    public (int X, int Y) Spawn() => (
        (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.X / 32f),
        (int)MathF.Floor(this.World.DefaultSpawnWorldPosition.Y / 32f));

    public void Stand(ulong who, int x, int y)
    {
        ScriptStage.Move(this.World, who, ScriptStage.Centre(x, y));
        this.Stage.Step(2);
    }

    public void Own(CharacterRecord owner, int x, int y, StructureKind kind, StructureRotation rotation = StructureRotation.North)
    {
        this.World.PlaceOwnedStructure(owner.Id, x, y, kind, rotation).Should().Be(BuildOutcomeCode.Ok, $"{kind} fits at ({x},{y})");
        text.Note("own", kind, x, y);
    }

    /// <summary>Swings at a tile with the item of a hotbar slot and lets the swing and its cooldown pass.</summary>
    public void Swing(ulong who, byte slot, int x, int y)
    {
        text.Note("swing", who, slot, x, y, this.World.EnqueueAttackInput(who, 0UL, ScriptStage.Centre(x, y), slot));
        this.Stage.Step(2 * TestWorld.TickRate);
    }

    public void Pass(int seconds) => this.Stage.Step(seconds * TestWorld.TickRate);

    /// <summary>Writes what stands, is framed and is owned on the rectangle, and the revisions of its chunks.</summary>
    public void Tiles(string label, int left, int top, int width, int height)
    {
        for (int y = top; y < top + height; y++)
        {
            for (int x = left; x < left + width; x++)
            {
                _ = _chunks.Add((Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
                if (this.World.Chunks.Buildings.TryGetStructure(x, y, out StructureTile tile))
                {
                    _ = this.World.Chunks.Records.TryGetRecord(x, y, out StructureRecord record);
                    text.Note("yard tile", label, x, y, tile, record, this.World.Chunks.Buildings.Roofs.IsNoRoofAt(x, y));
                }

                if (this.World.Chunks.SiteBook.TryGetSiteAt(x, y, out int ax, out int ay, out ConstructionSite site) && ax == x && ay == y)
                {
                    text.Note("yard site", label, x, y, site.Type, site.Rotation, site.OwnerId, site.Stage, site.WorkDone, site.IsReplacement);
                    for (int i = 0; i < site.DeliveryCount; i++)
                    {
                        text.Note("yard delivery", label, x, y, site.DeliveryAt(i).ItemId, site.DeliveryAt(i).Quantity);
                    }
                }
            }
        }

        foreach ((int cx, int cy) in _chunks.OrderBy(c => c.Y).ThenBy(c => c.X))
        {
            uint revision = this.World.Chunks.TryGetDelta(cx, cy, out ChunkDelta? delta) && delta is not null ? delta.Revision : 0U;
            text.Note("yard revision", label, cx, cy, revision);
        }
    }

    public void Bags(params ulong[] who)
    {
        foreach (ulong one in who)
        {
            ScriptNotes.Bag(text, this.World, one);
        }
    }

    public void Ground(string label)
    {
        foreach ((uint id, int quantity) in this.World.LyingLoot.Entries.Select(e => (e.Item.ItemId, (int)e.Item.Quantity)).Order())
        {
            text.Note("yard ground", label, id, quantity);
        }
    }

    /// <summary>Writes the plots the store holds, once the world has written what it owes.</summary>
    public async Task WritePlotsAsync(string label)
    {
        await this.World.FlushDirtyPersistenceAsync().ConfigureAwait(false);
        this.Pass(1);
        foreach (FarmPlotRecord plot in (await _stores.FarmPlots.LoadAsync("overworld").ConfigureAwait(false)).OrderBy(p => p.TileY).ThenBy(p => p.TileX))
        {
            text.Note("yard plot", label, plot);
        }
    }

    /// <summary>Stops the world as the host does and writes the plots and chunk rows the store holds.</summary>
    public async Task WriteStoreAsync()
    {
        await this.WritePlotsAsync("stopped").ConfigureAwait(false);
        await ScriptNotes.RowsAsync(text, _stores).ConfigureAwait(false);
    }
}
