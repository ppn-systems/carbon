// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using Carbon.Physics.Obstacles;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class CliffCollisionAlignmentTests
{
    private const float TileSize = 32f;
    private const float EntityRadius = 7f;
    private const float InvSqrt2 = 0.70710678f;

    [Fact]
    public void ResolveCircleCollision_HighGroundWalkingSouth_StopsAtVisualCliffLip()
    {
        ChunkWorld2D world = CreateWorld((tx, ty) => (byte)(ty <= 5 ? 1 : 0));
        Vector2 pos = new((5 * TileSize) + 16f, (5 * TileSize) + 4f);

        for (int step = 0; step < 30; step++)
        {
            pos.Y += 2f;
            _ = world.Physics.ResolveCircleCollision(ref pos, EntityRadius, uint.MaxValue, out _);
        }

        float expectedLipY = (6 * TileSize) - TopographyRules.CliffFaceHeight;
        Assert.True(
            pos.Y + EntityRadius <= expectedLipY + 1e-3f,
            $"Expected foot Y ({pos.Y + EntityRadius:0.00}) to stay above cliff lip ({expectedLipY:0.00}).");
        Assert.True(pos.Y >= (5 * TileSize) + 4f, "Entity should still advance down to the cliff lip.");
    }

    [Fact]
    public void ResolveCircleCollision_HighGroundSouthwestChamfer_SlidesOnTopRightSide()
    {
        // Tile (5, 5) has HeightLevel 1, North (5, 4) = 1, East (6, 5) = 1, West (4, 5) = 0, South (5, 6) = 0 -> SW chamfer.
        ChunkWorld2D world = CreateWorld((tx, ty) =>
            (byte)(tx >= 5 && ty <= 5 ? 1 : 0));

        Vector2 p0 = new(5 * TileSize, (5 * TileSize) - TopographyRules.CliffFaceHeight);
        Vector2 lipNormal = new(InvSqrt2, -InvSqrt2);

        // Approach from inside tile (5, 5) diagonally down-left toward the chamfered cut-away.
        Vector2 insideStart = new((5 * TileSize) + 24f, (5 * TileSize) + 4f);
        for (int step = 0; step < 30; step++)
        {
            insideStart += new Vector2(-1.5f, 1.5f);
            _ = world.Physics.ResolveCircleCollision(ref insideStart, EntityRadius, uint.MaxValue, out _);
            float distFromLip = Vector2.Dot(insideStart - p0, lipNormal);
            Assert.True(
                distFromLip >= EntityRadius - 1e-3f,
                $"At step {step}, distance from SW cliff lip ({distFromLip:0.000}) fell below radius ({EntityRadius}).");
        }

        // Approach from northern neighbor (5, 4) where the chamfer top corner extends CliffFaceHeight upward.
        Vector2 northApproach = new((5 * TileSize) + 10f, (5 * TileSize) - 24f);
        for (int step = 0; step < 25; step++)
        {
            northApproach += new Vector2(0f, 1.5f);
            _ = world.Physics.ResolveCircleCollision(ref northApproach, EntityRadius, uint.MaxValue, out _);
            float distFromLip = Vector2.Dot(northApproach - p0, lipNormal);
            Assert.True(
                distFromLip >= EntityRadius - 1e-3f,
                $"From north neighbor at step {step}, distance from SW cliff lip ({distFromLip:0.000}) fell below radius.");
        }
    }

    [Fact]
    public void ResolveCircleCollision_HighGroundSoutheastChamfer_SlidesOnTopLeftSide()
    {
        // Tile (5, 5) has HeightLevel 1, North (5, 4) = 1, West (4, 5) = 1, East (6, 5) = 0, South (5, 6) = 0 -> SE chamfer.
        ChunkWorld2D world = CreateWorld((tx, ty) =>
            (byte)(tx <= 5 && ty <= 5 ? 1 : 0));

        Vector2 p0 = new(5 * TileSize, (6 * TileSize) - TopographyRules.CliffFaceHeight);
        Vector2 lipNormal = new(-InvSqrt2, -InvSqrt2);

        Vector2 pos = new((5 * TileSize) + 8f, (5 * TileSize) + 4f);
        for (int step = 0; step < 30; step++)
        {
            pos += new Vector2(1.5f, 1.5f);
            _ = world.Physics.ResolveCircleCollision(ref pos, EntityRadius, uint.MaxValue, out _);
            float distFromLip = Vector2.Dot(pos - p0, lipNormal);
            Assert.True(
                distFromLip >= EntityRadius - 1e-3f,
                $"At step {step}, distance from SE cliff lip ({distFromLip:0.000}) fell below radius ({EntityRadius}).");
        }
    }

    [Fact]
    public void ResolveCircleCollision_LandingInsideCliffFace_PushesBackToHighGround()
    {
        // Case 1: Straight South cliff band
        ChunkWorld2D straightWorld = CreateWorld((tx, ty) => (byte)(ty <= 5 ? 1 : 0));
        Vector2 inSouthFace = new((5 * TileSize) + 16f, (6 * TileSize) - 6f);
        bool straightCollided = straightWorld.Physics.ResolveCircleCollision(ref inSouthFace, EntityRadius, uint.MaxValue, out _);

        Assert.True(straightCollided);
        Assert.True(inSouthFace.Y + EntityRadius <= (6 * TileSize) - TopographyRules.CliffFaceHeight + 1e-3f);

        // Case 2: SW chamfered quad interior
        ChunkWorld2D swWorld = CreateWorld((tx, ty) => (byte)(tx >= 5 && ty <= 5 ? 1 : 0));
        Vector2 p0 = new(5 * TileSize, (5 * TileSize) - TopographyRules.CliffFaceHeight);
        Vector2 lipNormal = new(InvSqrt2, -InvSqrt2);
        Vector2 inChamfer = new((5 * TileSize) + 18f, (5 * TileSize) + 12f);
        bool chamferCollided = swWorld.Physics.ResolveCircleCollision(ref inChamfer, EntityRadius, uint.MaxValue, out _);

        Assert.True(chamferCollided);
        Assert.True(Vector2.Dot(inChamfer - p0, lipNormal) >= EntityRadius - 1e-3f);
    }

    [Fact]
    public void ResolveCircleCollision_AirborneJumping_TraversesSouthAndChamferCliffs()
    {
        uint jumpMask = uint.MaxValue & ~TerrainMask.Grounded;
        Assert.True(TerrainMask.IsJumping(jumpMask));

        ChunkWorld2D straightWorld = CreateWorld((tx, ty) => (byte)(ty <= 5 ? 1 : 0));
        Vector2 southJump = new((5 * TileSize) + 16f, (5 * TileSize) + 10f);
        for (int step = 0; step < 15; step++)
        {
            southJump.Y += 2f;
            bool hit = straightWorld.Physics.ResolveCircleCollision(ref southJump, EntityRadius, jumpMask, out _);
            Assert.False(hit);
        }

        Assert.True(southJump.Y > 6 * TileSize);

        ChunkWorld2D swWorld = CreateWorld((tx, ty) => (byte)(tx >= 5 && ty <= 5 ? 1 : 0));
        Vector2 diagJump = new((5 * TileSize) + 16f, (5 * TileSize) + 10f);
        for (int step = 0; step < 15; step++)
        {
            diagJump += new Vector2(-1.5f, 1.5f);
            bool hit = swWorld.Physics.ResolveCircleCollision(ref diagJump, EntityRadius, jumpMask, out _);
            Assert.False(hit);
        }

        Assert.True(diagJump.X < 5 * TileSize);
    }

    [Fact]
    public void ResolveCircleCollision_LowGroundSouthwestChamferCutaway_EntersSlidesAndExitsCleanly()
    {
        ChunkWorld2D swWorld = CreateWorld((tx, ty) => (byte)(tx >= 5 && ty <= 5 ? 1 : 0));
        float tileOriginX = 5 * TileSize;
        float tileOriginY = 5 * TileSize;
        Vector2 lowPos = new(tileOriginX - 8f, tileOriginY + 26f);

        // Walk east from low tile (4, 5) into chamfered tile (5, 5)'s lower-left grass triangle.
        for (int step = 0; step < 20; step++)
        {
            lowPos.X += 1.5f;
            _ = swWorld.Physics.ResolveCircleCollision(ref lowPos, EntityRadius, uint.MaxValue, out _);
            float u = lowPos.X - tileOriginX;
            float v = lowPos.Y - tileOriginY;
            float distFromDiag = (v - u) * InvSqrt2;
            Assert.True(distFromDiag >= EntityRadius - 1e-3f, $"Step {step}: crossed SW diagonal foot ({distFromDiag:0.000}).");
            Assert.Equal((byte)0, swWorld.Surface.HeightLevelAt(lowPos));
        }

        Assert.True(lowPos.X > tileOriginX, "Low-ground entity should enter the open lower-left cut-away grass.");

        // Walk back west out of (5, 5) into (4, 5) freely.
        for (int step = 0; step < 20; step++)
        {
            lowPos.X -= 1.5f;
            _ = swWorld.Physics.ResolveCircleCollision(ref lowPos, EntityRadius, uint.MaxValue, out _);
        }

        Assert.True(lowPos.X < tileOriginX);

        // Enter (5, 5) again and walk south into (5, 6) freely.
        Vector2 southWalk = new(tileOriginX + 4f, tileOriginY + 26f);
        for (int step = 0; step < 12; step++)
        {
            southWalk.Y += 1.5f;
            _ = swWorld.Physics.ResolveCircleCollision(ref southWalk, EntityRadius, uint.MaxValue, out _);
        }

        Assert.True(southWalk.Y > (6 * TileSize));
    }

    [Fact]
    public void ResolveCircleCollision_LowGroundSoutheastChamferCutaway_EntersSlidesAndExitsCleanly()
    {
        ChunkWorld2D seWorld = CreateWorld((tx, ty) => (byte)(tx <= 5 && ty <= 5 ? 1 : 0));
        float tileOriginX = 5 * TileSize;
        float tileOriginY = 5 * TileSize;
        Vector2 lowPos = new((6 * TileSize) + 8f, tileOriginY + 26f);

        // Walk west from low tile (6, 5) into chamfered tile (5, 5)'s lower-right grass triangle.
        for (int step = 0; step < 20; step++)
        {
            lowPos.X -= 1.5f;
            _ = seWorld.Physics.ResolveCircleCollision(ref lowPos, EntityRadius, uint.MaxValue, out _);
            float u = lowPos.X - tileOriginX;
            float v = lowPos.Y - tileOriginY;
            float distFromDiag = (u + v - TileSize) * InvSqrt2;
            Assert.True(distFromDiag >= EntityRadius - 1e-3f, $"Step {step}: crossed SE diagonal foot ({distFromDiag:0.000}).");
            Assert.Equal((byte)0, seWorld.Surface.HeightLevelAt(lowPos));
        }

        Assert.True(lowPos.X < 6 * TileSize, "Low-ground entity should enter the open lower-right cut-away grass.");

        // Walk back east into (6, 5) freely.
        for (int step = 0; step < 20; step++)
        {
            lowPos.X += 1.5f;
            _ = seWorld.Physics.ResolveCircleCollision(ref lowPos, EntityRadius, uint.MaxValue, out _);
        }

        Assert.True(lowPos.X > 6 * TileSize);
    }

    [Fact]
    public void ResolveCircleCollision_AirborneJumpingFromChamferCutaway_ClimbsOntoHighGround()
    {
        uint jumpMask = uint.MaxValue & ~TerrainMask.Grounded;
        ChunkWorld2D swWorld = CreateWorld((tx, ty) => (byte)(tx >= 5 && ty <= 5 ? 1 : 0));
        Vector2 jumpPos = new((5 * TileSize) + 4f, (5 * TileSize) + 26f);
        Assert.Equal((byte)0, swWorld.Surface.HeightLevelAt(jumpPos));

        for (int step = 0; step < 15; step++)
        {
            jumpPos += new Vector2(1.5f, -1.5f);
            bool hit = swWorld.Physics.ResolveCircleCollision(ref jumpPos, EntityRadius, jumpMask, out _);
            Assert.False(hit);
        }

        Assert.Equal((byte)1, swWorld.Surface.HeightLevelAt(jumpPos));
    }

    [Fact]
    public void ResolveCircleCollision_ThinEastWestRidgeWithLargeRadius_DoesNotOscillateNorth()
    {
        ChunkWorld2D ridgeWorld = CreateWorld((tx, ty) => (byte)(ty == 5 ? 1 : 0));
        Vector2 pos = new((5 * TileSize) + 16f, (5 * TileSize) + 16f);

        _ = ridgeWorld.Physics.ResolveCircleCollision(ref pos, radius: 16f, uint.MaxValue, out _);

        int resolvedTileY = (int)MathF.Floor(pos.Y / TileSize);
        Assert.Equal(5, resolvedTileY);
    }

    internal static ChunkWorld2D CreateWorld(
        Func<int, int, byte> heightAt, Func<int, int, BiomeKind>? biomeAt = null, Func<int, int, bool>? solidAt = null)
    {
        HeightGridWorldGenerator generator = new(heightAt, TileSize, biomeAt, solidAt);
        return new ChunkWorld2D(generator, tileSize: TileSize);
    }

    private sealed class HeightGridWorldGenerator(
        Func<int, int, byte> heightAt, float tileSize, Func<int, int, BiomeKind>? biomeAt, Func<int, int, bool>? solidAt) : IWorldGenerator
    {
        private static readonly Lazy<StructureCatalog> s_structures = new(StructureCatalog.LoadEmbedded);

        public ulong Seed => 1UL;
        public WorldGenerationConfig Settings { get; } = new(1UL, 0.0008f, tileSize);
        public StructureCatalog Structures => s_structures.Value;
        public PointOfInterestResolver? Landmarks => null;
        public CaveEntranceResolver? Caves => null;
        public StructureKind CavePortalKind => StructureKind.None;
        public (int X, int Y) SpawnTile => (5, 4);

        public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
        {
            Chunk2D chunk = new(chunkX, chunkY);
            this.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
            return chunk;
        }

        public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
        {
            ArgumentNullException.ThrowIfNull(chunk);
            chunk.Reset(chunkX, chunkY);
            int startX = chunkX * Chunk2D.Size;
            int startY = chunkY * Chunk2D.Size;
            for (int ly = 0; ly < Chunk2D.Size; ly++)
            {
                for (int lx = 0; lx < Chunk2D.Size; lx++)
                {
                    chunk.SetTile(lx, ly, this.SampleTile(startX + lx, startY + ly));
                }
            }
        }

        public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
        {
        }

        public void ReleaseStream(ulong stream)
        {
        }

        public MapTile SampleTile(int worldX, int worldY) =>
            new(biomeAt?.Invoke(worldX, worldY) ?? BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, IsSolid: solidAt?.Invoke(worldX, worldY) ?? false, Variant: 0, HeightLevel: heightAt(worldX, worldY));

        public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => this.SampleTile(worldX, worldY);
    }
}
