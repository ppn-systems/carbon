// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Vitals;

/// <summary>Rectangles of the vitals row; one computation shared by the geometry and text passes.</summary>
internal readonly struct VitalsLayout
{
    public readonly RectangleF Hp;
    public readonly RectangleF Mp;
    public readonly RectangleF Stamina;
    public readonly RectangleF Food;
    public readonly RectangleF Rest;

    private VitalsLayout(RectangleF hp, RectangleF mp, RectangleF stamina, RectangleF food, RectangleF rest)
    {
        Hp = hp;
        Mp = mp;
        Stamina = stamina;
        Food = food;
        Rest = rest;
    }

    private const float MainBarHeight = 17f;
    private const float ThinBarHeight = 7f;
    private const float ThinBarGap = 3f;
    private const float SideBarHeight = 17f;

    // [HP ........][MP ......] [food] [rest]
    // [stamina ..............]
    public static VitalsLayout Compute(float startX, float totalWidth, float barsY)
    {
        const float gap = UiMetrics.Space2;
        float barsX = startX;
        float available = totalWidth - (gap * 3f);
        float hpW = MathF.Floor(available * 0.36f);
        float mpW = MathF.Floor(available * 0.30f);
        float sideW = MathF.Floor((totalWidth - hpW - mpW - (gap * 3f)) * 0.5f);
        float mpX = barsX + hpW + gap;
        float foodX = mpX + mpW + gap;
        float restX = startX + totalWidth - sideW;
        float sideY = barsY + MathF.Floor((MainBarHeight + ThinBarGap + ThinBarHeight - SideBarHeight) * 0.5f);
        return new VitalsLayout(
            new RectangleF(barsX, barsY, hpW, MainBarHeight),
            new RectangleF(mpX, barsY, mpW, MainBarHeight),
            new RectangleF(barsX, barsY + MainBarHeight + ThinBarGap, hpW + gap + mpW, ThinBarHeight),
            new RectangleF(foodX, sideY, sideW, SideBarHeight),
            new RectangleF(restX, sideY, sideW, SideBarHeight));
    }
}
