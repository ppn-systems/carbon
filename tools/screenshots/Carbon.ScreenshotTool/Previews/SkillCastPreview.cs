// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>skill-cast</c>: a skill cast with the sample bar, shot when its effect is at its fullest.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SkillCastPreview(PreviewSeed seed) : SamplePreview(seed, CastFrame + FramesAfterCast)
{
    private const int CastFrame = 40;

    // Frames between the cast and the shot (one frame is 1/15 s under CARBON_CAPTURE_FRAMES).
    private const int FramesAfterCast = 3;
    private const ushort CastSkillId = 2;

    private bool _cast;

    public override string? Failure => base.Failure ?? (_cast ? null : "the skill was not cast");

    protected override void Push(MultiplayerSession client, int frame)
    {
        if (_cast)
        {
            return;
        }

        SampleStats.Push(client, health: 100f, withSkills: true);
        this.Pushed = true;
        if (frame >= CastFrame)
        {
            _cast = client.TryCastSkill(CastSkillId, client.LocalPlayerInterpolatedPosition + new Vector2(96f, 0f));
        }
    }
}
