// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Text;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Parses OpenType/TrueType table directory offsets, header metrics, <c>cmap</c> code-point mappings,
/// and <c>hmtx</c> advance widths for a single font face.
/// </summary>
internal sealed class TrueTypeTableReader
{
    private TrueTypeTableReader(byte[] data) => this.Data = data;

    public byte[] Data { get; }

    public int LocaOffset { get; private init; }

    public int GlyfOffset { get; private init; }

    public int HmtxOffset { get; private init; }

    public int CmapFormat4Offset { get; private init; }

    public int CmapFormat0Offset { get; private init; }

    public ushort UnitsPerEm { get; private init; }

    public short IndexToLocFormat { get; private init; }

    public short Ascent { get; private init; }

    public short Descent { get; private init; }

    public short LineGap { get; private init; }

    public ushort NumHMetrics { get; private init; }

    public ushort NumGlyphs { get; private init; }

    public static TrueTypeTableReader Parse(FontFaceSource source)
    {
        byte[] data = source.Data;
        if (data.Length < 12)
        {
            throw new InvalidOperationException($"TrueType font '{source.Name}' data is truncated.");
        }

        ushort numTables = ReadU16(data, 4);
        int headOff = FindTable(data, numTables, "head");
        int hheaOff = FindTable(data, numTables, "hhea");
        int maxpOff = FindTable(data, numTables, "maxp");
        int cmapOff = FindTable(data, numTables, "cmap");
        int locaOff = FindTable(data, numTables, "loca");
        int glyfOff = FindTable(data, numTables, "glyf");
        int hmtxOff = FindTable(data, numTables, "hmtx");

        if (headOff < 0 || hheaOff < 0 || maxpOff < 0 || cmapOff < 0 || locaOff < 0 || glyfOff < 0 || hmtxOff < 0)
        {
            throw new InvalidOperationException(
                $"TrueType font '{source.Name}' is missing required outline tables (head/hhea/maxp/cmap/loca/glyf/hmtx).");
        }

        int fmt4 = FindCmapFormat4Subtable(data, cmapOff);
        int fmt0 = fmt4 < 0 ? FindCmapFormat0Subtable(data, cmapOff) : -1;
        if (fmt4 < 0 && fmt0 < 0)
        {
            throw new InvalidOperationException(
                $"TrueType font '{source.Name}' lacks a supported cmap encoding subtable (format 4 or format 0).");
        }

        return new TrueTypeTableReader(data)
        {
            LocaOffset = locaOff,
            GlyfOffset = glyfOff,
            HmtxOffset = hmtxOff,
            CmapFormat4Offset = fmt4,
            CmapFormat0Offset = fmt0,
            UnitsPerEm = Math.Max((ushort)1, ReadU16(data, headOff + 18)),
            IndexToLocFormat = ReadS16(data, headOff + 50),
            Ascent = ReadS16(data, hheaOff + 4),
            Descent = ReadS16(data, hheaOff + 6),
            LineGap = ReadS16(data, hheaOff + 8),
            NumHMetrics = Math.Max((ushort)1, ReadU16(data, hheaOff + 34)),
            NumGlyphs = ReadU16(data, maxpOff + 4),
        };
    }

    public static bool HasGlyph(ReadOnlySpan<byte> ttfData, int codePoint)
    {
        if (ttfData.Length < 12)
        {
            return false;
        }

        ushort numTables = ReadU16(ttfData, 4);
        int cmapOff = FindTable(ttfData, numTables, "cmap");
        if (cmapOff < 0)
        {
            return false;
        }

        int fmt4 = FindCmapFormat4Subtable(ttfData, cmapOff);
        int fmt0 = fmt4 < 0 ? FindCmapFormat0Subtable(ttfData, cmapOff) : -1;
        return MapCodePoint(ttfData, fmt4, fmt0, codePoint) != 0;
    }

    public int MapCodePoint(int codePoint) =>
        MapCodePoint(this.Data, this.CmapFormat4Offset, this.CmapFormat0Offset, codePoint);

    public ushort ReadAdvanceWidth(int glyphId)
    {
        int metricIndex = glyphId < this.NumHMetrics ? glyphId : Math.Max(0, this.NumHMetrics - 1);
        int off = this.HmtxOffset + (metricIndex * 4);
        return off + 2 <= this.Data.Length ? ReadU16(this.Data, off) : (ushort)0;
    }

    public static ushort ReadU16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt16BigEndian(data.Slice(offset, 2));

    public static short ReadS16(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadInt16BigEndian(data.Slice(offset, 2));

    public static uint ReadU32(ReadOnlySpan<byte> data, int offset) =>
        BinaryPrimitives.ReadUInt32BigEndian(data.Slice(offset, 4));

    public static float ReadF2Dot14(ReadOnlySpan<byte> data, int offset) =>
        ReadS16(data, offset) / 16384f;

    private static int FindTable(ReadOnlySpan<byte> data, ushort numTables, string targetTag)
    {
        Span<byte> tagBytes = stackalloc byte[4];
        for (int i = 0; i < numTables; i++)
        {
            int entryOff = 12 + (i * 16);
            if (entryOff + 16 > data.Length)
            {
                break;
            }

            data.Slice(entryOff, 4).CopyTo(tagBytes);
            string tag = Encoding.ASCII.GetString(tagBytes);
            if (string.Equals(tag, targetTag, StringComparison.Ordinal))
            {
                int offset = (int)ReadU32(data, entryOff + 8);
                return offset >= 0 && offset < data.Length ? offset : -1;
            }
        }

        return -1;
    }

    private static int FindCmapFormat4Subtable(ReadOnlySpan<byte> data, int cmapOff)
    {
        if (cmapOff + 4 > data.Length)
        {
            return -1;
        }

        ushort numSubtables = ReadU16(data, cmapOff + 2);
        int fallbackFmt4 = -1;
        for (int i = 0; i < numSubtables; i++)
        {
            int recOff = cmapOff + 4 + (i * 8);
            if (recOff + 8 > data.Length)
            {
                break;
            }

            ushort platformId = ReadU16(data, recOff);
            ushort encodingId = ReadU16(data, recOff + 2);
            int subOff = cmapOff + (int)ReadU32(data, recOff + 4);
            if (subOff + 2 > data.Length)
            {
                continue;
            }

            if (ReadU16(data, subOff) == 4)
            {
                if ((platformId == 3 && encodingId == 1) || (platformId == 0 && encodingId == 3))
                {
                    return subOff;
                }

                if (fallbackFmt4 < 0)
                {
                    fallbackFmt4 = subOff;
                }
            }
        }

        return fallbackFmt4;
    }

    private static int FindCmapFormat0Subtable(ReadOnlySpan<byte> data, int cmapOff)
    {
        if (cmapOff + 4 > data.Length)
        {
            return -1;
        }

        ushort numSubtables = ReadU16(data, cmapOff + 2);
        for (int i = 0; i < numSubtables; i++)
        {
            int recOff = cmapOff + 4 + (i * 8);
            if (recOff + 8 > data.Length)
            {
                break;
            }

            int subOff = cmapOff + (int)ReadU32(data, recOff + 4);
            if (subOff + 262 <= data.Length && ReadU16(data, subOff) == 0)
            {
                return subOff;
            }
        }

        return -1;
    }

    private static int MapCodePoint(ReadOnlySpan<byte> data, int fmt4Off, int fmt0Off, int codePoint)
    {
        if (fmt4Off >= 0 && fmt4Off + 14 <= data.Length)
        {
            int segCount = ReadU16(data, fmt4Off + 6) / 2;
            int endBase = fmt4Off + 14;
            int startBase = endBase + (segCount * 2) + 2;
            int deltaBase = startBase + (segCount * 2);
            int rangeBase = deltaBase + (segCount * 2);

            for (int i = 0; i < segCount; i++)
            {
                int endOff = endBase + (i * 2);
                if (rangeBase + (i * 2) + 2 > data.Length)
                {
                    break;
                }

                ushort endCode = ReadU16(data, endOff);
                if (codePoint > endCode)
                {
                    continue;
                }

                ushort startCode = ReadU16(data, startBase + (i * 2));
                if (codePoint < startCode)
                {
                    return 0;
                }

                short idDelta = ReadS16(data, deltaBase + (i * 2));
                ushort idRangeOffset = ReadU16(data, rangeBase + (i * 2));
                if (idRangeOffset == 0)
                {
                    return (codePoint + idDelta) & 0xFFFF;
                }

                int glyphAddr = rangeBase + (i * 2) + idRangeOffset + ((codePoint - startCode) * 2);
                if (glyphAddr + 2 > data.Length)
                {
                    return 0;
                }

                ushort glyphId = ReadU16(data, glyphAddr);
                return glyphId == 0 ? 0 : (glyphId + idDelta) & 0xFFFF;
            }

            return 0;
        }

        if (fmt0Off >= 0 && codePoint is >= 0 and < 256 && fmt0Off + 6 + codePoint < data.Length)
        {
            return data[fmt0Off + 6 + codePoint];
        }

        return 0;
    }
}
