// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Audio.Playback;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Systems;

namespace Carbon.Desktop.Audio.Creatures;

/// <summary>How far apart the sounds of a gait, or of a boat under way, fall and what each is, the hero's own and another's.</summary>
internal static class GaitSounds
{
    /// <summary>World units between two steps at a walk.</summary>
    public const float WalkStride = 68f;

    /// <summary>World units between two steps at a run, and between two hoof beats.</summary>
    public const float RunStride = 81f;

    /// <summary>World units between two heavy steps.</summary>
    public const float HeavyStride = 110f;

    /// <summary>World units between two wing beats.</summary>
    public const float WingStride = 90f;

    /// <summary>World units between two washes of a boat under way.</summary>
    public const float BoatStride = 138f;

    // Halfway between a walk and a sprint; above it the stride is a runner's.
    private const float RunPace = (MovementSystem.BaseWalkSpeed + MovementSystem.SprintSpeed) / 2f;

    /// <summary>Gets the way between two sounds of a gait at this pace.</summary>
    public static float StrideOf(Gait gait, float moved, float dt) => gait switch
    {
        Gait.Hooves => RunStride,
        Gait.Heavy => HeavyStride,
        Gait.Wings => WingStride,
        Gait.Boat => BoatStride,
        Gait.None or Gait.Feet or _ => moved > RunPace * dt ? RunStride : WalkStride,
    };

    /// <summary>Gets the cue of the hero's own gait on this ground.</summary>
    public static string OwnCue(Gait gait, BiomeKind biome, StructureKind floor, SwimState swim)
    {
        if (gait == Gait.Boat)
        {
            return AudioCueIds.BoatWash;
        }

        string step = WorldSoundCues.StepCue(biome, floor, swim);
        return gait == Gait.Hooves ? IsHard(step) ? AudioCueIds.HoofHard : AudioCueIds.HoofSoft : step;
    }

    /// <summary>Gets the cue of another's gait on this ground, or <see langword="null"/> for one that makes no sound.</summary>
    public static string? OtherCue(Gait gait, BiomeKind biome, StructureKind floor, SwimState swim) => gait switch
    {
        Gait.Feet => WorldSoundCues.OtherStepCue(biome, floor, swim),
        Gait.Hooves => IsHard(WorldSoundCues.StepCue(biome, floor, swim)) ? AudioCueIds.OtherHoofHard : AudioCueIds.OtherHoofSoft,
        Gait.Heavy => AudioCueIds.StepHeavy,
        Gait.Wings => AudioCueIds.WingBeat,
        Gait.Boat => AudioCueIds.OtherBoatWash,
        Gait.None or _ => null,
    };

    // Stone and wood ring under a hoof; everything else is earth to it.
    private static bool IsHard(string step) => step is AudioCueIds.StepStone or AudioCueIds.StepWood;
}
