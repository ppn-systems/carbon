// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Desktop.VectorArt.Dtos.Blueprints;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Compilation.World;

/// <summary>Compiles the art of a prop, every palette variant of it up front.</summary>
internal static class PropArtCompiler
{
    public static CompiledPropArt Compile(string filePath)
    {
        CvgPropBlueprintDto dto = ArtDocument.Read(filePath, ArtKind.Prop, CvgJsonContext.Default.CvgPropBlueprintDto);
        if (dto.GroundShapes.Count == 0)
        {
            throw new InvalidDataException($"Prop '{dto.Id}' must define non-empty groundShapes in {filePath}");
        }

        List<List<CvgShapeDto>> crowns = Crowns(dto, filePath);
        return new CompiledPropArt(
            dto.DesignRadius,
            dto.RareLastVariantChance,
            [.. Bodies(dto, filePath).ConvertAll(body => PerPalette(dto, body, filePath))])
        {
            PropType = dto.PropType,
            Id = dto.Id,
            DisplayName = dto.DisplayName,
            HasCanopy = dto.HasCanopy,
            AllowMirror = dto.AllowMirror,
            IsWoody = dto.IsWoody,
            IsIcy = dto.IsIcy,
            Light = Light(dto),
            CanopyCrowns = [.. crowns.ConvertAll(crown => PerPalette(dto, crown, filePath))],
            RemnantVariants = PerPalette(dto, dto.RemnantShapes, filePath),
            CrownAnchor = new Vector2(dto.CrownAnchor.X, dto.CrownAnchor.Y),
        };
    }

    // The ground shapes and the other bodies of the prop.
    private static List<List<CvgShapeDto>> Bodies(CvgPropBlueprintDto dto, string filePath) =>
        dto.GroundVariants.Exists(static body => body.Count == 0)
            ? throw new InvalidDataException($"Prop '{dto.Id}' has an empty ground variant in {filePath}")
            : [dto.GroundShapes, .. dto.GroundVariants];

    // The canopy and its other shapes; none for a prop without a canopy.
    private static List<List<CvgShapeDto>> Crowns(CvgPropBlueprintDto dto, string filePath)
    {
        if (dto.HasCanopy && dto.CanopyShapes.Count == 0)
        {
            throw new InvalidDataException($"Prop '{dto.Id}' declares hasCanopy=true without canopyShapes in {filePath}");
        }

        if (dto.CanopyShapes.Count == 0)
        {
            return [];
        }

        return dto.CanopyVariants.Exists(static crown => crown.Count == 0)
            ? throw new InvalidDataException($"Prop '{dto.Id}' has an empty canopy variant in {filePath}")
            : [dto.CanopyShapes, .. dto.CanopyVariants];
    }

    // A file without palette variants is drawn once, in the colours it states; an empty list of shapes stays empty.
    private static CompiledVectorShape[][] PerPalette(CvgPropBlueprintDto dto, List<CvgShapeDto> shapes, string filePath)
    {
        CompiledVectorShape[][] variants = new CompiledVectorShape[Math.Max(1, dto.PaletteVariants.Count)][];
        for (int v = 0; v < variants.Length; v++)
        {
            Dictionary<string, string>? palette = dto.PaletteVariants.Count > 0 ? dto.PaletteVariants[v] : null;
            variants[v] = shapes.Count > 0 ? CvgGeometryParser.CompileShapes(shapes, palette, filePath) : [];
        }

        return variants;
    }

    // A light may name a colour of the palette, so that each variant gives its own.
    private static CompiledPropLight? Light(CvgPropBlueprintDto dto)
    {
        if (dto.Light is not { } light)
        {
            return null;
        }

        ColorRgba[] colors = new ColorRgba[Math.Max(1, dto.PaletteVariants.Count)];
        for (int v = 0; v < colors.Length; v++)
        {
            colors[v] = CvgGeometryParser.ParseColor(light.Color, dto.PaletteVariants.Count > 0 ? dto.PaletteVariants[v] : null);
        }

        return new CompiledPropLight(new Vector2(light.OffsetX, light.OffsetY), light.Radius, colors, light.Intensity, light.RareOnly);
    }
}
