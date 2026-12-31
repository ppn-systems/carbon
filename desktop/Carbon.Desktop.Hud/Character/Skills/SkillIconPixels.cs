// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Progression.Skills;

namespace Carbon.Desktop.Hud.Character.Skills;

/// <summary>
/// The pixel art of the skill icons (prompt 145): one 16x16 cell table per skill animation kind. <c>o</c> is the outline,
/// <c>L</c>, <c>M</c> and <c>D</c> the light, middle and dark values of the skill's hue, <c>.</c> is empty. The light
/// comes from the upper left.
/// </summary>
internal static class SkillIconPixels
{
    /// <summary>Cells along each side of an icon.</summary>
    public const int Size = 16;

    private static readonly string[] s_spinSlash =
    [
        ".....ooooooo....",
        "...ooLLLLLLLoo..",
        "..oLLMMMMMMMMLo.",
        ".oLMooooDMMMMMMo",
        ".oMo....oooMMMMo",
        "..o........oMMDo",
        "............oDo.",
        ".............o..",
        "..o.............",
        ".oLo............",
        "oLMMo........o..",
        "oMMMMooo....oMo.",
        "oMMMMMMLooooMDo.",
        ".oMMMMMMMMMDDo..",
        "..ooDDDDDDDoo...",
        "....ooooooo.....",
    ];

    private static readonly string[] s_arcaneWave =
    [
        "........oo......",
        ".......oDDo.....",
        ".....oo.oDDo....",
        "....oMMo.oDDo...",
        "...oooMMo.oDDo..",
        ".ooLLooMMooDDo..",
        "oLLoLLooMMooDDo.",
        "oLLLoLLoMMooDDo.",
        "oLMMoLLoMMooDDo.",
        "oMMoLLooMMooDDo.",
        ".ooLLooMMooDDo..",
        "...oooMMo.oDDo..",
        "....oMMo.oDDo...",
        ".....oo.oDDo....",
        ".......oDDo.....",
        "........oo......",
    ];

    private static readonly string[] s_selfAura =
    [
        ".......o........",
        "......oLo.......",
        ".....oLMo.......",
        ".....oLMMo......",
        "....oLLMMMo.....",
        "...oLLMMMMMo....",
        "..oLLLMMMMMMo...",
        "..oLLMMMMMMDooo.",
        "..oLMMMMMMMDoLLo",
        "..oMMMMMMMDDLLMo",
        "..oMMMMMMMDLLMMo",
        "...oMMMMMDLLMMDo",
        "....oMMDDDLMMDo.",
        ".....oooooDMDDo.",
        "........oDoooo..",
        ".........o......",
    ];

    private static readonly string[] s_earthSlam =
    [
        "..........ooooo.",
        ".........oLLLMDo",
        ".......ooLLLMDo.",
        "....oooDDDDDDo..",
        "...oLLLLLMMMDDo.",
        "..oLMMMMMMMMDo..",
        "..oLMDDDDMMMDo..",
        "..oLMMMMMMMMDo..",
        "..oLLoLLoLLoDo..",
        "..oDDoDDoDDoDo..",
        "...oo.oo.oo.o...",
        ".oo..........oo.",
        "oLLooo...ooooLLo",
        "oMMLLLo.oLLLMMMo",
        ".oDDDDDoDDDDDDo.",
        "..ooooo.oooooo..",
    ];

    private static readonly string[] s_shadowDash =
    [
        "........oooo....",
        ".......oLLLMo...",
        ".......oLMMDo...",
        ".oooo..oLMMDo...",
        "oMMMMo.oLMMDo...",
        ".oooo..oLMMDo...",
        ".ooooo.oLMMDDo..",
        "oMMMMMooLMMMMDo.",
        ".ooooooLLMMMMMMo",
        ".oooo.oLMMMMMMDo",
        "oMMMMooLMMMMMDDo",
        ".oooo.oDDDDDDDDo",
        "......oDDooooDDo",
        ".......oo....oo.",
        "................",
        "................",
    ];

    private static readonly string[] s_volleyShot =
    [
        ".oo......oo.....",
        "oDDooooooLLoo...",
        ".oDDMMMMMLLLLo..",
        "oDDooooooLLoo...",
        ".oo......oo.....",
        "...oo......oo...",
        "..oDDooooooLLoo.",
        "...oDDMMMMMLLLLo",
        "..oDDooooooLLoo.",
        "...oo......oo...",
        ".oo......oo.....",
        "oDDooooooLLoo...",
        ".oDDMMMMMLLLLo..",
        "oDDooooooLLoo...",
        ".oo......oo.....",
        "................",
    ];

    private static readonly string[] s_flameBurst =
    [
        ".......o........",
        "......oMo.......",
        "......oMMo....o.",
        "..o..oMMMo...oMo",
        ".oMo.oMMMMo.oMMo",
        ".oMMoMMMMMMooMMo",
        ".oMMMMMMLMMMMMMo",
        "oMMMMMMLLMMMMMMo",
        "oMMMMLLLLLMMMMMo",
        "oMMMLLLLLLLMMMDo",
        "oMMMLLLLLLLMMMDo",
        ".oMMLLLLLLLMMDo.",
        ".oMMMMLLLLMMDDo.",
        "..oDDMMMMMMDDo..",
        "...ooDDDDDDoo...",
        ".....oooooo.....",
    ];

    private static readonly string[] s_lightningStrike =
    [
        "........oooo....",
        ".......oLLLLo...",
        "......oLLMMo....",
        ".....oLLMMo.....",
        "....oLLMMo......",
        "...oLLMMooo.....",
        "..oLLMMLLLLo....",
        "..oLMMMMMMDo....",
        "...oooLMMDo.....",
        "....oLMMDo......",
        "....oMMDo.......",
        "...oMMDo........",
        "...oMDo.........",
        "..oMDo..........",
        "..oDo...........",
        "...o............",
    ];

    private static readonly string[] s_guardAegis =
    [
        ".oooooooooooooo.",
        "oLLLLLLLLLLLLLLo",
        "oLMMMMMMDDDDDDDo",
        "oLMMMMMMDDDDDDDo",
        "oLMMMMLLLLDDDDDo",
        "oLMMMMLLLLDDDDDo",
        "oLMMMMMLLDDDDDDo",
        "oLMMMMMMDDDDDDDo",
        ".oLMMMMMDDDDDDo.",
        ".oLMMMMMDDDDDDo.",
        "..oLMMMMDDDDDo..",
        "..oLMMMMDDDDDo..",
        "...oLMMMDDDDo...",
        "....oLMMDDDo....",
        ".....ooLDoo.....",
        ".......oo.......",
    ];

    private static readonly string[] s_unarmedFist =
    [
        "....oo.oo.oo....",
        "...oLLoLLoLLooo.",
        "..oLMMDMMDMMDLLo",
        "..oLMMDMMDMMDMMo",
        "..oLMMMMMMMMMMMo",
        "..oLMMMMMMMMMMMo",
        "..oLLLLLLLMMMMDo",
        "..oMMMMMMMDMMMDo",
        "...oMMMMMMMMMDo.",
        "...oMMMMMMMMDDo.",
        "....oMMMMMMDDo..",
        "....oLMMMMMDo...",
        "....oLMMMMMDo...",
        "....oDDDDDDDo...",
        ".....ooooooo....",
        "................",
    ];

    private static readonly string[] s_bladeEdge =
    [
        "............ooo.",
        "...........oLLLo",
        "..........oLLLMo",
        ".........oLLMMMo",
        "........oLLMMoo.",
        ".......oLLMMo...",
        "..oo..oLLMMo....",
        ".oLLooLLMMo.....",
        "..oLMLLMMo......",
        "...oLMMMo.......",
        "....oLMDo.......",
        "...oDDLMMo......",
        ".ooDDooDMMo.....",
        "oMMDo..ooDo.....",
        "oMDo.....o......",
        ".oo.............",
    ];

    private static readonly string[] s_staffFocus =
    [
        ".........oooo...",
        "........oLLLMo..",
        ".......oLLLMMMo.",
        ".......oLLMMMDo.",
        ".......oLMMMDDo.",
        "........oMMDDo..",
        ".......oMMooo...",
        "......oLMo......",
        ".....oLMDo......",
        "....oLMDo.......",
        "...oLMDo........",
        "..oLMDo.........",
        ".oLMDo..........",
        "oLMDo...........",
        "oMDo............",
        ".oo.............",
    ];

    private static readonly string[] s_bowString =
    [
        "....oooo........",
        "...oMMMMo.......",
        "...oLoMMMo......",
        "...oLoooMMo.....",
        "...oLo..oMMo....",
        "...oLo...oMMo...",
        ".oooLo....oMMo..",
        "oLLoLooooooMMoo.",
        "oMMMMMMMMMMMMLLo",
        "oLLoLooooooMMoo.",
        ".oooLo...oMMo...",
        "...oLo..oMMo....",
        "...oLoooMMo.....",
        "...oLoMMMo......",
        "...oDDDDo.......",
        "....oooo........",
    ];

    private static readonly string[] s_axeCleaver =
    [
        "........o.......",
        ".......oLoo.....",
        "......oLLLMo....",
        ".....oLLMMMMo...",
        "....oLLMMMMMMo..",
        "...oLMMMMMMMMDo.",
        "....oMMDMMMMMDo.",
        ".....oooDDMMMDo.",
        "......oDMoMMMDo.",
        ".....oDMo.oMDo..",
        "....oDMo...oo...",
        "...oDMo.........",
        "..oDMo..........",
        ".oDMo...........",
        "oDMo............",
        ".oo.............",
    ];

    private static readonly string[] s_pickaxeStrike =
    [
        "....ooooooo.....",
        "...oLLLLLLLoo...",
        "..oLMMMMMMMLLo..",
        "...oooooooMMMLo.",
        ".........oDMMMLo",
        "........oDMoMMLo",
        ".......oDMooMMLo",
        "......oDMo..oMLo",
        ".....oDMo...oMLo",
        "....oDMo....oMDo",
        "...oDMo.....oDo.",
        "..oDMo.......o..",
        ".oDMo...........",
        "oDMo............",
        ".oo.............",
        "................",
    ];

    /// <summary>Gets the rows of the icon of <paramref name="kind"/>, top to bottom.</summary>
    /// <param name="kind">Skill animation kind.</param>
    /// <returns><see cref="Size"/> rows of <see cref="Size"/> cells.</returns>
    public static ReadOnlySpan<string> Rows(SkillAnimationArchetype kind) => kind switch
    {
        SkillAnimationArchetype.SpinSlash => s_spinSlash,
        SkillAnimationArchetype.ArcaneWave => s_arcaneWave,
        SkillAnimationArchetype.EarthSlam => s_earthSlam,
        SkillAnimationArchetype.ShadowDash => s_shadowDash,
        SkillAnimationArchetype.VolleyShot => s_volleyShot,
        SkillAnimationArchetype.FlameBurst => s_flameBurst,
        SkillAnimationArchetype.LightningStrike => s_lightningStrike,
        SkillAnimationArchetype.GuardAegis => s_guardAegis,
        SkillAnimationArchetype.UnarmedFist => s_unarmedFist,
        SkillAnimationArchetype.BladeEdge => s_bladeEdge,
        SkillAnimationArchetype.StaffFocus => s_staffFocus,
        SkillAnimationArchetype.BowString => s_bowString,
        SkillAnimationArchetype.AxeCleaver => s_axeCleaver,
        SkillAnimationArchetype.PickaxeStrike => s_pickaxeStrike,
        SkillAnimationArchetype.SelfAura => s_selfAura,
        _ => s_selfAura,
    };
}
