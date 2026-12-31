// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Sheets.Animation;

/// <summary><c>anim_walk_cycles_N.bmp</c>: every monster rig's walk loop at 8 equal phases, side view at one height.</summary>
internal sealed class WalkCycleSheet : IShowcaseSheet
{
    private const int WalkRowsPerPage = 14;
    private const float WalkRowHeight = 46f;
    private const float WalkColWidth = 132f;

    public void Draw(SheetSurface surface)
    {
        // Monster rig ids are 101..199 in catalog.cvg.json (NPCs start at 201).
        // Unknown ids resolve to a fallback rig, so each rig is listed once.
        List<ushort> found = [];
        HashSet<CompiledVectorRig> seen = [];
        for (ushort id = 101; id < 200; id++)
        {
            if (surface.Art.TryGetMonster(id, out CompiledVectorRig? candidate) && seen.Add(candidate))
            {
                found.Add(id);
            }
        }

        ushort[] ids = [.. found];
        for (int page = 0; page * WalkRowsPerPage < ids.Length; page++)
        {
            int first = page * WalkRowsPerPage;
            int rows = Math.Min(WalkRowsPerPage, ids.Length - first);
            surface.Clear(SheetColours.Page);
            surface.Geometry.Begin(surface.Screen);
            for (int row = 0; row < rows; row++)
            {
                if (!surface.Art.TryGetMonster(ids[first + row], out CompiledVectorRig? rig) || !rig.TryGetAnimation("walk",
                    out CompiledVectorAnimation? walk))
                {
                    continue;
                }

                for (int col = 0; col < AnimationGrid.Columns; col++)
                {
                    float x = AnimationGrid.LabelWidth + (col * WalkColWidth);
                    float y = AnimationGrid.FirstRowY + (row * WalkRowHeight);
                    surface.Geometry.FillRectangle(new RectangleF(x + 2f, y + 2f, WalkColWidth - 4f, WalkRowHeight - 4f), SheetColours.Cell);
                    Vector2 foot = new(x + (WalkColWidth * 0.5f), y + WalkRowHeight - 6f);
                    surface.Geometry.DrawLine(foot - new Vector2(30f, 0f), foot + new Vector2(30f, 0f), new ColorRgba(71, 85, 105, 255), 1f);
                    VectorRigRenderer.DrawEntityRig(surface.Geometry, rig, foot, Direction8.East, "walk",
                        col * walk.Duration / AnimationGrid.Columns, isNormalized: false,
                        targetHeightOverride: WalkRowHeight - 10f);
                }
            }

            surface.Geometry.End();
            surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
            surface.Label($"MONSTER WALK CYCLES, 8 PHASES PER LOOP ({page + 1}/{(ids.Length + WalkRowsPerPage - 1) / WalkRowsPerPage})",
                new Vector2(16f, 14f), SheetColours.Gold, 1.1f);
            for (int col = 0; col < AnimationGrid.Columns; col++)
            {
                surface.Label($"{col}/8", new Vector2(AnimationGrid.LabelWidth + (col * WalkColWidth) + 8f, AnimationGrid.FirstRowY - 18f),
                    SheetColours.Cyan, 0.8f);
            }

            for (int row = 0; row < rows; row++)
            {
                string name = surface.Art.TryGetMonster(ids[first + row], out CompiledVectorRig? rig) ? rig.Title : "-";
                surface.Label(name, new Vector2(12f, AnimationGrid.FirstRowY + (row * WalkRowHeight) + 14f), SheetColours.White, 0.8f);
            }

            surface.Sprites.End();
            surface.Save($"anim_walk_cycles_{page + 1}.bmp");
        }
    }
}
