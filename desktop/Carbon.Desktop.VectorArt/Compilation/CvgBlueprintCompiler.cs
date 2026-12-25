// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Biomes;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Dtos;
using Carbon.Graphics.Batching.Common;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Desktop.VectorArt.Dtos.Biomes;

namespace Carbon.Desktop.VectorArt.Compilation;

/// <summary>
/// Compiles individual <c>.cvg.json</c> blueprint files (rigs, items, props, biomes, structures)
/// into immutable compiled runtime assets.
/// </summary>
internal static class CvgBlueprintCompiler
{
    public static CompiledVectorRig CompileRig(
        string filePath,
        string title,
        byte level,
        string fallbackAccentHex,
        bool isElite = false)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Vector rig blueprint missing: {filePath}", filePath);
        }

        CvgEntityRigDto dto = JsonSerializer.Deserialize(
            File.ReadAllText(filePath),
            CvgJsonContext.Default.CvgEntityRigDto)
            ?? throw new InvalidDataException($"Rig blueprint null: {filePath}");

        Dictionary<string, CvgAnimationDto> animations = ResolveAnimations(dto, filePath);
        if (dto.Shapes.Count == 0 || animations.Count == 0)
        {
            throw new InvalidDataException($"Rig '{dto.Id}' must define non-empty shapes and animations in {filePath}");
        }

        RigPhaseCompiler phases = new(dto, filePath);
        CompiledVectorShape[] shapes = phases.Calm();
        Dictionary<string, CompiledVectorAnimation> anims = CvgGeometryParser.CompileAnimations(animations);
        Vector2[] pivots = CvgGeometryParser.CompilePivots(dto.BonePivots, dto.DesignHeight);

        Vector2 southGrip = CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "south", new Vector2(8f, -10f));
        Vector2 sideGrip = CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "side", southGrip);
        Vector2 northGrip = CvgGeometryParser.ResolveGrip(dto.WeaponGrip, "north", new Vector2(8f, -14f));
        ColorRgba accent = CvgGeometryParser.ParseColor(
            !string.IsNullOrWhiteSpace(dto.AccentColor) ? dto.AccentColor : fallbackAccentHex,
            dto.Palette);

        RigMarkers markers = CompileMarkers(dto, accent);
        return new CompiledVectorRig(
            dto.Id,
            title,
            level,
            accent,
            dto.DesignHeight,
            dto.WorldHeight,
            dto.HeadTopOffset > 0f ? dto.HeadTopOffset : dto.WorldHeight * 0.9f,
            southGrip,
            sideGrip,
            northGrip,
            pivots,
            shapes,
            anims,
            dto.SupportsModularHuman)
        {
            IsElite = isElite,
            Markers = markers,
            Look = RigLookCompiler.Compile(dto, filePath),
            DrawnTop = DrawnTop(dto),
            SecondPhaseArt = phases.Phase(RigPhase.Second, markers.EyeGlow),
            RageArt = phases.Phase(RigPhase.Rage, markers.EyeGlow),
            CapeSpring = CompileSpring(dto.Secondary?.Cape),
            TailSpring = CompileSpring(dto.Secondary?.Tail),
            Lights = CompileRigLights(dto, filePath),
            MeleeClip = string.IsNullOrWhiteSpace(dto.MeleeClip) || anims.ContainsKey(dto.MeleeClip)
                ? dto.MeleeClip
                : throw new InvalidDataException($"Rig '{dto.Id}' meleeClip '{dto.MeleeClip}' names no clip in {filePath}"),
            WindupTremble = MathF.Max(0f, dto.WindupTremble),
            SkillClips = CompileSkillClips(dto, anims, filePath),
            DeathStyle = MonsterDeathPose.TryParseStyle(dto.DeathStyle, out MonsterDeathStyle deathStyle)
                ? deathStyle
                : throw new InvalidDataException($"Rig '{dto.Id}' deathStyle '{dto.DeathStyle}' must be collapse, splat, dissolve or topple in {filePath}"),
            ImpactMaterial = ParseImpactMaterial(dto, filePath),
            Arrival = ParseArrival(dto, filePath),
            Flies = dto.Flies,
            TorsoWidthScale = dto.TorsoWidthScale is > 0.5f and <= 1.5f
                ? dto.TorsoWidthScale
                : throw new InvalidDataException($"Rig '{dto.Id}' torsoWidthScale must be in (0.5, 1.5] in {filePath}"),
        };
    }

    private static ArrivalKind? ParseArrival(CvgEntityRigDto dto, string filePath) =>
        dto.Arrival is null ? null
        : ArrivalKinds.TryParse(dto.Arrival, out ArrivalKind kind) ? kind
        : throw new InvalidDataException($"Rig '{dto.Id}' arrival '{dto.Arrival}' must be rise, leap, gather or burn in {filePath}");

    private static CompiledRigLight[] CompileRigLights(CvgEntityRigDto dto, string filePath)
    {
        if (dto.Lights is null)
        {
            return [];
        }

        CompiledRigLight[] lights = new CompiledRigLight[dto.Lights.Count];
        for (int i = 0; i < lights.Length; i++)
        {
            CvgPointLightDto light = dto.Lights[i];
            if (light.Radius <= 0f || light.Intensity is <= 0f or > 1f || light.BreathSeconds < 0f || light.WindupScale < 1f)
            {
                throw new InvalidDataException(
                    $"Rig '{dto.Id}' light {i} needs radius > 0, intensity in (0, 1], breathSeconds >= 0 and windupScale >= 1 in {filePath}");
            }

            lights[i] = new CompiledRigLight(
                new Vector2(light.OffsetX, light.OffsetY),
                light.Radius,
                CvgGeometryParser.ParseColor(light.Color, dto.Palette),
                light.Intensity,
                light.BreathSeconds,
                light.WindupScale);
        }

        return lights;
    }

    private static ImpactMaterial ParseImpactMaterial(CvgEntityRigDto dto, string filePath)
    {
        if (dto.ImpactMaterial is null)
        {
            return ImpactMaterial.Flesh;
        }

        return Enum.TryParse(dto.ImpactMaterial, ignoreCase: true, out ImpactMaterial material) && Enum.IsDefined(material)
            ? material
            : throw new InvalidDataException($"Rig '{dto.Id}' impactMaterial '{dto.ImpactMaterial}' names no material in {filePath}");
    }

    private static Dictionary<ActionAnimationKind, string> CompileSkillClips(CvgEntityRigDto dto, Dictionary<string, CompiledVectorAnimation> anims, string filePath)
    {
        Dictionary<ActionAnimationKind, string> map = [];
        if (dto.SkillClips is null)
        {
            return map;
        }

        foreach ((string id, string clip) in dto.SkillClips)
        {
            if (!Enum.TryParse(id.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true, out ActionAnimationKind kind) ||
                !Enum.IsDefined(kind) || !string.Equals(ToSnakeCase(kind.ToString()), id, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Rig '{dto.Id}' skillClips key '{id}' is not a lower_snake action kind in {filePath}");
            }

            map[kind] = anims.ContainsKey(clip)
                ? clip
                : throw new InvalidDataException($"Rig '{dto.Id}' skillClips '{id}' names no clip '{clip}' in {filePath}");
        }

        return map;
    }

    private static string ToSnakeCase(string pascal)
    {
        System.Text.StringBuilder builder = new(pascal.Length + 4);
        for (int i = 0; i < pascal.Length; i++)
        {
            if (char.IsUpper(pascal[i]) && i > 0)
            {
                _ = builder.Append('_');
            }

            _ = builder.Append(char.ToLowerInvariant(pascal[i]));
        }

        return builder.ToString();
    }

    private static SecondaryMotionConfig CompileSpring(CvgSpringDto? dto) =>
        dto is null ? default : new SecondaryMotionConfig(MathF.Max(0f, dto.Stiffness), MathF.Max(0f, dto.Damping), dto.VelocityGain);

    public static CompiledItemVectorArt CompileItem(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Item blueprint missing: {filePath}", filePath);
        }

        CvgItemBlueprintDto dto = JsonSerializer.Deserialize(
            File.ReadAllText(filePath),
            CvgJsonContext.Default.CvgItemBlueprintDto)
            ?? throw new InvalidDataException($"Item blueprint null: {filePath}");

        if (dto.Shapes.Count == 0)
        {
            throw new InvalidDataException($"Item '{dto.Id}' has no shapes in {filePath}");
        }

        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(dto.Shapes, dto.Palette, filePath);
        CelBandSelection.FlattenSmallShapes(shapes);
        ColorRgba primaryArmor = dto.ArmorVisual is not null ? CvgGeometryParser.ParseColor(dto.ArmorVisual.PrimaryColor, dto.Palette) : default;
        ColorRgba secondaryArmor = dto.ArmorVisual is not null ? CvgGeometryParser.ParseColor(dto.ArmorVisual.SecondaryColor, dto.Palette) : default;
        ColorRgba trimArmor = dto.ArmorVisual is not null ? CvgGeometryParser.ParseColor(dto.ArmorVisual.TrimColor, dto.Palette) : default;

        CompiledItemVectorArt Item(CompiledVectorShape[] drawn, CompiledItemVectorArt? inHand = null) => new(
            dto.ItemId,
            dto.Id,
            dto.DisplayName,
            dto.Tier,
            dto.CategoryLabel,
            CvgGeometryParser.ParseColor(dto.AccentColor, dto.Palette),
            new Vector2(dto.GripX, dto.GripY),
            dto.RestAngleDeg * (MathF.PI / 180f),
            dto.WorldScale > 0f ? dto.WorldScale : 1f,
            drawn,
            dto.HeldVisible,
            primaryArmor,
            secondaryArmor,
            trimArmor)
        {
            InHand = inHand,
            HeldRest = ParseHeldRest(dto.HeldRest, dto.Id, filePath),
            ArmorStyle = dto.ArmorVisual is null ? ArmourStyle.None : ParseArmourStyle(dto.ArmorVisual.Style, dto.Id, filePath),
            ArmorCapeColor = dto.ArmorVisual?.CapeColor is { } cape ? CvgGeometryParser.ParseColor(cape, dto.Palette) : default,
        };

        if (dto.IconShapes.Count == 0)
        {
            return Item(shapes);
        }

        CompiledVectorShape[] extra = CvgGeometryParser.CompileShapes(dto.IconShapes, dto.Palette, filePath);
        CelBandSelection.FlattenSmallShapes(extra);
        CompiledItemVectorArt held = Item(shapes);
        return Item([.. shapes, .. extra], held);
    }

    private static HeldRestStyle ParseHeldRest(string? name, string id, string filePath) => name switch
    {
        null => HeldRestStyle.Free,
        "sword" => HeldRestStyle.Sword,
        "shoulder" => HeldRestStyle.Shoulder,
        "staff" => HeldRestStyle.Staff,
        "bow" => HeldRestStyle.Bow,
        "rod" => HeldRestStyle.Rod,
        _ => throw new InvalidDataException($"Item '{id}' heldRest '{name}' is none of sword, shoulder, staff, bow, rod in {filePath}"),
    };


    private static ArmourStyle ParseArmourStyle(string name, string id, string filePath)
    {
        foreach (ArmourStyle style in Enum.GetValues<ArmourStyle>())
        {
            if (style != ArmourStyle.None && string.Equals(ToSnakeCase(style.ToString()), name, StringComparison.Ordinal))
            {
                return style;
            }
        }

        throw new InvalidDataException($"Item '{id}' armorVisual style '{name}' names no armour style in {filePath}");
    }

    public static CompiledPropArt CompileProp(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Prop blueprint missing: {filePath}", filePath);
        }

        CvgPropBlueprintDto dto = JsonSerializer.Deserialize(
            File.ReadAllText(filePath),
            CvgJsonContext.Default.CvgPropBlueprintDto)
            ?? throw new InvalidDataException($"Prop blueprint null: {filePath}");

        if (dto.GroundShapes.Count == 0)
        {
            throw new InvalidDataException($"Prop '{dto.Id}' must define non-empty groundShapes in {filePath}");
        }

        if (dto.HasCanopy && dto.CanopyShapes.Count == 0)
        {
            throw new InvalidDataException($"Prop '{dto.Id}' declares hasCanopy=true without canopyShapes in {filePath}");
        }

        int variantCount = Math.Max(1, dto.PaletteVariants.Count);
        CompiledVectorShape[][] groundVariants = new CompiledVectorShape[variantCount][];
        CompiledVectorShape[][][] canopyCrowns = dto.CanopyShapes.Count > 0 ? new CompiledVectorShape[1 + dto.CanopyVariants.Count][][] : [];
        for (int c = 0; c < canopyCrowns.Length; c++)
        {
            List<CvgShapeDto> crown = c == 0 ? dto.CanopyShapes : dto.CanopyVariants[c - 1];
            if (crown.Count == 0)
            {
                throw new InvalidDataException($"Prop '{dto.Id}' has an empty canopy variant in {filePath}");
            }

            canopyCrowns[c] = new CompiledVectorShape[variantCount][];
        }
        CompiledVectorShape[][] remnantVariants = new CompiledVectorShape[variantCount][];

        for (int v = 0; v < variantCount; v++)
        {
            Dictionary<string, string>? palette = dto.PaletteVariants.Count > 0 ? dto.PaletteVariants[v] : null;
            groundVariants[v] = CvgGeometryParser.CompileShapes(dto.GroundShapes, palette, filePath);
            for (int c = 0; c < canopyCrowns.Length; c++)
            {
                canopyCrowns[c][v] = CvgGeometryParser.CompileShapes(c == 0 ? dto.CanopyShapes : dto.CanopyVariants[c - 1], palette, filePath);
            }

            remnantVariants[v] = dto.RemnantShapes.Count > 0 ? CvgGeometryParser.CompileShapes(dto.RemnantShapes, palette, filePath) : [];
        }

        CompiledPropLight? light = dto.Light is not null
            ? new CompiledPropLight(
                new Vector2(dto.Light.OffsetX, dto.Light.OffsetY),
                dto.Light.Radius,
                CvgGeometryParser.ParseColor(dto.Light.Color, dto.PaletteVariants.Count > 0 ? dto.PaletteVariants[^1] : null),
                dto.Light.Intensity,
                dto.Light.RareOnly)
            : null;

        return new CompiledPropArt(
            dto.PropType,
            dto.Id,
            dto.DisplayName,
            dto.DesignRadius,
            dto.HasCanopy,
            dto.AllowMirror,
            dto.IsWoody,
            dto.IsIcy,
            dto.RareLastVariantChance,
            light,
            groundVariants,
            canopyCrowns,
            remnantVariants,
            new Vector2(dto.CrownAnchor.X, dto.CrownAnchor.Y));
    }

    public static CompiledBiomeArt CompileBiome(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Biome blueprint missing: {filePath}", filePath);
        }

        CvgBiomeBlueprintDto dto = JsonSerializer.Deserialize(
            File.ReadAllText(filePath),
            CvgJsonContext.Default.CvgBiomeBlueprintDto)
            ?? throw new InvalidDataException($"Biome blueprint null: {filePath}");

        if (string.IsNullOrWhiteSpace(dto.DisplayName))
        {
            throw new InvalidDataException($"Biome '{dto.Id}' must define a non-empty displayName in {filePath}");
        }

        if (dto.DetailVariants.Count == 0)
        {
            throw new InvalidDataException($"Biome '{dto.Id}' must define detailVariants in {filePath}");
        }

        CompiledVectorShape[][] variants = new CompiledVectorShape[dto.DetailVariants.Count][];
        for (int v = 0; v < dto.DetailVariants.Count; v++)
        {
            CvgBiomeDetailVariantDto dv = dto.DetailVariants[v];
            if (dv.Shapes.Count == 0)
            {
                throw new InvalidDataException($"Biome '{dto.Id}' detailVariant[{v}] has no shapes in {filePath}");
            }

            variants[v] = CvgGeometryParser.CompileShapes(dv.Shapes, dto.Palette, filePath);
        }

        return new CompiledBiomeArt(
            dto.BiomeId,
            dto.Id,
            dto.DisplayName,
            CvgGeometryParser.ParseColor(dto.GroundColor, dto.Palette),
            CvgGeometryParser.ParseColor(dto.MinimapColor, dto.Palette),
            CvgGeometryParser.ParseColor(dto.CliffBase, dto.Palette),
            CvgGeometryParser.ParseColor(dto.CliffStrata, dto.Palette),
            CvgGeometryParser.ParseColor(dto.CliffHighlight, dto.Palette),
            CvgGeometryParser.ParseColor(dto.CliffShadow, dto.Palette),
            dto.DetailChancePercent,
            variants,
            CompileSurface(dto, filePath),
            CompileDecalLayers(dto, filePath));
    }

    public static CompiledStructureArt CompileStructure(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Structure blueprint missing: {filePath}", filePath);
        }

        CvgStructureBlueprintDto dto = JsonSerializer.Deserialize(
            File.ReadAllText(filePath),
            CvgJsonContext.Default.CvgStructureBlueprintDto)
            ?? throw new InvalidDataException($"Structure blueprint null: {filePath}");

        if (dto.Shapes.Count == 0)
        {
            throw new InvalidDataException($"Structure '{dto.Id}' must define non-empty shapes in {filePath}");
        }

        CompiledVectorShape[] shapes = CvgGeometryParser.CompileShapes(dto.Shapes, dto.Palette, filePath);
        CompiledVectorShape[] openShapes = dto.OpenShapes.Count > 0
            ? CvgGeometryParser.CompileShapes(dto.OpenShapes, dto.Palette, filePath)
            : [];

        int footW = dto.Size.Count == 2 ? dto.Size[0] : 1;
        int footH = dto.Size.Count == 2 ? dto.Size[1] : 1;
        if (footW is < 1 or > 4 || footH is < 1 or > 4)
        {
            throw new InvalidDataException($"Structure '{dto.Id}' size must be [1..4, 1..4] in {filePath}");
        }

        return new CompiledStructureArt(
            dto.StructureType,
            dto.Id,
            dto.DisplayName,
            shapes,
            openShapes,
            footW,
            footH);
    }

    /// <summary>
    /// Returns the rig's clips: those of the rig its <c>animationsFrom</c> names (ADR-042 D11), with its own on top. The
    /// source must define its own clips and borrow none (no chains).
    /// </summary>
    private static Dictionary<string, CvgAnimationDto> ResolveAnimations(CvgEntityRigDto dto, string filePath)
    {
        if (string.IsNullOrWhiteSpace(dto.AnimationsFrom))
        {
            return dto.Animations;
        }

        string sourcePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(filePath) ?? string.Empty, dto.AnimationsFrom));
        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException($"Rig '{dto.Id}' animationsFrom '{dto.AnimationsFrom}' not found", sourcePath);
        }

        CvgEntityRigDto source = JsonSerializer.Deserialize(File.ReadAllText(sourcePath), CvgJsonContext.Default.CvgEntityRigDto)
            ?? throw new InvalidDataException($"Rig blueprint null: {sourcePath}");
        if (!string.IsNullOrWhiteSpace(source.AnimationsFrom) || source.Animations.Count == 0)
        {
            throw new InvalidDataException($"Rig '{dto.Id}' animationsFrom '{dto.AnimationsFrom}' must name a rig with its own clips");
        }

        Dictionary<string, CvgAnimationDto> clips = new(source.Animations, StringComparer.OrdinalIgnoreCase);
        foreach ((string name, CvgAnimationDto own) in dto.Animations)
        {
            clips[name] = own;
        }

        return clips;
    }

    private static RigMarkers CompileMarkers(CvgEntityRigDto dto, ColorRgba accent)
    {
        CvgRigMarkersDto? m = dto.Markers;
        float headTop = dto.HeadTopOffset > 0f ? dto.HeadTopOffset : dto.WorldHeight * 0.9f;
        if (m is null)
        {
            return new RigMarkers([], [], new Vector2(0f, -headTop), accent);
        }

        Vector2[] eyes = ToVector2Array(m.Eyes);
        Vector2[] eyesSide = ToVector2Array(m.EyesSide);
        Vector2 crown = m.Crown is null ? new Vector2(0f, -headTop) : new Vector2(m.Crown.X, m.Crown.Y);
        ColorRgba glow = string.IsNullOrWhiteSpace(m.EyeGlowColor)
            ? accent
            : CvgGeometryParser.ParseColor(m.EyeGlowColor, dto.Palette);
        return new RigMarkers(eyes, eyesSide, crown, glow);
    }

    // Weapons and staffs ride the arm bones and may tower over a head mark; the body's own parts may not be covered.
    private static float DrawnTop(CvgEntityRigDto dto)
    {
        float top = 0f;
        foreach (CvgShapeDto shape in dto.Shapes)
        {
            if (shape.Bone is not ("head" or "headgear" or "body" or "cape"))
            {
                continue;
            }

            float y = shape.Kind switch
            {
                "ellipse" or "ring" => shape.Y - shape.Ry,
                "line" or "capsule" => MathF.Min(shape.Y, shape.Y2) - (shape.Thickness * 0.5f),
                _ => shape.Y,
            };
            if (shape.Points is { Count: > 0 } points)
            {
                y = points[0][1];
                foreach (float[] point in points)
                {
                    y = MathF.Min(y, point[1]);
                }
            }

            top = MathF.Min(top, y);
        }

        return top;
    }

    private static Vector2[] ToVector2Array(List<CvgPointDto> points)
    {
        if (points.Count == 0)
        {
            return [];
        }

        Vector2[] result = new Vector2[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            CvgPointDto p = points[i];
            result[i] = new Vector2(p.X, p.Y);
        }

        return result;
    }

    private static BiomeSurfaceStyle? CompileSurface(CvgBiomeBlueprintDto dto, string filePath)
    {
        if (dto.Surface is not { } surface)
        {
            return null;
        }

        if (!Enum.TryParse(surface.Pattern, ignoreCase: true, out BiomeSurfacePattern pattern) || !Enum.IsDefined(pattern))
        {
            throw new InvalidDataException($"Biome '{dto.Id}' has unknown surface pattern '{surface.Pattern}' in {filePath}");
        }

        if (surface.Colors.Count == 0)
        {
            throw new InvalidDataException($"Biome '{dto.Id}' surface must define at least one colour in {filePath}");
        }

        Vector3[] colors = new Vector3[surface.Colors.Count];
        for (int i = 0; i < colors.Length; i++)
        {
            colors[i] = ToVector(CvgGeometryParser.ParseColor(surface.Colors[i], dto.Palette));
        }

        Vector3 accent = surface.Accent is { Length: > 0 } a
            ? ToVector(CvgGeometryParser.ParseColor(a, dto.Palette))
            : colors[0] * 0.8f;
        return new BiomeSurfaceStyle(
            pattern,
            colors,
            accent,
            surface.Scale > 0f ? surface.Scale : 1f,
            Math.Clamp(surface.Variation, 0f, 0.5f),
            Math.Clamp(surface.Grain, 0f, 0.5f));

        static Vector3 ToVector(ColorRgba c) => new(c.R, c.G, c.B);
    }

    private static BiomeDecalLayer[] CompileDecalLayers(CvgBiomeBlueprintDto dto, string filePath)
    {
        if (dto.Decals.Count == 0)
        {
            return BiomeDecalLayer.None;
        }

        BiomeDecalLayer[] layers = new BiomeDecalLayer[dto.Decals.Count];
        for (int l = 0; l < layers.Length; l++)
        {
            CvgBiomeDecalLayerDto layer = dto.Decals[l];
            if (layer.Variants.Count == 0)
            {
                throw new InvalidDataException($"Biome '{dto.Id}' decal layer '{layer.Id}' has no variants in {filePath}");
            }

            if (!Enum.TryParse(layer.Placement, ignoreCase: true, out BiomeDecalPlacement placement) || !Enum.IsDefined(placement))
            {
                throw new InvalidDataException($"Biome '{dto.Id}' decal layer '{layer.Id}' has unknown placement '{layer.Placement}' in {filePath}");
            }

            if (!Enum.TryParse(layer.Field, ignoreCase: true, out BiomeDecalField field) || !Enum.IsDefined(field))
            {
                throw new InvalidDataException($"Biome '{dto.Id}' decal layer '{layer.Id}' has unknown field '{layer.Field}' in {filePath}");
            }

            BiomeDecalVariant[] variants = new BiomeDecalVariant[layer.Variants.Count];
            for (int v = 0; v < variants.Length; v++)
            {
                if (layer.Variants[v].Shapes.Count == 0)
                {
                    throw new InvalidDataException($"Biome '{dto.Id}' decal layer '{layer.Id}' variant {v} has no shapes in {filePath}");
                }

                variants[v] = BiomeDecalLayer.Measure(CvgGeometryParser.CompileShapes(layer.Variants[v].Shapes, dto.Palette, filePath));
            }

            layers[l] = new BiomeDecalLayer(
                layer.Id,
                Math.Clamp(layer.Chance, 0f, 1f),
                Math.Clamp(layer.MaxCount, 1, 8),
                placement,
                layer.Jitter,
                variants,
                field);
        }

        return layers;
    }
}
