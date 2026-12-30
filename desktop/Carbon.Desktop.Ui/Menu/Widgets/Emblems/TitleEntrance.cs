// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Ui.Menu.Widgets.Emblems;

/// <summary>
/// Times the first entrance of the title screen (docs/art/menu-ui.md rule 2): the name arrives, then what is under it, one
/// step after another.
/// </summary>
internal static class TitleEntrance
{
    /// <summary>Seconds one part takes to arrive.</summary>
    public const float PartSeconds = 0.32f;

    /// <summary>Seconds between one part and the next.</summary>
    public const float StaggerSeconds = 0.06f;

    /// <summary>
    /// Gets how far the part <paramref name="order"/> (0 = the name) has arrived <paramref name="elapsed"/> seconds after
    /// the screen appeared, 0 to 1.
    /// </summary>
    public static float Arrival(float elapsed, int order) => UiMotion.EaseOutCubic((elapsed - (order * StaggerSeconds)) / PartSeconds);

    /// <summary>Gets whether the part <paramref name="order"/> has arrived in full.</summary>
    public static bool HasArrived(float elapsed, int order) => elapsed >= PartSeconds + (order * StaggerSeconds);
}
