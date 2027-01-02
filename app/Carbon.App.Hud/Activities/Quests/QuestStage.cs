// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using System;
using System.Numerics;
using Carbon.App.Hud.Activities.Quests.Presentation;
using Carbon.App.Hud.Codex.Bestiary;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.ItemCells;
using Carbon.App.Hud.ItemCells.Stage;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Interface;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;

namespace Carbon.App.Hud.Activities.Quests;

/// <summary>
/// The stage at the head of a letter: what the quest asks for, drawn large in a soft light. It swells into place when
/// another quest is read.
/// </summary>
internal sealed class QuestStage
{
    private readonly IWorldInventoryView _inventory;

    internal QuestStage(IWorldInventoryView inventory) => _inventory = inventory;

    public const float ItemSize = 116f;

    private const float CreatureSize = 124f;
    private const float FigureHeight = 100f;
    private const float BuildingSize = 120f;
    private const float TreeSize = 132f;
    private const float TreeUnits = 68f;
    private const float TreeFoot = 14f;
    private const float Middle = 0.49f;
    private const float Ground = 0.72f;
    private const float LanternStrength = 1.6f;
    private const float ItemShadow = 0.42f;
    private const float FigureShadow = 0.4f;

    private static readonly ColorRgba s_lantern = new(226, 150, 86, 255);

    private string _shown = string.Empty;
    private float _came = -100f;

    public static void DrawSkin(in WindowFrame f, in RectangleF stage) => ThingStage.DrawWell(f.SpriteBatch, f.Skin, in stage);

    /// <summary>Draws <paramref name="subject"/>; it swells in again when <paramref name="of"/> is another than last time.</summary>
    public void DrawGeometry(in WindowFrame f, string of, QuestSubject subject, in RectangleF stage, in ThingStageStyle style)
    {
        if (!ReferenceEquals(_shown, of))
        {
            _shown = of;
            _came = f.AnimTime;
        }

        Vector2 center = new(stage.Center.X, stage.Y + MathF.Round(stage.Height * Middle));
        float age = f.AnimTime - _came;
        float scale = ThingStageMotion.Scale(age, style.ReduceMotion);
        float flare = ThingStageMotion.Flare(age, style.ReduceFlashes);
        bool item = subject.Kind == QuestPictureKind.Item;
        ItemCellState thing = item ? ItemCellState.OfStack(_inventory.Items.Rules, subject.Id, 1) : default;
        ThingStage.DrawLight(
            f.Geometry, in stage, center, item ? ItemSize : CreatureSize, item && thing.Rarity.A > 0 ? thing.Rarity : s_lantern, flare, style.Light,
            LanternStrength, item ? ItemShadow : FigureShadow);
        if (f.Art is not { } art)
        {
            return;
        }

        if (!item)
        {
            DrawFigure(in f, art, subject, center, in stage, scale);
        }
        else if (art.TryGetItem(thing.ItemId, out CompiledItemVectorArt? drawing))
        {
            InterfaceArt.Gear(f.Geometry, drawing, center, ItemSize * scale, thing.Level, thing.Glow, f.AnimTime, style.Sheen);
        }
    }

    private static void DrawFigure(in WindowFrame f, IVectorArtLibrary art, QuestSubject subject, Vector2 center, in RectangleF stage, float scale)
    {
        Vector2 ground = new(stage.Center.X, stage.Y + MathF.Round(stage.Height * Ground) + 20f);
        switch (subject.Kind)
        {
            case QuestPictureKind.Monster:
                CreatureFigure.Draw(f.Geometry, art, (ushort)subject.Id, met: true, center, CreatureSize * scale, in stage, f.AnimTime);
                break;
            case QuestPictureKind.Npc when art.TryGetNpc((ushort)subject.Id, out CompiledVectorRig? rig):
                InterfaceArt.Figure(f.Geometry, rig, ground, FigureHeight * scale, Direction8.South, art, f.AnimTime);
                break;
            case QuestPictureKind.Structure when art.TryGetStructure((byte)subject.Id, out CompiledStructureArt? building):
                float unit = BuildingSize * scale / (32f * Math.Max(building.FootprintWidth, building.FootprintHeight));
                Vector2 half = new Vector2(building.FootprintWidth, building.FootprintHeight) * (16f * unit);
                InterfaceArt.Shapes(f.Geometry, building.Shapes, center - half, unit);
                break;
            case QuestPictureKind.Prop when art.TryGetProp((byte)subject.Id, out CompiledPropArt? prop):
                float tree = TreeSize * scale / TreeUnits;
                Vector2 origin = center + new Vector2(0f, TreeFoot * tree);
                InterfaceArt.Shapes(f.Geometry, prop.GroundBodies[0][0], origin, tree);
                if (prop.CanopyCrowns.Length > 0)
                {
                    InterfaceArt.Shapes(f.Geometry, prop.CanopyCrowns[0][0], origin, tree);
                }

                break;
            case QuestPictureKind.Item:
            case QuestPictureKind.Npc:
            case QuestPictureKind.Structure:
            case QuestPictureKind.Prop:
            default:
                break;
        }
    }
}
