// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Maps.Biomes;
using Carbon.Progression.Quests;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Players;

/// <summary>What moving onto new ground brings: the biome is known, and the chunks around are loaded and lived in.</summary>
internal sealed class PlayerExploration(
    WorldTraits traits,
    ChunkWorld2D chunkWorld,
    CodexDiscoveries codex,
    QuestGoals quests,
    WorldPopulation population,
    float tileSize)
{
    /// <summary>
    /// Takes where a player enters as already explored and streamed, and answers the ground there. Under the world lock.
    /// </summary>
    public BiomeKind SettleLocked(PlayerState state, Vector2 position)
    {
        int tileX = (int)MathF.Floor(position.X / tileSize);
        int tileY = (int)MathF.Floor(position.Y / tileSize);
        this.MarkStreamedLocked(state, position);
        state.LastCodexTileX = tileX;
        state.LastCodexTileY = tileY;
        return chunkWorld.Chunks.LoadTile(tileX, tileY).Biome;
    }

    /// <summary>Takes the chunks around <paramref name="position"/> as streamed. Under the world lock.</summary>
    public void MarkStreamedLocked(PlayerState state, Vector2 position)
    {
        state.LastStreamedChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / tileSize));
        state.LastStreamedChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / tileSize));
    }

    /// <summary>Follows one player to where they stand now. Call under the world lock.</summary>
    public void StepLocked(PlayerState observer, Vector2 position)
    {
        int tileX = (int)MathF.Floor(position.X / tileSize);
        int tileY = (int)MathF.Floor(position.Y / tileSize);
        // ADR-106 D6: a rift unlocks nothing, not even a biome.
        if (!traits.IsRift && (observer.LastCodexTileX != tileX || observer.LastCodexTileY != tileY))
        {
            observer.LastCodexTileX = tileX;
            observer.LastCodexTileY = tileY;
            BiomeKind biome = chunkWorld.Chunks.LoadTile(tileX, tileY).Biome;
            codex.RecordBiomeLocked(observer, biome);
            quests.OnPlayerDeedLocked(observer, PlayerDeed.Reach, (uint)biome);
        }

        if (this.TryStreamLocked(observer, position))
        {
            population.PopulateAround(position);
        }
    }

    /// <summary>
    /// Sends the land around a character who moved into another chunk, and says whether it did. Land alone: who only
    /// looks on wakes nothing and discovers nothing (ADR-202 D11).
    /// </summary>
    public bool TryStreamLocked(PlayerState observer, Vector2 position)
    {
        int chunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(position.X / tileSize));
        int chunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(position.Y / tileSize));
        if (observer.LastStreamedChunkX == chunkX && observer.LastStreamedChunkY == chunkY)
        {
            return false;
        }

        observer.LastStreamedChunkX = chunkX;
        observer.LastStreamedChunkY = chunkY;
        chunkWorld.UpdateAroundPosition(position, chunkRadius: AuthoritativeWorld.StreamChunkRadius, evictionRadius: 8, stream: observer.Session.ConnectionId);
        return true;
    }
}
