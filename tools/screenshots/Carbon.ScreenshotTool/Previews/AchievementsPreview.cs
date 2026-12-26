// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Hud.Codex;
using Carbon.Progression.Achievements;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>achievements</c>: the codex tab of the real session (ADR-108).</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class AchievementsPreview(PreviewSeed seed) : UiPreview
{
    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (!seed.Hud.CodexWindow.IsOpen)
        {
            seed.Hud.Input.OpenCodexModal();
            seed.Hud.CodexWindow.State.ActiveTab = CodexModalTab.Achievements;
            seed.Hud.CodexWindow.State.SelectedAchievementGroup = AchievementGroup.Challenge;
        }

        return null;
    }
}
