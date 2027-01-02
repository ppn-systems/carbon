// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.App.VectorArt.Dtos.Rigs;

internal sealed class CvgEntityRigDto
{
    public int SchemaVersion { get; set; } = 1;
    public string Id { get; set; } = string.Empty;
    public bool SupportsModularHuman { get; set; }

    /// <summary>
    /// The build the rig moves as (<c>person</c>, <c>giant</c>, <c>beast</c>, <c>crawler</c>, <c>flyer</c>,
    /// <c>swimmer</c>, <c>ooze</c>); every hero and monster names one, a villager is a person without saying so.
    /// </summary>
    public string? Build { get; set; }

    public float DesignHeight { get; set; } = 34f;
    public float WorldHeight { get; set; } = 34f;
    public float HeadTopOffset { get; set; } = 30f;
    public string AccentColor { get; set; } = "#38BDF8";
    public Dictionary<string, CvgPointDto>? WeaponGrip { get; set; }
    public Dictionary<string, CvgPointDto>? BonePivots { get; set; }

    /// <summary>Optional joints of the side view, where they differ from <see cref="BonePivots"/>.</summary>
    public Dictionary<string, CvgPointDto>? SideBonePivots { get; set; }
    public Dictionary<string, string> Palette { get; set; } = [];
    public List<CvgShapeDto> Shapes { get; set; } = [];

    /// <summary>
    /// Optional palette entries a phased boss swaps in (<c>phase2</c>, <c>rage</c>) and a dead monster does (<c>fallen</c>). The entry <c>eye</c> also colours the
    /// painted eye glow of that phase.
    /// </summary>
    public Dictionary<string, Dictionary<string, string>>? PhasePalettes { get; set; }

    public Dictionary<string, CvgAnimationDto> Animations { get; set; } = [];

    /// <summary>
    /// Rig file (relative to this rig's folder) whose clips this rig borrows (ADR-042 D11): rigs on one skeleton share
    /// clips without copies. A clip of this rig's own <see cref="Animations"/> wins over the borrowed one.
    /// </summary>
    public string? AnimationsFrom { get; set; }

    /// <summary>Optional face and hair of a person, drawn as a player's are.</summary>
    public CvgRigLookDto? Look { get; set; }

    /// <summary>Horizontal scale of the modular chest armor, pauldrons and cape on this body (default 1).</summary>
    public float TorsoWidthScale { get; set; } = 1f;

    public CvgRigMarkersDto? Markers { get; set; }

    /// <summary>Optional lights a monster carries on its body, in the form props use; offsets are in design units.</summary>
    public List<CvgPointLightDto>? Lights { get; set; }

    /// <summary>Optional dress of a person after dark: a light taken in the hand.</summary>
    public CvgRigNightDto? AfterDark { get; set; }

    /// <summary>Optional springs on the Cape and Tail bones (ADR-063).</summary>
    public CvgSecondaryDto? Secondary { get; set; }

    /// <summary>Optional death style of a monster rig (<c>collapse</c>, <c>splat</c>, <c>dissolve</c>, <c>topple</c>).</summary>
    public string? DeathStyle { get; set; }

    /// <summary>How a monster arrives (<c>rise</c>, <c>leap</c>, <c>gather</c>, <c>burn</c>); required for every monster.</summary>
    public string? Arrival { get; set; }

    /// <summary>Whether the monster flies: its leap comes down from above and does not land.</summary>
    public bool Flies { get; set; }

    /// <summary>For one that walks in lava: the share of its height that stays under the surface as it swims there.</summary>
    public float LavaDraught { get; set; }

    /// <summary>
    /// What a monster is made of when it is struck (<c>flesh</c>, <c>wood</c>, <c>stone</c>, <c>bone</c>, <c>slime</c>,
    /// <c>spectral</c>, <c>ember</c>, <c>chitin</c>). Every monster file sets it; heroes and NPCs are flesh.
    /// </summary>
    public string? ImpactMaterial { get; set; }

    /// <summary>Optional melee attack clip of a monster rig (default <c>attack</c>).</summary>
    public string? MeleeClip { get; set; }

    /// <summary>Optional tremble amplitude, in world units, over the last part of an attack wind-up.</summary>
    public float WindupTremble { get; set; }

    /// <summary>Optional clip per skill action (lower_snake action kind, e.g. <c>spin_slash</c>) on character rigs.</summary>
    public Dictionary<string, string>? SkillClips { get; set; }
}
