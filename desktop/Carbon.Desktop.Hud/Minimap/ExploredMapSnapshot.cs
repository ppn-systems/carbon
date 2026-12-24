// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// What one save writes: the header (small) serialized by the thread that owns the map, and references to the chunks,
/// which are immutable. <see cref="Write"/> compresses both on the worker.
/// </summary>
internal sealed class ExploredMapSnapshot
{
    public const uint FileMagic = 0x50414D43; // 'C','M','A','P'
    public const int FileVersion = 1;

    private readonly byte[] _record = new byte[(2 * sizeof(int)) + ExploredChunkSnapshot.PixelByteCount + ExploredChunkSnapshot.BiomeByteCount];
    private byte[] _header = [];
    private int _headerLength;
    private ExploredChunkSnapshot[] _chunks = [];
    private int _chunkCount;

    public void Take(ExploredMapData map, ulong seed)
    {
        // The most the header can take: the fixed fields, 9 bytes a landmark and, a pin, its fields and name.
        int headerBound = 64 + (map.PoisReadOnly.Count * 9) + (ExploredMapArchive.MaxPins * (32 + Encoding.UTF8.GetMaxByteCount(24)));
        if (_header.Length < headerBound)
        {
            _header = new byte[headerBound];
        }

        using MemoryStream header = new(_header);
        using BinaryWriter bw = new(header, Encoding.UTF8);
        bw.Write(FileMagic);
        bw.Write(FileVersion);
        bw.Write(seed);
        bw.Write(map.NextPinId);
        bw.Write(map.ActivePinId);
        bw.Write(map.LastDeathTile.HasValue);
        if (map.LastDeathTile is (float dx, float dy))
        {
            bw.Write(dx);
            bw.Write(dy);
        }

        bw.Write(map.TrackDeath);

        bw.Write(map.PoisReadOnly.Count);
        for (int i = 0; i < map.PoisReadOnly.Count; i++)
        {
            MapLandmark poi = map.PoisReadOnly[i];
            bw.Write(poi.TileX);
            bw.Write(poi.TileY);
            bw.Write((byte)poi.Type);
        }

        bw.Write(map.Pins.Count);
        for (int i = 0; i < map.Pins.Count; i++)
        {
            MapPinEntry pin = map.Pins[i];
            bw.Write(pin.Id);
            bw.Write(pin.TileX);
            bw.Write(pin.TileY);
            bw.Write((byte)pin.Icon);
            bw.Write(pin.Name);
        }

        bw.Write(map.Chunks.Count);
        bw.Flush();
        _headerLength = (int)header.Position;

        if (_chunks.Length < map.Chunks.Count)
        {
            _chunks = new ExploredChunkSnapshot[map.Chunks.Count + (map.Chunks.Count / 2)];
        }

        map.Chunks.Values.CopyTo(_chunks, 0);
        _chunkCount = map.Chunks.Count;
    }

    /// <summary>Replaces the file with the snapshot; <see langword="false"/> when the disk refuses it.</summary>
    public bool Write(string filePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir))
            {
                _ = Directory.CreateDirectory(dir);
            }

            string tempPath = filePath + ".tmp";
            using (FileStream fs = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (DeflateStream deflate = new(fs, CompressionLevel.Fastest, leaveOpen: true))
            {
                deflate.Write(_header, 0, _headerLength);
                Span<byte> record = _record;
                for (int i = 0; i < _chunkCount; i++)
                {
                    ExploredChunkSnapshot chunk = _chunks[i];
                    BinaryPrimitives.WriteInt32LittleEndian(record, chunk.ChunkX);
                    BinaryPrimitives.WriteInt32LittleEndian(record[sizeof(int)..], chunk.ChunkY);
                    chunk.RgbaPixels.CopyTo(record[(2 * sizeof(int))..]);
                    chunk.Biomes.CopyTo(record[((2 * sizeof(int)) + ExploredChunkSnapshot.PixelByteCount)..]);
                    deflate.Write(record);
                }
            }

            File.Move(tempPath, filePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ignore disk write failure on restricted environments.
            return false;
        }
        finally
        {
            Array.Clear(_chunks, 0, _chunkCount);
        }
    }
}
