// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The hammer at one moment, and what a blow does to the item and the stage, in cells.</summary>
internal readonly record struct HammerBeat(HammerPose Pose, int Dip, int Shake)
{
    public static HammerBeat Rest => new(HammerPose.Rest, 0, 0);

    /// <summary>Gets the hammer lifted clear, with nothing pushed.</summary>
    public static HammerBeat Held(HammerPose pose) => new(pose, 0, 0);
}

/// <summary>Which pose the hammer is in, when: it hangs a moment before it falls, and on the hit the item gives.</summary>
internal static class HammerChoreography
{
    private const float Period = SmithTimeline<EnhancementOutcome>.BlowPeriod;
    private const float Hit = 0.1f;

    /// <summary>The forge's charge: raise, hang, fall.</summary>
    public static HammerBeat Charge(float time, in StageStyle style)
    {
        float u = time % Period / Period;
        bool struck = time >= Period;
        return u < 0.22f && struck ? Blow(u * Period, in style)
            : HammerBeat.Held(u < 0.38f ? HammerPose.Lifted : u < 0.82f ? HammerPose.Raised : HammerPose.Falling);
    }

    /// <summary>The repair's work: short quick blows, never raised high.</summary>
    public static HammerBeat Mend(float time, in StageStyle style)
    {
        float u = time % Period / Period;
        return u < 0.22f && time >= Period ? Blow(u * Period, in style)
            : HammerBeat.Held(u < 0.72f ? HammerPose.Lifted : HammerPose.Falling);
    }

    /// <summary>The last blow and the hammer's way out of the picture's middle.</summary>
    public static HammerBeat Outcome(float time, EnhancementOutcome outcome, in StageStyle style)
    {
        if (time < Hit)
        {
            return Blow(time, in style);
        }

        return outcome switch
        {
            // A clank: the hammer springs back high before it settles.
            EnhancementOutcome.NoChange => HammerBeat.Held(time < 0.42f && !style.ReduceMotion ? HammerPose.Raised : HammerPose.Lifted),
            EnhancementOutcome.Success or EnhancementOutcome.Destroyed => HammerBeat.Held(time < 0.24f ? HammerPose.Lifted : HammerPose.Rest),
            EnhancementOutcome.Downgrade or EnhancementOutcome.None => HammerBeat.Held(HammerPose.Lifted),
            _ => HammerBeat.Held(HammerPose.Lifted),
        };
    }

    /// <summary>The repair's last blow.</summary>
    public static HammerBeat Answer(float time, in StageStyle style) =>
        time < Hit ? Blow(time, in style) : HammerBeat.Held(time < 0.3f ? HammerPose.Lifted : HammerPose.Rest);

    private static HammerBeat Blow(float age, in StageStyle style) =>
        style.ReduceMotion ? HammerBeat.Held(HammerPose.Struck) : new HammerBeat(HammerPose.Struck, 1, age < 0.05f ? 1 : 0);
}
