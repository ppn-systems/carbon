// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The guild page of a player in no guild: it switches between the directory and founding one.</summary>
internal sealed class SocialGuildBrowserTab : ISocialPage
{
    public SocialGuildDirectoryPage Directory { get; } = new();

    public SocialGuildCreatePage Create { get; } = new();

    public void Reset()
    {
        this.Directory.Reset();
        this.Create.Reset();
    }

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        SocialModalState state = frame.State;
        BrowserLayout layout = BrowserLayout.For(in content);
        if (layout.Directory.Contains(mouse))
        {
            state.BlurAllInputs();
            state.GuildBrowserMode = SocialGuildBrowserMode.Directory;
            state.DirectoryRefreshPending = true;
            this.Directory.Reset();
            return true;
        }

        if (layout.Create.Contains(mouse))
        {
            state.GuildBrowserMode = SocialGuildBrowserMode.Create;
            state.FocusInput(state.CreateNameInput);
            return true;
        }

        if (state.GuildBrowserMode == SocialGuildBrowserMode.Directory && layout.Refresh.Contains(mouse))
        {
            state.BlurAllInputs();
            state.DirectoryRefreshPending = true;
            return true;
        }

        return this.Page(state).Click(in frame, layout.Body, mouse);
    }

    public void Observe(in SocialFrame frame) => this.Page(frame.State).Observe(in frame);

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) =>
        this.Page(frame.State).Drag(in frame, BrowserLayout.For(in content).Body, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches) =>
        this.Page(frame.State).Wheel(in frame, BrowserLayout.For(in content).Body, mouse, notches);

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        BrowserLayout layout = BrowserLayout.For(in content);
        bool directory = frame.State.GuildBrowserMode == SocialGuildBrowserMode.Directory;
        SocialControls.Chip(spriteBatch, skin, layout.Directory, directory, frame.Pointer);
        SocialControls.Chip(spriteBatch, skin, layout.Create, !directory, frame.Pointer);
        if (directory)
        {
            RectangleF refresh = layout.Refresh;
            SocialControls.Button(spriteBatch, skin, in refresh, UiButtonKind.Secondary, frame.Pointer.State(in refresh));
        }

        this.Page(frame.State).DrawSkin(spriteBatch, skin, in frame, layout.Body);
    }

    public void DrawGeometry(GeometryBatch batch, in SocialFrame frame, in RectangleF content) =>
        this.Page(frame.State).DrawGeometry(batch, in frame, BrowserLayout.For(in content).Body);

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        BrowserLayout layout = BrowserLayout.For(in content);
        bool directory = frame.State.GuildBrowserMode == SocialGuildBrowserMode.Directory;
        UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get("social.directory.subtab"), layout.Directory, directory);
        UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get("social.create.subtab"), layout.Create, !directory);
        if (directory)
        {
            RectangleF refresh = layout.Refresh;
            UiButton.DrawLabel(
                spriteBatch, fonts.Ui, GameText.Get("social.directory.refresh"), in refresh, frame.Pointer.State(in refresh), UiMetrics.CaptionScale);
        }

        this.Page(frame.State).DrawText(spriteBatch, skin, fonts, in frame, layout.Body);
    }

    private ISocialPage Page(SocialModalState state) =>
        state.GuildBrowserMode == SocialGuildBrowserMode.Directory ? this.Directory : this.Create;
}
