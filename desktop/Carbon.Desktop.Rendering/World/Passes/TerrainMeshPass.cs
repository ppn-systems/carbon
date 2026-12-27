// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>Draws the cached terrain meshes, with their own shader, before anything else.</summary>
internal static class TerrainMeshPass
{
    public static void Draw(in WorldFrame frame, ChunkTerrainRenderer terrain)
    {
        terrain.DrawsSeamDetail = !frame.Plain;
        terrain.SetWind(frame.Wind.Time, frame.Plain ? 0f : frame.Wind.Strength, frame.ArtPixel);
        terrain.SetWeather(frame.Sky.Ground, frame.Light.Ambient, shines: !frame.Plain);
        terrain.Prepare(frame.Chunks, frame.View.Rect);
        System.Numerics.Matrix4x4 viewProj = frame.ViewProj;
        terrain.Begin(in viewProj);
        foreach (Chunk2D chunk in frame.Chunks.Chunks.Active)
        {
            terrain.RenderChunk(chunk);
        }

        terrain.End();
    }
}
