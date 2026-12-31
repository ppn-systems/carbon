// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.VectorArt.Characters.Armor;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Blueprints;
using Carbon.Desktop.VectorArt.Dtos.Rigs;
using Carbon.Desktop.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the art of an item: as its icon shows it and, where they differ, as a hand holds it.</summary>
internal static class ItemArtCompiler
{
    public static CompiledItemVectorArt Compile(string filePath)
    {
        CvgItemBlueprintDto dto = ArtDocument.Read(filePath, ArtKind.Item, CvgJsonContext.Default.CvgItemBlueprintDto);
        if (dto.Shapes.Count == 0)
        {
            throw new InvalidDataException($"Item '{dto.Id}' has no shapes in {filePath}");
        }

        CompiledVectorShape[] shapes = Flattened(dto, dto.Shapes, filePath);
        if (dto.IconShapes.Count == 0)
        {
            return Item(dto, shapes, null, filePath);
        }

        CompiledVectorShape[] extra = Flattened(dto, dto.IconShapes, filePath);
        return Item(dto, [.. shapes, .. extra], Item(dto, shapes, null, filePath), filePath);
    }

    private static CompiledVectorShape[] Flattened(CvgItemBlueprintDto dto, List<CvgShapeDto> drawn, string filePath)
    {
        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(drawn, dto.Palette, filePath);
        CelBandSelection.FlattenSmallShapes(shapes);
        return shapes;
    }

    private static CompiledItemVectorArt Item(CvgItemBlueprintDto dto, CompiledVectorShape[] drawn, CompiledItemVectorArt? inHand, string filePath)
    {
        CvgEquipmentVisualDto? worn = dto.ArmorVisual;
        return new CompiledItemVectorArt(new Vector2(dto.GripX, dto.GripY), drawn)
        {
            ItemId = dto.ItemId,
            Key = dto.Id,
            DisplayName = dto.DisplayName,
            Tier = dto.Tier,
            CategoryLabel = dto.CategoryLabel,
            AccentColor = CvgGeometryParser.ParseColor(dto.AccentColor, dto.Palette),
            RestAngleRad = dto.RestAngleDeg * (MathF.PI / 180f),
            WorldScale = dto.WorldScale > 0f ? dto.WorldScale : 1f,
            IsHeldVisible = dto.HeldVisible,
            ArmorPrimaryColor = worn is null ? default : Colour(worn.PrimaryColor, dto),
            ArmorSecondaryColor = worn is null ? default : Colour(worn.SecondaryColor, dto),
            ArmorTrimColor = worn is null ? default : Colour(worn.TrimColor, dto),
            InHand = inHand,
            HeldRest = dto.HeldRest is null
                ? HeldRestStyle.Free
                : ArtWord<HeldRestStyle>.Read(dto.HeldRest, ArtKind.Item, dto.Id, "heldRest", filePath, HeldRestStyle.Free),
            ArmorStyle = worn is null
                ? ArmourStyle.None
                : ArtWord<ArmourStyle>.Read(worn.Style, ArtKind.Item, dto.Id, "armorVisual.style", filePath, ArmourStyle.None),
            ArmorCapeColor = worn?.CapeColor is { } cape ? Colour(cape, dto) : default,
        };
    }

    private static ColorRgba Colour(string value, CvgItemBlueprintDto dto) => CvgGeometryParser.ParseColor(value, dto.Palette);
}
