// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Networking.Session;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>skills-cooldown</c>: six skills on the bar, all cooling.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class SkillsCooldownPreview(PreviewSeed seed) : SamplePreview(seed, shotFrame: 40)
{
    protected override void Push(MultiplayerSession client, int frame)
    {
        SampleStats.Push(client, health: 100f, withSkills: true, cooling: true);
        this.Pushed = true;
    }
}
