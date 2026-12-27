// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using Carbon.ArtStudio.Catalog;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ArtStudio.Validation;

/// <summary>
/// Validates compiled <c>.cvg.json</c> assets against Carbon's real test &amp; art-bible rules (<c>VillagerArtTests</c>,
/// <c>ItemArtShapeTests</c>, <c>docs/art/look.md</c>).
/// </summary>
internal static class QualityAuditor
{
    private static readonly ColorRgba s_inkBlack = new(15, 23, 42, 255);

    public static List<AuditFinding> Audit(CompiledTarget target, float? maxSilhouetteIoU = null, string? closestShippedCode = null)
    {
        List<AuditFinding> findings = [];

        switch (target.Category)
        {
            case ArtCategory.WeaponOrTool:
            case ArtCategory.Armor:
            case ArtCategory.ConsumableOrMaterial:
            case ArtCategory.UiIcon:
                AuditItem(target, findings, maxSilhouetteIoU, closestShippedCode);
                break;

            case ArtCategory.CampAsset:
                AuditCamp(target, findings);
                break;

            case ArtCategory.Monster:
                AuditMonster(target, findings);
                break;

            case ArtCategory.Npc:
                AuditNpc(target, findings);
                break;

            case ArtCategory.Character:
                break;

            case ArtCategory.Mount:
            case ArtCategory.Boat:
                AuditRide(target, findings);
                break;

            case ArtCategory.Prop:
                AuditProp(target, findings);
                break;

            case ArtCategory.Structure:
                AuditStructure(target, findings);
                break;

            case ArtCategory.Biome:
                AuditBiome(target, findings);
                break;

            default:
                break;
        }

        return findings;
    }

    private static void AuditItem(CompiledTarget target, List<AuditFinding> findings, float? maxIoU, string? closestCode)
    {
        if (target.Item is not { } item)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "item.compile", "Item did not compile into VectorArtLibrary."));
            return;
        }

        int minShapes = target.Category == ArtCategory.UiIcon ? 3 : 8;
        if (item.Shapes.Length < minShapes)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "item.detail", $"Only {item.Shapes.Length} shapes; aim for {minShapes}+ clean cel-shaded volumes."));
        }

        if (target.Category == ArtCategory.Armor && target.RawJson["armorVisual"] is null && target.RawJson["armorPrimaryColor"] is null)
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "armor.worn", "Missing armorVisual block for worn character overlay."));
        }

        if (maxIoU is float iou && iou >= 0.95f)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Error,
                "item.silhouette-iou",
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"44x44 silhouette IoU {iou:P1} vs '{closestCode}' exceeds 95% ItemArtShapeTests limit.")));
        }
    }

    private static void AuditCamp(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Item is null)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "camp.compile", "Camp asset did not compile via uiIcons."));
            return;
        }

        if (target.Item.Shapes.Length < 12)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning,
                "camp.detail",
                $"Only {target.Item.Shapes.Length} shapes; shipped camp/tent.cvg.json uses 18+ clean cel-shaded volumes."));
        }

        CheckFlatShadingRatio(target.Item.Shapes, "camp", findings);
    }

    private static void AuditMonster(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Rig is not { } rig)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "monster.compile", "Monster rig did not compile."));
            return;
        }

        if (rig.Arrival is null)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Error, "monster.arrival", "Monster blueprint must define 'arrival' (rise, leap, gather, or burn)."));
        }

        if (target.RawJson["impactMaterial"] is null)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning,
                "monster.impact-material",
                "Monster blueprint should define 'impactMaterial' (e.g. flesh, chitin, stone, ember)."));
        }

        int south = CountFacing(rig.Shapes, VectorFacingFilter.South);
        int side = CountFacing(rig.Shapes, VectorFacingFilter.Side);
        int north = CountFacing(rig.Shapes, VectorFacingFilter.North);
        if (south == 0 || side == 0 || north == 0)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "monster.facings", $"Directional shapes incomplete (south={south}, side={side}, north={north})."));
        }

        if (!rig.TryGetAnimation("walk", out _) || !rig.TryGetAnimation("attack", out _))
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "monster.clips", "Expected 'idle', 'walk', and 'attack' clips."));
        }

        CheckFlatShadingRatio(rig.Shapes, "monster", findings);
    }

    private static void AuditNpc(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Rig is not { } rig)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "npc.compile", "NPC rig did not compile."));
            return;
        }

        if (MathF.Abs(rig.DesignHeight - 34f) > 0.5f || rig.WorldHeight < 34f || rig.WorldHeight > 46f)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Error,
                "npc.proportions",
                $"VillagerArtTests requires designHeight=34, worldHeight in 34..46 (got {rig.DesignHeight}/{rig.WorldHeight})."));
        }

        if (rig.Look is null)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "npc.look", "NPC blueprint must define a 'look' block (skin, hair, eyeStyle)."));
        }

        int southCount = 0;
        bool hasRoot = false;
        foreach (ref readonly CompiledVectorShape s in rig.Shapes.AsSpan())
        {
            if (s.Bone == VectorBoneId.Root)
            {
                hasRoot = true;
            }

            if (s.Facing is VectorFacingFilter.Any or VectorFacingFilter.South)
            {
                southCount++;
            }
        }

        if (hasRoot)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Error, "npc.root-shadow", "Villagers must not define shapes on 'root' (the ground shadow is the renderer's)."));
        }

        if (southCount is < 8 or > 40)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "npc.south-budget", $"VillagerArtTests expects 8..40 South-visible shapes (got {southCount})."));
        }

        if (target.RawJson["lights"] is null)
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "npc.lights", "Villager should carry a hip lantern ('lights')."));
        }

        if (!rig.TryGetAnimation("walk", out _))
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "npc.walk", "Villager should define or borrow a 'walk' clip."));
        }

        if (rig.TryGetAnimation("attack", out _))
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning,
                "npc.clips",
                "Villagers must only define 'idle' and 'walk' (borrow walk from 'village_merchant.cvg.json', not 'base_hero.cvg.json')."));
        }

        if (!rig.TryGetAnimation("idle", out CompiledVectorAnimation? idle))
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "npc.idle-missing", "Villager must define an 'idle' clip."));
        }
        else
        {
            if (idle.Duration is < 9f or > 14f)
            {
                findings.Add(new AuditFinding(AuditSeverity.Warning, "npc.idle-duration", "VillagerArtTests expects idle duration in 9..14s."));
            }

            Span<BonePose> pose = stackalloc BonePose[(int)VectorBoneId.Count];
            float minBodyDy = 0f;
            bool feetMoved = false;
            for (float t = 0f; t <= idle.Duration; t += 0.1f)
            {
                rig.EvaluatePose("idle", "idle", t, isNormalized: false, pose);
                minBodyDy = MathF.Min(minBodyDy, pose[(int)VectorBoneId.Body].Dy);
                if (!pose[(int)VectorBoneId.LegLeft].Equals(BonePose.Identity) ||
                    !pose[(int)VectorBoneId.LegRight].Equals(BonePose.Identity) ||
                    !pose[(int)VectorBoneId.Root].Equals(BonePose.Identity))
                {
                    feetMoved = true;
                }
            }

            if (minBodyDy > -1.55f || feetMoved)
            {
                findings.Add(new AuditFinding(
                    AuditSeverity.Warning,
                    "npc.idle-work",
                    "VillagerArtTests expects idle breathing lift (body.dy <= -1.55) with feet and root kept still."));
            }
        }

        CheckFlatShadingRatio(rig.Shapes, "npc", findings);
    }

    private static void AuditRide(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Ride is not { } ride)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "ride.compile", "Mount/boat rig did not compile."));
            return;
        }

        if (ride.Front.Shapes.Length == 0)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "ride.front", "Companion *_front.cvg.json has 0 shapes (missing near-side rider framing)."));
        }

        if (target.Category == ArtCategory.Boat && ride.Behind.Shapes.Length + ride.Front.Shapes.Length < 40)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "boat.detail", "Boat has fewer than 40 shapes; shipped boats layer clinker planks, ribs, thwarts & rigging."));
        }
    }

    private static void AuditProp(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Prop is not { } prop)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "prop.compile", "Prop did not compile."));
            return;
        }

        int schema = target.RawJson["schemaVersion"]?.GetValue<int>() ?? 1;
        if (schema < 2)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "prop.schema", "Use schemaVersion 2 with paletteVariants, canopyVariants, and remnantShapes."));
        }

        if (prop.RemnantVariants.Length == 0 || prop.RemnantVariants[0].Length == 0)
        {
            findings.Add(new AuditFinding(AuditSeverity.Warning, "prop.remnants", "Missing remnantShapes (cut stump + wood chips)."));
        }

        if (prop.IsWoody && prop.GroundBodies.Length > 0 && prop.GroundBodies[0].Length > 0)
        {
            CheckFlatShadingRatio(prop.GroundBodies[0][0], "prop", findings);
            foreach (ref readonly CompiledVectorShape s in prop.GroundBodies[0][0].AsSpan())
            {
                if (s.HasOutline && s.OutlineColor == s_inkBlack)
                {
                    findings.Add(new AuditFinding(
                        AuditSeverity.Warning,
                        "prop.bark-outline",
                        "Woody prop uses harsh #0F172A black outline on bark; use $barkDark material-colored outline (oak_tree.cvg.json)."));
                    break;
                }
            }
        }

        if (prop.HasCanopy && prop.CanopyCrowns.Length > 0 && prop.CanopyCrowns[0].Length > 0)
        {
            CheckFlatShadingRatio(prop.CanopyCrowns[0][0], "prop.canopy", findings);
        }
    }

    private static void AuditStructure(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Structure is not { } structure)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "structure.compile", "Structure did not compile."));
            return;
        }

        if (structure.Shapes.Length < 10)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning,
                "structure.detail",
                $"Only {structure.Shapes.Length} shapes; layer masonry/wood seams, trim & emissive accents."));
        }
    }

    private static void AuditBiome(CompiledTarget target, List<AuditFinding> findings)
    {
        if (target.Biome is not { } biome)
        {
            findings.Add(new AuditFinding(AuditSeverity.Error, "biome.compile", "Biome did not compile."));
            return;
        }

        if (biome.DetailVariants.Length < 3)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning, "biome.details", "Provide at least 3 [0..32] detailVariants for non-repetitive ground scatter."));
        }
    }

    private static void CheckFlatShadingRatio(ReadOnlySpan<CompiledVectorShape> shapes, string domain, List<AuditFinding> findings)
    {
        int filledCount = 0;
        int flatCount = 0;
        foreach (ref readonly CompiledVectorShape s in shapes)
        {
            if (s.Kind is not (VectorShapeKind.Ellipse or VectorShapeKind.Polygon or VectorShapeKind.Rect) || s.Color.A < 200)
            {
                continue;
            }

            filledCount++;
            if (s.Shade <= 0.01f)
            {
                flatCount++;
            }
        }

        if (filledCount >= 6 && flatCount > filledCount * 0.8f)
        {
            findings.Add(new AuditFinding(
                AuditSeverity.Warning,
                $"{domain}.flat-shade",
                "Over 80% of filled shapes disable cel-shading (shade=0); omit 'shade' (default 1.0) on primary volumes."));
        }
    }

    private static int CountFacing(CompiledVectorShape[] shapes, VectorFacingFilter facing)
    {
        int count = 0;
        foreach (ref readonly CompiledVectorShape s in shapes.AsSpan())
        {
            if (s.Facing == facing)
            {
                count++;
            }
        }

        return count;
    }
}
