// Copyright (c) 2026 PPN Systems. All rights reserved.

using BenchmarkDotNet.Attributes;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Benchmarks;

/// <summary>What a change of the building grid costs the client's house survey of a village of nine houses.</summary>
[MemoryDiagnoser]
public class HouseSurveyBenchmarks
{
    private ChunkWorld2D _world = null!;
    private Houses _houses = null!;
    private ViewBounds _view;
    private (int X, int Y) _door;
    private bool _open;
    private bool _built;
    private bool _walled;

    /// <summary>Builds the village and surveys it once.</summary>
    [GlobalSetup]
    public void Setup()
    {
        (_world, Chunk2D chunk) = BenchmarkWorlds.Village();
        float left = chunk.ChunkX * Chunk2D.Size * _world.TileSize;
        float top = chunk.ChunkY * Chunk2D.Size * _world.TileSize;
        _view = new ViewBounds(left, top, left + 1280f, top + 960f);
        _door = ((chunk.ChunkX * Chunk2D.Size) + 6, (chunk.ChunkY * Chunk2D.Size) + 8);
        _houses = new Houses(_world.TileSize, _world.Generator);
        _houses.Survey.Refresh(_world.Buildings, in _view);
    }

    /// <summary>A door of the village opens or shuts.</summary>
    [Benchmark]
    public int DoorInTheVillage()
    {
        _open = !_open;
        _ = _world.Buildings.SetDoorState(_door.X, _door.Y, _open ? DoorState.Open : DoorState.Closed, out _);
        _houses.Survey.Refresh(_world.Buildings, in _view);
        return _houses.InView.RoomCount;
    }

    /// <summary>A wall goes up or comes down in the lane beside a house, which every survey has to follow.</summary>
    [Benchmark]
    public int WallInTheVillage()
    {
        _walled = !_walled;
        if (_walled)
        {
            _world.Buildings.ForcePlaceStructure(_door.X + 3, _door.Y, StructureKind.WoodWall);
        }
        else
        {
            _ = _world.Buildings.TryDemolishStructure(_door.X + 3, _door.Y);
        }

        _houses.Survey.Refresh(_world.Buildings, in _view);
        return _houses.InView.RoomCount;
    }

    /// <summary>A wall goes up or comes down two thousand tiles away.</summary>
    [Benchmark]
    public int WallFarAway()
    {
        _built = !_built;
        if (_built)
        {
            _world.Buildings.ForcePlaceStructure(_door.X + 2000, _door.Y, StructureKind.WoodWall);
        }
        else
        {
            _ = _world.Buildings.TryDemolishStructure(_door.X + 2000, _door.Y);
        }

        _houses.Survey.Refresh(_world.Buildings, in _view);
        return _houses.InView.RoomCount;
    }
}
