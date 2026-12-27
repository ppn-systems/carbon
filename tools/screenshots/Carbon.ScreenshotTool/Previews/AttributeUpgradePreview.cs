// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Growth;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>attribute-upgrade</c>: once the player window is up, the popup of the attribute with the largest price.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class AttributeUpgradePreview(PreviewSeed seed) : OncePreview
{
    protected override bool TryShow()
    {
        if (!seed.Hud.PlayerWindow.IsOpen)
        {
            return false;
        }

        seed.Hud.CharacterTab.OpenCharacterUpgradePopup(PrimaryAttributeId.Agility);
        return true;
    }
}
