// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Scenes.Browsing;

/// <summary>One page of a list screen, the list or a form: its title, its band, its layout, its input and its drawing.</summary>
internal interface IMenuPage
{
    /// <summary>Gets the title over the page.</summary>
    string Title { get; }

    /// <summary>Gets the top of the page's middle band.</summary>
    float BandTop { get; }

    /// <summary>Places the controls between the band's edges and returns the rectangle they take.</summary>
    RectangleF Layout(int width, float bandTop, float bandBottom);

    /// <summary>Takes one frame of input.</summary>
    MenuStep Update(in MenuFrame frame);

    /// <summary>Receives a typed character.</summary>
    void AppendChar(char ch);

    /// <summary>Deletes one character.</summary>
    void Backspace();

    void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin);

    void DrawGeometry(GeometryBatch geometry, BitmapFont font, in MenuCanvas canvas);

    void DrawTexts(SpriteBatch spriteBatch, BitmapFont font, in MenuCanvas canvas);
}
