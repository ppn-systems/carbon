// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Ui.Skin;

/// <summary>
/// The easing curves of menus, windows and HUD (docs/art/look.md rule 8). Every curve takes a progress that is clamped to
/// <c>[0, 1]</c>, starts at 0 and ends at 1. Motion that follows a moving target uses <see cref="UiSpring"/>.
/// </summary>
public static class UiMotion
{
    /// <summary>The overshoot of <see cref="EaseOutBack"/> that entering UI uses.</summary>
    public const float BackOvershoot = 1.4f;

    /// <summary>Fast start, soft landing.</summary>
    public static float EaseOutCubic(float t)
    {
        float inverse = 1f - Math.Clamp(t, 0f, 1f);
        return 1f - (inverse * inverse * inverse);
    }

    /// <summary>Soft start, fast end: what leaving UI uses.</summary>
    public static float EaseInCubic(float t)
    {
        float u = Math.Clamp(t, 0f, 1f);
        return u * u * u;
    }

    /// <summary>Passes the target and settles back on it: what entering UI uses.</summary>
    /// <param name="t">Progress.</param>
    /// <param name="overshoot">The <c>s</c> of the back curve; 0 makes it <see cref="EaseOutCubic"/>.</param>
    public static float EaseOutBack(float t, float overshoot = BackOvershoot)
    {
        float u = Math.Clamp(t, 0f, 1f) - 1f;
        return 1f + ((overshoot + 1f) * u * u * u) + (overshoot * u * u);
    }
}
