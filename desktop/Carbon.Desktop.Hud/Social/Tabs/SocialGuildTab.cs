// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Social.Guild;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The page of the player's guild: its parts in reading order, from the banner to the invite card.</summary>
internal sealed class SocialGuildTab : ISocialPage
{
    private readonly GuildBanner _banner = new();
    private readonly GuildRoster _roster = new();
    private readonly GuildChosenMemberCard _chosen;

    public SocialGuildTab()
    {
        this.Members = new GuildMemberList(_roster);
        _chosen = new GuildChosenMemberCard(_roster);
    }

    public GuildMemberList Members { get; }

    public GuildNoticeCard Notice { get; } = new();

    public GuildInviteCard Invite { get; } = new();

    public void Reset()
    {
        this.Members.List.Reset();
        _roster.Forget();
    }

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        GuildLayout layout = Layout(in frame, in content);
        if (this.Members.PressSearch(in frame, in layout, mouse)
            || this.Invite.PressField(in frame, in layout, mouse)
            || this.Notice.Press(in frame, in layout, mouse))
        {
            return true;
        }

        frame.State.BlurAllInputs();
        return _banner.Press(in frame, in layout, mouse)
            || this.Members.Press(in frame, in layout, mouse)
            || this.Invite.Press(in frame, in layout, mouse)
            || _chosen.Press(in frame, in layout, mouse);
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse) =>
        this.Members.List.Drag(Layout(in frame, in content).List, mouse);

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        GuildLayout layout = Layout(in frame, in content);
        return this.Members.Wheel(in frame, in layout, mouse, notches);
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        GuildLayout layout = Layout(in frame, in content);
        _banner.DrawSkin(spriteBatch, skin, in frame, in layout);
        this.Members.DrawSkin(spriteBatch, skin, in frame, in layout);
        this.Notice.DrawSkin(spriteBatch, skin, in frame, in layout);
        _chosen.DrawSkin(spriteBatch, skin, in frame, in layout);
        this.Invite.DrawSkin(spriteBatch, skin, in frame, in layout);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        GuildLayout layout = Layout(in frame, in content);
        _banner.DrawText(spriteBatch, fonts, in frame, in layout);
        this.Members.DrawText(spriteBatch, skin, fonts, in frame, in layout);
        this.Notice.DrawText(spriteBatch, skin, fonts, in frame, in layout);
        _chosen.DrawText(spriteBatch, fonts, in frame, in layout);
        this.Invite.DrawText(spriteBatch, skin, fonts, in frame, in layout);
    }

    private static GuildLayout Layout(in SocialFrame frame, in RectangleF content) =>
        GuildLayout.For(in content, GuildPermissions.CanInvite(frame.Snapshot.MyRank));
}
