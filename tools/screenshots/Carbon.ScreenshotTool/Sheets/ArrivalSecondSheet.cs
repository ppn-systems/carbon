// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Desktop.Rendering.World.Structures.Lighting;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.Rendering.World.Underground;
using Carbon.Desktop.Rendering.World.Underground.Motherlode;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.States;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Generators;
using Carbon.Maps.Rift;
using Carbon.Maps.Streaming;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// The first second in a cave and in a rift room, lit as the Low preset lights them (<c>underground_arrival.bmp</c>), and
/// the poison pools of a rift room on its floor.
/// </summary>
internal sealed class ArrivalSecondSheet : IShowcaseSheet
{
    private const float TileSize = 32f;
    private const float Zoom = 0.45f;
    private const int Columns = 4;
    private const int PanelHeight = 144;
    private const int LabelHeight = 18;

    private static readonly float[] s_ages = [0f, 0.15f, 0.3f, 0.45f, 0.6f, 0.75f, 0.9f, 1.2f];
    public void Draw(SheetSurface surface)
    {
        ChunkWorld2D caves = new(new CavernWorldGenerator(1337UL, 0.0008f, TileSize), tileSize: TileSize);
        ChunkWorld2D rift = UndergroundSheet.Arenas(rift: true);
        using ChunkTerrainRenderer terrain = new(surface.Device, surface.Art);
        using Texture2D glows = WorldLightingPass.CreateGlowTexture(surface.Device);
        Vector2 hall = UndergroundSheet.CryptChest(caves) ?? Vector2.Zero;
        (int rx, int ry) = RiftArenaLayout.GetOrigin(0, 1);
        Vector2 room = new(rx + 10, ry + 10);
        room *= TileSize;

        surface.Clear(new Vector4(0f, 0f, 0f, 1f));
        int panelWidth = surface.Width / Columns;
        List<(string Title, int X, int Y)> labels = new();
        for (int i = 0; i < (s_ages.Length * 2) + 1; i++)
        {
            int px = i % Columns * panelWidth;
            int py = i / Columns * PanelHeight;
            surface.Device.SetViewport(px + 2, surface.Height - py - PanelHeight + 2, (uint)(panelWidth - 4), PanelHeight - LabelHeight);
            Vector2 size = new Vector2(panelWidth - 4, PanelHeight - LabelHeight) / Zoom;
            bool pools = i == s_ages.Length * 2;
            bool cave = i < s_ages.Length;
            Vector2 centre = cave ? hall : room;
            RectangleF view = new(centre.X - (size.X * 0.5f), centre.Y - (size.Y * 0.5f), size.X, size.Y);
            UndergroundSheet.Render(terrain, cave ? caves : rift, in view);
            Matrix4x4 projection = Matrix4x4.CreateOrthographicOffCenter(view.X, view.X + view.Width, view.Y + view.Height, view.Y, -1f, 1f);
            if (pools)
            {
                Pools(surface, projection, room);
                labels.Add(("RIFT: TOXIC FLOOR", px, py));
                continue;
            }

            float age = s_ages[i % s_ages.Length];
            Light(surface, glows, projection, in view, cave ? UndergroundPlace.Cave : UndergroundPlace.RiftRoom, centre, age);
            labels.Add(($"{(cave ? "CAVE" : "ARENA")} AT {age:0.00} S", px, py));
        }

        surface.Device.SetViewport(0, 0, (uint)surface.Width, (uint)surface.Height);
        SpriteBatch sprites = surface.Sprites;
        sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        foreach ((string title, int x, int y) in labels)
        {
            surface.Label(title, new Vector2(x + 6f, y + 2f), SheetColours.White, 0.65f);
        }

        sprites.End();
        surface.Save("underground_arrival.bmp");
    }

    // The torches that have caught, the ambient the arrival has settled to, and the lamps, as the Low preset adds them.
    private static void Light(
        SheetSurface surface, Texture2D glows, Matrix4x4 projection, in RectangleF view, UndergroundPlace place, Vector2 centre, float age)
    {
        UndergroundArrival arrival = new();
        UndergroundSpot spot = new(place, place == UndergroundPlace.RiftRoom ? 2 : 0);
        arrival.Advance(in spot, 0f);
        arrival.Advance(in spot, age);

        List<PointLight> lights = new(16) { new PointLight(centre, 190f, new ColorRgba(255, 220, 170), 0.7f) };
        ViewBounds bounds = new(view.X, view.Y, view.X + view.Width, view.Y + view.Height);
        surface.Geometry.Begin(projection);
        ArenaTorches.Draw(surface.Geometry, arrival, centre, lights, TileSize, in view, new FireScene(Time: age, Cell: 1.5f, Rain: 0f, Rich: true, Still: false, SteadyLight: false, CollectLights: true, Wind: default), false);
        surface.Geometry.End();

        Vector3 ambient = Dark(place) * ArrivalCurve.Brightness(arrival.Age, false);
        surface.Geometry.Begin(projection, AmbientWash.Multiply);
        AmbientWash.Draw(surface.Geometry, ambient, in bounds);
        surface.Geometry.End();

        surface.Sprites.Begin(DepthSortMode.Immediate, BlendState.Additive, transformMatrix: projection);
        LampQuads.Draw(surface.Sprites, glows, lights, 1f);
        surface.Sprites.End();
    }

    private static void Pools(SheetSurface surface, Matrix4x4 projection, Vector2 centre)
    {
        RiftView run = new() { Phase = RiftPhase.Run, FirstModifier = RiftModifier.ToxicFloor, Room = 2 };
        surface.Geometry.Begin(projection);
        RiftPools.Draw(surface.Geometry, in run, centre, TileSize, 1.3f, reduceMotion: false);
        surface.Geometry.End();
    }

    // The sheet shows the game's own dark under the ground.
    private static Vector3 Dark(UndergroundPlace place) =>
        SkyLightRule.For(new SkyConditions(
            WorldKind.Dungeon, 12f, MoonPhase.FullMoon, NightEventKind.None, NightEventPhase.None, 0f, false, 0f, false,
            Arena: place != UndergroundPlace.Cave)).Ambient;
}
