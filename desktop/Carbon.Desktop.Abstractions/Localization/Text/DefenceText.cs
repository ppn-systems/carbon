// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Defence;

namespace Carbon.Desktop.Abstractions.Localization.Text;

/// <summary>Locale keys of base defence (ADR-096).</summary>
public static class DefenceText
{
    /// <summary>Gets the key of the notice for <paramref name="phase"/>.</summary>
    public static string NoticeKey(DefencePhase phase) => phase switch
    {
        DefencePhase.Won => "defence.notice.won",
        DefencePhase.PostFallen => "defence.notice.post_fallen",
        DefencePhase.Abandoned => "defence.notice.abandoned",
        DefencePhase.Cancelled => "defence.notice.cancelled",
        DefencePhase.NoRights => "defence.notice.no_rights",
        DefencePhase.NoPost => "defence.notice.no_post",
        DefencePhase.Forbidden => "defence.notice.forbidden",
        DefencePhase.Cooldown => "defence.notice.cooldown",
        DefencePhase.Busy => "defence.notice.busy",
        DefencePhase.WorldFull => "defence.notice.world_full",
        DefencePhase.HornOwed => "defence.notice.horn_owed",
        DefencePhase.BagLocked => "defence.notice.bag_locked",
        DefencePhase.None or DefencePhase.Active or _ => "defence.notice.forbidden",
    };

    /// <summary>Gets the key of the banner title for a running or ended battle.</summary>
    public static string TitleKey(DefencePhase phase) => phase switch
    {
        DefencePhase.Active => "defence.banner.wave",
        DefencePhase.Won => "defence.banner.won",
        DefencePhase.PostFallen => "defence.banner.post_fallen",
        DefencePhase.Abandoned => "defence.banner.abandoned",
        DefencePhase.Cancelled => "defence.banner.cancelled",
        DefencePhase.None or DefencePhase.NoRights or DefencePhase.NoPost or DefencePhase.Forbidden or
            DefencePhase.Cooldown or DefencePhase.Busy or DefencePhase.WorldFull or
            DefencePhase.HornOwed or DefencePhase.BagLocked or _ => "defence.banner.cancelled",
    };
}
