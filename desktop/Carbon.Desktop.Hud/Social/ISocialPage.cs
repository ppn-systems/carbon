// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social;

/// <summary>One page under the social window's tabs: it lays itself out, takes input and draws.</summary>
internal interface ISocialPage
{
    /// <summary>Scrolls every list of the page back to its top.</summary>
    void Reset();

    /// <summary>Takes a left press inside the window; <see langword="true"/> when it was the page's.</summary>
    bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse);

    void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse);

    bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches);

    void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content);

    void DrawGeometry(GeometryBatch batch, in SocialFrame frame, in RectangleF content)
    {
    }

    void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content);

    /// <summary>Takes what the page's controls mean this frame, for those that can change under the pointer.</summary>
    void Observe(in SocialFrame frame)
    {
    }
}
