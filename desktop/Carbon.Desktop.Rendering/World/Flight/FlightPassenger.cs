// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>
/// The player's own hero in the basket, seen from the front with their look and the armour they wear, one hand on the rim:
/// the figure of the world, drawn by the same rig painter into the cells of the film.
/// </summary>
internal sealed class FlightPassenger
{
    // The figure's height in cells; the basket's wall covers it to the chest.
    private const float Height = 26f;

    // How far above the basket's foot the soles stand, in cells: the wall hides them.
    private const int Raised = 1;

    private static readonly CompiledVectorAnimation s_atTheRim = AtTheRim();

    private IVectorArtLibrary? _art;
    private CompiledVectorRig? _rig;
    private CharacterPalette _palette;
    private VisualEquipmentLoadout _loadout;

    /// <summary>Takes who flies from what the client knows of its own player.</summary>
    public void Read(IWorldReadModel world, IVectorArtLibrary? art)
    {
        ArgumentNullException.ThrowIfNull(world);
        _art = art;
        _rig = null;
        if (art is null || !CharacterLookResolver.TryResolve(art, world.Races.Current, world.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette))
        {
            return;
        }

        _rig = rig;
        _palette = palette;
        _loadout = WornLoadout.Of(world, 0, 0, 0);
    }

    /// <summary>Takes who flies where no world says: a sheet of the capture tool brings its own hero.</summary>
    public void Board(IVectorArtLibrary art, CompiledVectorRig rig, CharacterPalette palette, in VisualEquipmentLoadout loadout) =>
        (_art, _rig, _palette, _loadout) = (art, rig, palette, loadout);

    /// <summary>Draws the hero over the foot of the basket at cell (x, row); one unit of <paramref name="batch"/> is one cell.</summary>
    public void Draw(GeometryBatch batch, int x, int row, float time)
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
            layers: new RigPoseLayers { FromClip = s_atTheRim, FromWeight = 1f });
    }

    // A pose of the game's own bones: the front arm reaches out to the rim.
    private static CompiledVectorAnimation AtTheRim()
    {
        BonePose[] bones = new BonePose[(int)VectorBoneId.Count];
        Array.Fill(bones, BonePose.Identity);
        bones[(int)VectorBoneId.ArmFront] = BonePose.Identity with { RotRad = -0.9f, Dy = -1f };
        return new CompiledVectorAnimation(1f, loop: true, [new CompiledKeyframe(0f, bones)]);
    }
}
