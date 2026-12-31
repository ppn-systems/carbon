// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.World.Actors.Poses;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The player's own hero in the basket, seen from the front with their look and the armour they wear, both forearms on the
/// rail and the head down to one side: the figure of the world, drawn by the same rig painter into the cells of the film.
/// </summary>
internal sealed class FlightPassenger
{
    // The figure's height in cells; the basket's wall covers it to the chest.
    private const float Height = 27f;

    // How far above the basket's foot the soles stand, in cells: the wall hides them.
    private const int Raised = 2;

    // Cells above the soles of the chin, where the burner's light from below catches the face.
    private const int Chin = 17;

    private static readonly CompiledVectorAnimation s_lookingLeft = OnTheRail(-1);
    private static readonly CompiledVectorAnimation s_lookingRight = OnTheRail(1);
    private static readonly ColorRgba s_glowNear = new(0xFF, 0x9A, 0x3C, 110);
    private static readonly ColorRgba s_glowMid = new(0xFF, 0x9A, 0x3C, 66);
    private static readonly ColorRgba s_glowFar = new(0xFF, 0x9A, 0x3C, 34);

    private IVectorArtLibrary? _art;
    private CompiledVectorRig? _rig;
    private CharacterPalette _palette;
    private VisualEquipmentLoadout _loadout;

    /// <summary>Takes who flies from what the client knows of its own player.</summary>
    public void Read(IWorldInventoryView inventory, ICharacterProfile profile, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(profile);
        _art = art;
        _rig = null;
        if (art is null || !CharacterLookResolver.TryResolve(art, profile.Races.Current, profile.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette))
        {
            return;
        }

        _rig = rig;
        _palette = palette;
        _loadout = WornLoadout.Of(inventory, 0, 0, 0);
    }

    /// <summary>Takes who flies where no world says: a sheet of the capture tool brings its own hero.</summary>
    public void Board(IVectorArtLibrary art, CompiledVectorRig rig, CharacterPalette palette, in VisualEquipmentLoadout loadout) =>
        (_art, _rig, _palette, _loadout) = (art, rig, palette, loadout);

    /// <summary>
    /// Draws the hero over the foot of the basket at cell (x, row), looking to the side <paramref name="look"/> (-1 left,
    /// 1 right) and lit from below while <paramref name="burning"/>; one unit of <paramref name="batch"/> is one cell.
    /// </summary>
    public void Draw(GeometryBatch batch, int x, int row, float time, int look, bool burning)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (_rig is not { } rig || _art is not { } art)
        {
            return;
        }

        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            new Vector2(x + 0.5f, row - Raised),
            Direction8.South,
            "idle",
            time,
            isNormalized: false,
            targetHeightOverride: Height,
            palette: _palette,
            equipment: _loadout,
            art: art,
            overlayTime: time,
            layers: new RigPoseLayers { FromClip = look < 0 ? s_lookingLeft : s_lookingRight, FromWeight = 1f });

        if (burning)
        {
            // The flame stands above and behind the hero: its light falls on the chin and the chest in steps.
            int chin = row - Raised - Chin;
            batch.FillRectangle(new RectangleF(x - 2 + look, chin, 6, 1), s_glowNear);
            batch.FillRectangle(new RectangleF(x - 2 + look, chin - 1, 6, 1), s_glowMid);
            batch.FillRectangle(new RectangleF(x - 2 + look, chin - 2, 6, 1), s_glowFar);
            batch.FillRectangle(new RectangleF(x - 5 + look, chin + 4, 12, 1), s_glowFar);
        }
    }

    // A pose of the game's own bones: both arms reach out and down to the rail, the head bows and turns to one side.
    private static CompiledVectorAnimation OnTheRail(int side)
    {
        BonePose[] bones = new BonePose[(int)VectorBoneId.Count];
        Array.Fill(bones, BonePose.Identity);
        bones[(int)VectorBoneId.ArmFront] = BonePose.Identity with { RotRad = -1.15f, Dy = 0.5f };
        bones[(int)VectorBoneId.ArmBack] = BonePose.Identity with { RotRad = 1.15f, Dy = 0.5f };
        bones[(int)VectorBoneId.Body] = BonePose.Identity with { Dx = 0.7f * side, Dy = 1.2f };
        BonePose head = BonePose.Identity with { Dx = 2.2f * side, Dy = 2.6f, RotRad = 0.22f * side };
        bones[(int)VectorBoneId.Head] = head;
        bones[(int)VectorBoneId.Headgear] = head;
        return new CompiledVectorAnimation(1f, loop: true, [new CompiledKeyframe(0f, bones)]);
    }
}
