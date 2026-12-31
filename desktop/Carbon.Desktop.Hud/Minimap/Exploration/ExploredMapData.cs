// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Text;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Hud.Minimap.Exploration;

/// <summary>
/// The explored map of one world and character. One thread owns it at a time: the frame while it is bound, the worker
/// while it is read or after a journey left it behind.
/// </summary>
internal sealed class ExploredMapData
{
    private readonly HashSet<long> _poiKeys = new();
    private readonly List<MapLandmark> _pois = new();

    public ExploredMapData()
    {
        this.PoisReadOnly = _pois.AsReadOnly();
        this.PinsReadOnly = this.Pins.AsReadOnly();
    }

    public Dictionary<long, ExploredChunkSnapshot> Chunks { get; } = new();

    public ReadOnlyCollection<MapLandmark> PoisReadOnly { get; }

    public List<MapPinEntry> Pins { get; } = new();

    public ReadOnlyCollection<MapPinEntry> PinsReadOnly { get; }

    public long NextPinId { get; set; } = 1;

    public long ActivePinId { get; set; }

    public (float TileX, float TileY)? LastDeathTile { get; set; }

    public bool TrackDeath { get; set; }

    /// <summary>Gets or sets whether the player chose what to navigate to since this map was started.</summary>
    public bool NavigationChosen { get; set; }

    /// <summary>Leads to pin <paramref name="id"/>, or to no pin when <c>0</c>, as the player chose.</summary>
    public void GuideToPin(long id)
    {
        this.ActivePinId = id;
        if (id != 0)
        {
            this.TrackDeath = false;
        }

        this.NavigationChosen = true;
    }

    /// <summary>Stops leading to pin <paramref name="id"/>, which is gone.</summary>
    public void ForgetPin(long id)
    {
        if (this.ActivePinId == id)
        {
            this.ActivePinId = 0;
        }
    }

    /// <summary>Leads to the mark of the last death, or stops, as the player chose.</summary>
    public void GuideToDeath(bool enabled)
    {
        this.TrackDeath = enabled;
        if (enabled)
        {
            this.ActivePinId = 0;
        }

        this.NavigationChosen = true;
    }

    /// <summary>Leads nowhere, as the player chose.</summary>
    public void StopGuiding()
    {
        this.ActivePinId = 0;
        this.TrackDeath = false;
        this.NavigationChosen = true;
    }

    /// <summary>Takes the mark of the last death off the map.</summary>
    public void ForgetDeath()
    {
        this.LastDeathTile = null;
        this.TrackDeath = false;
    }

    public bool AddPoi(int tileX, int tileY, MapLandmarkKind kind)
    {
        if (!_poiKeys.Add(TileKey.Pack(tileX, tileY)))
        {
            return kind == MapLandmarkKind.OutpostFreed && this.Free(tileX, tileY);
        }

        _pois.Add(new MapLandmark(tileX, tileY, kind));
        return true;
    }

    public bool RemovePoi(int tileX, int tileY)
    {
        if (!_poiKeys.Remove(TileKey.Pack(tileX, tileY)))
        {
            return false;
        }

        for (int i = 0; i < _pois.Count; i++)
        {
            if (_pois[i].TileX == tileX && _pois[i].TileY == tileY)
            {
                _pois.RemoveAt(i);
                break;
            }
        }

        return true;
    }

    // A place once held shows as freed; nothing turns a freed one back.
    private bool Free(int tileX, int tileY)
    {
        for (int i = 0; i < _pois.Count; i++)
        {
            if (_pois[i].TileX == tileX && _pois[i].TileY == tileY && _pois[i].Type == MapLandmarkKind.OutpostHeld)
            {
                _pois[i] = new MapLandmark(tileX, tileY, MapLandmarkKind.OutpostFreed);
                return true;
            }
        }

        return false;
    }

    /// <summary>Lays <paramref name="newer"/>, what was recorded while this saved map was being read, on top of it.</summary>
    public void Absorb(ExploredMapData newer)
    {
        foreach (KeyValuePair<long, ExploredChunkSnapshot> chunk in newer.Chunks)
        {
            this.Chunks[chunk.Key] = chunk.Value;
        }

        for (int i = 0; i < newer._pois.Count; i++)
        {
            _ = this.AddPoi(newer._pois[i].TileX, newer._pois[i].TileY, newer._pois[i].Type);
        }

        long active = 0;
        for (int i = 0; i < newer.Pins.Count && this.Pins.Count < MapPinEntry.MaxPerMap; i++)
        {
            // The newer pins were numbered without knowing the saved ones.
            MapPinEntry pin = newer.Pins[i];
            MapPinEntry added = new(this.NextPinId++, pin.TileX, pin.TileY, pin.Icon, pin.Name);
            this.Pins.Add(added);
            if (pin.Id == newer.ActivePinId)
            {
                active = added.Id;
            }
        }

        this.LastDeathTile = newer.LastDeathTile ?? this.LastDeathTile;
        if (newer.NavigationChosen)
        {
            this.ActivePinId = active;
            this.TrackDeath = newer.TrackDeath;
            this.NavigationChosen = true;
        }
    }

    /// <summary>Reads the saved map of <paramref name="seed"/>; an absent or unreadable file gives an empty one.</summary>
    public static ExploredMapData Read(string filePath, ulong seed)
    {
        ExploredMapData map = new();
        try
        {
            if (!File.Exists(filePath))
            {
                return map;
            }

            using FileStream fs = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using DeflateStream deflate = new(fs, CompressionMode.Decompress);
            using BinaryReader br = new(deflate, Encoding.UTF8);

            if (br.ReadUInt32() != ExploredMapSnapshot.FileMagic || br.ReadInt32() != ExploredMapSnapshot.FileVersion || br.ReadUInt64() != seed)
            {
                return map;
            }

            map.ReadBody(br);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new ExploredMapData();
        }

        return map;
    }

    private void ReadBody(BinaryReader br)
    {
        this.NextPinId = Math.Max(1L, br.ReadInt64());
        this.ActivePinId = br.ReadInt64();
        if (br.ReadBoolean())
        {
            this.LastDeathTile = (br.ReadSingle(), br.ReadSingle());
        }

        this.TrackDeath = br.ReadBoolean();

        int poiCount = Math.Clamp(br.ReadInt32(), 0, 8192);
        for (int i = 0; i < poiCount; i++)
        {
            int tx = br.ReadInt32();
            int ty = br.ReadInt32();
            MapLandmarkKind type = (MapLandmarkKind)br.ReadByte();
            if (type.IsLasting())
            {
                _ = this.AddPoi(tx, ty, type);
            }
        }

        int pinCount = Math.Clamp(br.ReadInt32(), 0, MapPinEntry.MaxPerMap);
        for (int i = 0; i < pinCount; i++)
        {
            long id = br.ReadInt64();
            float tx = br.ReadSingle();
            float ty = br.ReadSingle();
            MapPinIconKind icon = (MapPinIconKind)Math.Clamp(br.ReadByte(), (byte)0, (byte)MapPinIconKind.Star);
            string name = MapPinEntry.CleanName(br.ReadString());
            this.Pins.Add(new MapPinEntry(id, tx, ty, icon, string.IsNullOrEmpty(name) ? MapPinEntry.DefaultName(icon, i + 1) : name));
            if (id >= this.NextPinId)
            {
                this.NextPinId = id + 1;
            }
        }

        if (this.ActivePinId != 0 && this.Pins.FindIndex(p => p.Id == this.ActivePinId) < 0)
        {
            this.ActivePinId = 0;
        }

        int chunkCount = Math.Clamp(br.ReadInt32(), 0, 65536);
        for (int i = 0; i < chunkCount; i++)
        {
            int cx = br.ReadInt32();
            int cy = br.ReadInt32();
            byte[] pixels = br.ReadBytes(ExploredChunkSnapshot.PixelByteCount);
            byte[] biomes = br.ReadBytes(ExploredChunkSnapshot.BiomeByteCount);
            if (pixels.Length != ExploredChunkSnapshot.PixelByteCount || biomes.Length != ExploredChunkSnapshot.BiomeByteCount)
            {
                break;
            }

            this.Chunks[Chunk2D.PackKey(cx, cy)] = new ExploredChunkSnapshot(cx, cy, pixels, biomes);
        }
    }
}
