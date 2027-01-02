// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common.Worlds;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Simulation.ECS.Components;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-228 D11: a blast passes over what stands behind a cracked wall that stands.</summary>
public sealed class BlastRocksHiddenChamberTests
{
    private const int Burnt = TestWorld.TickRate * 5;
    private const float Tile = 32f;

    [Fact]
    public void ASmallChargeBesideAStandingWall_LeavesTheBoulderBehindIt_AndTellsNobodyOfIt()
    {
        Chamber c = new();

        c.GoOff("small_charge");

        c.Whole(c.Behind).Should().BeTrue();
        c.H.Sinks.PropChanges.Should().NotContain(p => p.TileX == c.Behind.X && p.TileY == c.Behind.Y);
        c.Whole(c.Wall).Should().BeTrue("the small charge has not the wall's tier");
    }

    [Theory]
    [InlineData("iron_charge")]
    [InlineData("ember_charge")]
    public void TheChargeThatOpensTheWall_LeavesWhatWasBehindIt_AndTheNextOneBreaksIt(string charge)
    {
        Chamber c = new();

        c.GoOff(charge);

        c.Broken(c.Wall).Should().BeTrue();
        c.Whole(c.Behind).Should().BeTrue("the wall stood when the charge went off");
        c.H.Sinks.PropChanges.Should().NotContain(p => p.TileX == c.Behind.X && p.TileY == c.Behind.Y);

        c.GoOff("small_charge");

        c.Broken(c.Behind).Should().BeTrue();
    }

    // The hero stands beside one tile of a chamber's wall, with a boulder behind that tile, corner to corner with them.
    private sealed class Chamber
    {
        private readonly (int X, int Y) _stand;

        public Chamber()
        {
            this.H = new ActionHarness(world: d => d with
            {
                WorldKind = WorldKind.Dungeon,
                GeneratorKind = WorldGeneratorKinds.Cavern,
                WorldSeed = 1337UL,
            });
            (this.Wall, this.Behind, _stand) = Find((CavernWorldGenerator)this.H.World.Chunks.Generator);
            for (int dy = -4; dy <= 4; dy++)
            {
                for (int dx = -4; dx <= 4; dx++)
                {
                    (int x, int y) = (_stand.X + dx, _stand.Y + dy);
                    _ = this.ChunkAt(x, y).Props.RemoveAll(p =>
                        p.LocalTileX == Chunk2D.ToLocalCoord(x) && p.LocalTileY == Chunk2D.ToLocalCoord(y) && p.Type != MapPropKind.CrackedWall);
                }
            }

            this.H.World.Chunks.LayTile(_stand.X, _stand.Y, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, false, 0));
            this.ChunkAt(this.Behind.X, this.Behind.Y).Props.Add(MapProp.Create(
                MapPropKind.Boulder,
                new PropSite((Chunk2D.ToLocalCoord(this.Behind.X), Chunk2D.ToLocalCoord(this.Behind.Y)), Middle(this.Behind)),
                10f,
                isSolid: true,
                default));
            this.H.Simulation.Entities.SetTransform(this.H.Player.Entity, new Transform2D(Middle(_stand)));
            this.Whole(this.Wall).Should().BeTrue("the chamber is closed");
        }

        public ActionHarness H { get; }

        public (int X, int Y) Wall { get; }

        public (int X, int Y) Behind { get; }

        // Set down at the hero's own feet.
        public void GoOff(string charge)
        {
            this.H.Hold(new ItemSlot((ushort)this.H.Rules.ItemCatalog.ResolveId(charge), 1));
            PlayerState hero = this.H.Player;
            hero.PendingAttackAbility = 0;
            hero.PendingAttackAim = Middle(_stand);
            hero.HasPendingAttack = true;
            _ = this.H.Attack();
            hero.Inventory.GetSlot(0).IsEmpty.Should().BeTrue("the charge was set down");
            this.H.Step(Burnt);
        }

        public bool Whole((int X, int Y) tile) =>
            this.Prop(tile).Destructibility.CurrentDurability == this.Prop(tile).Destructibility.MaxDurability;

        public bool Broken((int X, int Y) tile) => this.Prop(tile).Destructibility.IsDestroyed;

        private MapProp Prop((int X, int Y) tile)
        {
            this.H.World.Chunks.Props.TryGetPropAt(tile.X, tile.Y, out MapProp prop).Should().BeTrue();
            return prop;
        }

        private Chunk2D ChunkAt(int x, int y) => this.H.World.Chunks.Chunks.GetOrCreate(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y));

        private static Vector2 Middle((int X, int Y) tile) => new((tile.X + 0.5f) * Tile, (tile.Y + 0.5f) * Tile);

        private static ((int X, int Y) Wall, (int X, int Y) Behind, (int X, int Y) Stand) Find(CavernWorldGenerator caverns)
        {
            (int X, int Y)[] sides = [(1, 0), (-1, 0), (0, 1), (0, -1)];
            for (int cy = -4; cy <= 4; cy++)
            {
                for (int cx = -4; cx <= 4; cx++)
                {
                    if (caverns.HiddenChamberOf(cx, cy) is not { } chamber)
                    {
                        continue;
                    }

                    foreach ((int wx, int wy) in chamber.Wall)
                    {
                        foreach ((int nx, int ny) in sides)
                        {
                            foreach ((int sx, int sy) in sides)
                            {
                                (int X, int Y) behind = (wx + nx, wy + ny);
                                (int X, int Y) stand = (wx + sx, wy + sy);
                                if ((nx * sx) + (ny * sy) == 0 && chamber.Contains(behind.X, behind.Y) &&
                                    !chamber.Contains(stand.X, stand.Y) && !chamber.Wall.Contains(stand))
                                {
                                    return ((wx, wy), behind, stand);
                                }
                            }
                        }
                    }
                }
            }

            throw new InvalidOperationException("No chamber of the seed has room beside its wall.");
        }
    }
}
