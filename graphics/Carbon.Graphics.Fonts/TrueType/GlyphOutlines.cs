// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Carbon.Graphics.Fonts.TrueType;

/// <summary>
/// Reads the contours of a glyph, simple or compound, from the <c>glyf</c> and <c>loca</c> tables of a face. The buffers
/// are reused: what <see cref="Points"/> and <see cref="ContourEnds"/> show lasts until the next read.
/// </summary>
internal sealed class GlyphOutlines
{
    private const int MaxComponentDepth = 4;

    private readonly List<OutlinePoint> _points = new(64);
    private readonly List<int> _contourEnds = new(8);
    private readonly List<int> _endPoints = new(8);
    private readonly List<byte> _flags = new(64);

    /// <summary>Gets the points of every contour of the glyph read last, one contour after the other.</summary>
    public ReadOnlySpan<OutlinePoint> Points => CollectionsMarshal.AsSpan(_points);

    /// <summary>Gets, for each contour, the index in <see cref="Points"/> just past its last point.</summary>
    public ReadOnlySpan<int> ContourEnds => CollectionsMarshal.AsSpan(_contourEnds);

    /// <summary>Reads a glyph.</summary>
    /// <param name="face">The face that holds it.</param>
    /// <param name="glyphId">Its index in that face.</param>
    /// <param name="bounds">The box the glyph states for itself.</param>
    /// <returns><see langword="true"/> when the glyph has a contour.</returns>
    public bool TryRead(TrueTypeTableReader face, int glyphId, out GlyphBounds bounds)
    {
        _points.Clear();
        _contourEnds.Clear();
        this.Append(face, glyphId, Matrix3x2.Identity, depth: 0, out bounds);
        return _contourEnds.Count > 0;
    }

    private void Append(TrueTypeTableReader face, int glyphId, Matrix3x2 transform, int depth, out GlyphBounds bounds)
    {
        bounds = default;
        if (glyphId < 0 || glyphId >= face.NumGlyphs || depth > MaxComponentDepth)
        {
            return;
        }

        ReadOnlySpan<byte> data = face.Data;
        int locaOff = face.LocaOffset;
        int glyfOff = face.GlyfOffset;
        int gStart;
        int gEnd;
        if (face.IndexToLocFormat == 0)
        {
            int lAddr = locaOff + (glyphId * 2);
            if (lAddr + 4 > data.Length)
            {
                return;
            }

            gStart = TrueTypeTableReader.ReadU16(data, lAddr) * 2;
            gEnd = TrueTypeTableReader.ReadU16(data, lAddr + 2) * 2;
        }
        else
        {
            int lAddr = locaOff + (glyphId * 4);
            if (lAddr + 8 > data.Length)
            {
                return;
            }

            gStart = (int)TrueTypeTableReader.ReadU32(data, lAddr);
            gEnd = (int)TrueTypeTableReader.ReadU32(data, lAddr + 4);
        }

        if (gStart >= gEnd || glyfOff + gStart + 10 > data.Length)
        {
            return;
        }

        int go = glyfOff + gStart;
        short numberOfContours = TrueTypeTableReader.ReadS16(data, go);
        bounds = new GlyphBounds(
            TrueTypeTableReader.ReadS16(data, go + 2),
            TrueTypeTableReader.ReadS16(data, go + 4),
            TrueTypeTableReader.ReadS16(data, go + 6),
            TrueTypeTableReader.ReadS16(data, go + 8));

        if (numberOfContours < 0)
        {
            this.AppendComponents(face, go + 10, transform, depth);
        }
        else if (numberOfContours > 0)
        {
            this.AppendContours(data, go, numberOfContours, transform);
        }
    }

    private void AppendContours(ReadOnlySpan<byte> data, int go, short numberOfContours, Matrix3x2 transform)
    {
        _endPoints.Clear();
        int endPtsOff = go + 10;
        if (endPtsOff + (numberOfContours * 2) + 2 > data.Length)
        {
            return;
        }

        for (int c = 0; c < numberOfContours; c++)
        {
            _endPoints.Add(TrueTypeTableReader.ReadU16(data, endPtsOff + (c * 2)));
        }

        int numPoints = _endPoints[^1] + 1;
        int insLen = TrueTypeTableReader.ReadU16(data, endPtsOff + (numberOfContours * 2));
        int fp = endPtsOff + (numberOfContours * 2) + 2 + insLen;
        if (fp > data.Length)
        {
            return;
        }

        _flags.Clear();
        while (_flags.Count < numPoints && fp < data.Length)
        {
            byte fl = data[fp++];
            _flags.Add(fl);
            if ((fl & 0x08) != 0 && fp < data.Length)
            {
                byte rep = data[fp++];
                for (int r = 0; r < rep && _flags.Count < numPoints; r++)
                {
                    _flags.Add(fl);
                }
            }
        }

        if (_flags.Count < numPoints)
        {
            return;
        }

        Span<int> xs = numPoints <= 256 ? stackalloc int[numPoints] : new int[numPoints];
        int cx = 0;
        for (int i = 0; i < numPoints; i++)
        {
            byte fl = _flags[i];
            if ((fl & 0x02) != 0)
            {
                int dx = fp < data.Length ? data[fp++] : 0;
                if ((fl & 0x10) == 0)
                {
                    dx = -dx;
                }

                cx += dx;
            }
            else if ((fl & 0x10) == 0)
            {
                int dx = fp + 2 <= data.Length ? TrueTypeTableReader.ReadS16(data, fp) : 0;
                fp += 2;
                cx += dx;
            }

            xs[i] = cx;
        }

        int first = _points.Count;
        int cy = 0;
        for (int i = 0; i < numPoints; i++)
        {
            byte fl = _flags[i];
            if ((fl & 0x04) != 0)
            {
                int dy = fp < data.Length ? data[fp++] : 0;
                if ((fl & 0x20) == 0)
                {
                    dy = -dy;
                }

                cy += dy;
            }
            else if ((fl & 0x20) == 0)
            {
                int dy = fp + 2 <= data.Length ? TrueTypeTableReader.ReadS16(data, fp) : 0;
                fp += 2;
                cy += dy;
            }

            _points.Add(new OutlinePoint(Vector2.Transform(new Vector2(xs[i], cy), transform), (fl & 0x01) != 0));
        }

        int expectedStart = 0;
        for (int c = 0; c < numberOfContours; c++)
        {
            int contourEnd = _endPoints[c];
            if (contourEnd < expectedStart || contourEnd >= numPoints)
            {
                _points.RemoveRange(first, _points.Count - first);
                return;
            }

            expectedStart = contourEnd + 1;
        }

        for (int c = 0; c < numberOfContours; c++)
        {
            _contourEnds.Add(first + _endPoints[c] + 1);
        }
    }

    private void AppendComponents(TrueTypeTableReader face, int offset, Matrix3x2 parentTransform, int depth)
    {
        ReadOnlySpan<byte> data = face.Data;
        const ushort arg1And2AreWords = 0x0001;
        const ushort argsAreXyValues = 0x0002;
        const ushort weHaveAScale = 0x0008;
        const ushort moreComponents = 0x0020;
        const ushort weHaveAnXAndYScale = 0x0040;
        const ushort weHaveATwoByTwo = 0x0080;

        int cursor = offset;
        while (cursor + 4 <= data.Length)
        {
            ushort compFlags = TrueTypeTableReader.ReadU16(data, cursor);
            ushort compGlyphId = TrueTypeTableReader.ReadU16(data, cursor + 2);
            cursor += 4;

            float tx = 0f;
            float ty = 0f;
            if ((compFlags & arg1And2AreWords) != 0)
            {
                if (cursor + 4 > data.Length)
                {
                    break;
                }

                if ((compFlags & argsAreXyValues) != 0)
                {
                    tx = TrueTypeTableReader.ReadS16(data, cursor);
                    ty = TrueTypeTableReader.ReadS16(data, cursor + 2);
                }

                cursor += 4;
            }
            else
            {
                if (cursor + 2 > data.Length)
                {
                    break;
                }

                if ((compFlags & argsAreXyValues) != 0)
                {
                    tx = (sbyte)data[cursor];
                    ty = (sbyte)data[cursor + 1];
                }

                cursor += 2;
            }

            float m11 = 1f;
            float m12 = 0f;
            float m21 = 0f;
            float m22 = 1f;
            if ((compFlags & weHaveAScale) != 0 && cursor + 2 <= data.Length)
            {
                float s = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m11 = s;
                m22 = s;
                cursor += 2;
            }
            else if ((compFlags & weHaveAnXAndYScale) != 0 && cursor + 4 <= data.Length)
            {
                m11 = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m22 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 2);
                cursor += 4;
            }
            else if ((compFlags & weHaveATwoByTwo) != 0 && cursor + 8 <= data.Length)
            {
                m11 = TrueTypeTableReader.ReadF2Dot14(data, cursor);
                m12 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 2);
                m21 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 4);
                m22 = TrueTypeTableReader.ReadF2Dot14(data, cursor + 6);
                cursor += 8;
            }

            Matrix3x2 local = new(m11, m12, m21, m22, tx, ty);
            this.Append(face, compGlyphId, local * parentTransform, depth + 1, out _);

            if ((compFlags & moreComponents) == 0)
            {
                break;
            }
        }
    }
}
