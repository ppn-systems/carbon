// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Skin;

namespace Carbon.Desktop.Hud.ItemCells.Stage;

/// <summary>
/// How a thing on a stage comes: it swells and settles while its light flares and falls. Reduce Motion keeps the size,
/// Reduce Flashes dims the flare.
/// </summary>
internal static class ThingStageMotion
{
    public const float SwellSeconds = 0.22f;
    public const float FlareSeconds = 0.5f;

    private const float Swell = 0.12f;
    private const float FlashShare = 0.35f;

    /// <summary>Gets the share of its size the thing is drawn at, <paramref name="age"/> seconds after it came.</summary>
    public static float Scale(float age, bool reduceMotion) =>
        reduceMotion || age < 0f || age >= SwellSeconds ? 1f : 1f + (Swell * (1f - UiMotion.EaseOutBack(age / SwellSeconds)));

    /// <summary>Gets how far above its rest the light is, from 1 down to 0.</summary>
    public static float Flare(float age, bool reduceFlashes) =>
        age < 0f || age >= FlareSeconds ? 0f : (1f - UiMotion.EaseOutCubic(age / FlareSeconds)) * (reduceFlashes ? FlashShare : 1f);
}
