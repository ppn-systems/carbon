// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Rift;

/// <summary>The words for what the server reports about a rift. The keys are constants, so looking them up allocates nothing.</summary>
internal static class RiftText
{
    public static string Name(RiftModifier modifier) => GameText.Get(modifier switch
    {
        RiftModifier.Volatile => "rift.rule.volatile",
        RiftModifier.Bodyguards => "rift.rule.bodyguards",
        RiftModifier.ToxicFloor => "rift.rule.toxic_floor",
        RiftModifier.Swift => "rift.rule.swift",
        RiftModifier.Withering => "rift.rule.withering",
        RiftModifier.Frenzied => "rift.rule.frenzied",
        RiftModifier.Fortified => "rift.rule.fortified",
        RiftModifier.Regenerating => "rift.rule.regenerating",
        RiftModifier.Vampiric => "rift.rule.vampiric",
        RiftModifier.Swarming => "rift.rule.swarming",
        RiftModifier.None or _ => "rift.rule.none",
    });

    public static string Description(RiftModifier modifier) => GameText.Get(modifier switch
    {
        RiftModifier.Volatile => "rift.rule.volatile.desc",
        RiftModifier.Bodyguards => "rift.rule.bodyguards.desc",
        RiftModifier.ToxicFloor => "rift.rule.toxic_floor.desc",
        RiftModifier.Swift => "rift.rule.swift.desc",
        RiftModifier.Withering => "rift.rule.withering.desc",
        RiftModifier.Frenzied => "rift.rule.frenzied.desc",
        RiftModifier.Fortified => "rift.rule.fortified.desc",
        RiftModifier.Regenerating => "rift.rule.regenerating.desc",
        RiftModifier.Vampiric => "rift.rule.vampiric.desc",
        RiftModifier.Swarming => "rift.rule.swarming.desc",
        RiftModifier.None or _ => "rift.rule.none",
    });

    public static string End(RiftEndReason reason) => GameText.Get(reason switch
    {
        RiftEndReason.Completed => "rift.end.completed",
        RiftEndReason.TimedOut => "rift.end.timed_out",
        RiftEndReason.Left => "rift.end.left",
        RiftEndReason.Disconnected => "rift.end.disconnected",
        RiftEndReason.PartyDisbanded => "rift.end.party_disbanded",
        RiftEndReason.Full => "rift.end.full",
        RiftEndReason.Cancelled or RiftEndReason.None or _ => "rift.end.cancelled",
    });

    public static string Error(RiftError error) => GameText.Get(error switch
    {
        RiftError.OutOfRange => "rift.error.out_of_range",
        RiftError.NotLeader => "rift.error.not_leader",
        RiftError.NotEnoughMembers => "rift.error.not_enough_members",
        RiftError.TierLocked => "rift.error.tier_locked",
        RiftError.Busy => "rift.error.busy",
        RiftError.Full => "rift.error.full",
        RiftError.Unavailable => "rift.error.unavailable",
        RiftError.InvalidRequest or RiftError.None or _ => "rift.error.invalid",
    });
}
