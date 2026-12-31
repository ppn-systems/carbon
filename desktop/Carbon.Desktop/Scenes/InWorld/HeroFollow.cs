// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Composition;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Windowing.Abstractions;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>What follows where the hero went in a living frame: the telemetry, the explored map and the camera.</summary>
internal sealed class HeroFollow
{
    private readonly ICharacterProfile _profile;
    private readonly IWorldTerrainView _terrain;
    private readonly IDeathSession _death;
    private readonly AutomationOptions _options;
    private readonly CameraRig2D _rig;
    private readonly WorldSceneRenderer _world;
    private readonly HudMap _map;
    private readonly WorldSceneTelemetry _telemetry = new();
    private readonly BossEntranceLean _bossLean = new();
    private readonly Action<int, int> _evictDistantMeshes;

    public HeroFollow(
        ICharacterProfile profile,
        IWorldTerrainView terrain,
        IDeathSession death,
        AutomationOptions options, CameraRig2D rig,
        WorldSceneRenderer world,
        HudMap map)
    {
        _profile = profile;
        _terrain = terrain;
        _death = death;
        _options = options;
        _rig = rig;
        _world = world;
        _map = map;
        _evictDistantMeshes = (cx, cy) => _world.EvictDistant(cx, cy, 7);
    }

    /// <summary>Follows the hero; once a living frame.</summary>
    public void Follow(IGameWindow window, float dt)
    {
        Vector2 playerPos = _terrain.LocalPlayerInterpolatedPosition;
        float tileSize = _terrain.ChunkWorld.TileSize;
        int ptx = (int)MathF.Floor(playerPos.X / tileSize);
        int pty = (int)MathF.Floor(playerPos.Y / tileSize);

        _telemetry.Update(window, _terrain, _profile, _world.VectorArt, ptx, pty, _evictDistantMeshes);
        _map.Explore(_profile, _terrain, _death, dt, _options.CaptureFrames > 0 || _options.AutoExit ? int.MaxValue : 4);

        bool inside = _world.TryGetBuildingAt(playerPos, out RectangleF room);
        float rateDt = _options.CaptureFrames > 0 ? 1f / 15f : dt;
        _rig.Update(playerPos, inside, in room, rateDt);
        _bossLean.Apply(_rig.Camera, playerPos, _terrain.RemoteEntities, tileSize, !inside && !_world.Feel.ReduceMotion, rateDt);
    }

    /// <summary>Gives the window the game's name again.</summary>
    public void Release(IGameWindow window) => _telemetry.Release(window);
}
