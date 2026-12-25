// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Rendering.World.Terrain;

internal sealed partial class RoofRenderer
{
    /// <summary>
    /// Draws the ground shadows of the visible houses, before anything that stands on the ground is drawn. A default
    /// <paramref name="sun"/> draws the static strip of the Low preset.
    /// </summary>
    public void DrawShadows(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, in SunShadow.State sun)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);
        int playerBuilding = this.PlayerBuilding(grid, playerWorld);
        for (int i = 0; i < _rooms.Count; i++)
        {
            if (this.TryGetVisible(i, playerWorld, playerBuilding, minX, minY, maxX, maxY, out float alpha))
            {
                _facade.DrawShadow(batch, i, in sun, alpha);
            }
        }
    }

    /// <summary>
    /// Draws every visible house (front and roof), cut away over the player's building and faded near it
    /// (<see cref="RoofAlphaAt"/>). Windows light up above <see cref="FacadeRenderer.LitAt"/> of
    /// <paramref name="night"/>; a default <paramref name="sun"/> draws the static look of the Low preset.
    /// </summary>
    public void Draw(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float minX, float minY, float maxX, float maxY, float time, float night, in SunShadow.State sun)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);
        int playerBuilding = this.PlayerBuilding(grid, playerWorld);
        if (playerBuilding >= 0)
        {
            _lastActiveBuilding = playerBuilding;
        }

        _cutAway = playerBuilding;
        bool moving = sun.Length > 0f; // no sun state is the Low preset: no smoke motion, no shingle joints
        float smokeTime = this.ReduceMotion || !moving ? 0f : time;
        for (int i = 0; i < _rooms.Count; i++)
        {
            if (!this.TryGetVisible(i, playerWorld, playerBuilding, minX, minY, maxX, maxY, out float alpha))
            {
                continue;
            }

            RoofRoom room = _rooms[i];
            bool snowed = _buildingSnowed[_buildingOf[i]];

            // The rooms of one house share its quad budget.
            int share = MaxQuadsPerHouse / _roomsInBuilding[_buildingOf[i]];
            int used = _facade.DrawFront(batch, grid, i, in room, night, alpha);
            if (room.IsRectangular)
            {
                _surface.DrawRect(
                    batch, in room, room.MinX * _tileSize, room.MinY * _tileSize, (room.MaxX + 1) * _tileSize, (room.MaxY + 1) * _tileSize,
                    smokeTime, alpha, share - used - 2, joints: moving, snowed);
            }
            else
            {
                _surface.DrawRuns(batch, i, room.Style, alpha, share - used - 2, joints: moving, snowed);
            }
        }
    }

    private bool TryGetVisible(int room, Vector2 playerWorld, int playerBuilding, float minX, float minY, float maxX, float maxY, out float alpha)
    {
        RoofRoom r = _rooms[room];
        const float DrawMargin = 64f; // smoke above and the long shadow beside a house just off screen
        alpha = 0f;
        if ((r.MaxX + 1) * _tileSize < minX - DrawMargin || r.MinX * _tileSize > maxX + DrawMargin ||
            (r.MaxY + 1) * _tileSize < minY - DrawMargin || r.MinY * _tileSize > maxY + DrawMargin)
        {
            return false;
        }

        alpha = this.BuildingAlpha(_buildingOf[room], playerWorld, playerBuilding);
        return alpha > 0.01f;
    }

    /// <summary>Darkens everything outside the active building when the player is indoors (smoothly blended with <paramref name="interiorBlend"/>).</summary>
    public void DrawExteriorMask(GeometryBatch batch, BuildingGrid grid, Vector2 playerWorld, float interiorBlend, float minX, float minY, float maxX, float maxY)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(grid);

        int building = this.ActiveOrFadingBuilding(grid, playerWorld, interiorBlend);
        if (building < 0 || interiorBlend <= 0.005f)
        {
            return;
        }

        float t = Math.Clamp(interiorBlend, 0f, 1f);
        float smooth = t * t * (3f - (2f * t));
        byte alpha = (byte)MathF.Round(255f * smooth);
        if (alpha == 0)
        {
            return;
        }

        ColorRgba maskColor = new(3, 4, 8, alpha);
        (int bMinX, int bMinY, int bMaxX, int bMaxY) = _buildings[building];
        float bx0 = bMinX * _tileSize;
        float by0 = bMinY * _tileSize;
        float bx1 = (bMaxX + 1) * _tileSize;
        float by1 = (bMaxY + 1) * _tileSize;

        float mMinX = MathF.Min(minX - 64f, bx0);
        float mMaxX = MathF.Max(maxX + 64f, bx1);
        float mMinY = MathF.Min(minY - 64f, by0);
        float mMaxY = MathF.Max(maxY + 64f, by1);

        if (by0 > mMinY)
        {
            batch.FillRectangle(new RectangleF(mMinX, mMinY, mMaxX - mMinX, by0 - mMinY), maskColor);
        }

        if (mMaxY > by1)
        {
            batch.FillRectangle(new RectangleF(mMinX, by1, mMaxX - mMinX, mMaxY - by1), maskColor);
        }

        if (bx0 > mMinX)
        {
            batch.FillRectangle(new RectangleF(mMinX, by0, bx0 - mMinX, by1 - by0), maskColor);
        }

        if (mMaxX > bx1)
        {
            batch.FillRectangle(new RectangleF(bx1, by0, mMaxX - bx1, by1 - by0), maskColor);
        }

        if (!_buildingIsSingleRect[building])
        {
            for (int ty = bMinY; ty <= bMaxY; ty++)
            {
                for (int tx = bMinX; tx <= bMaxX; tx++)
                {
                    if (!this.IsTileInBuilding(grid, tx, ty, building))
                    {
                        batch.FillRectangle(new RectangleF(tx * _tileSize, ty * _tileSize, _tileSize, _tileSize), maskColor);
                    }
                }
            }
        }
    }
}
