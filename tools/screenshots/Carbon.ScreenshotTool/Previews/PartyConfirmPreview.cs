// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Input;
using Carbon.Graphics.Batching.Common;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>party-confirm</c>: the party, and one real click on the first member's Kick button shortly before the capture, so it
/// shows the question.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class PartyConfirmPreview(PreviewSeed seed) : UiPreview
{
    private const int ClickFrame = 17;

    private readonly PartyPreview _party = new(seed, away: false);
    private int _inputFrames;

    public override DesktopInputFrame PinInput(in DesktopInputFrame input)
    {
        if (++_inputFrames != ClickFrame)
        {
            return input;
        }

        RectangleF kick = PartyFrameWidget.KickRect(1, seed.Hud.Surface.LeftColumn.Party);
        return input with { MouseScreenPosition = new Vector2(kick.X + (kick.Width / 2f), kick.Y + (kick.Height / 2f)), LeftClickPressed = true };
    }

    public override Vector2? Apply(in PreviewFrame frame) => _party.Apply(frame);
}
