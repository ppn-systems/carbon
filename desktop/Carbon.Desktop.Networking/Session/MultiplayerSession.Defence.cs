// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;

namespace Carbon.Desktop.Networking.Session;

/// <summary>Base defence (ADR-096); the view lives in <see cref="DefenceSession"/>.</summary>
public sealed partial class MultiplayerSession
{
    private readonly DefenceSession _defence;

    /// <inheritdoc/>
    public DefenceView LocalDefence => _defence.View;

    private void ShowDefenceNotice(DefencePhase phase, int seconds)
    {
        string text = phase == DefencePhase.Cooldown
            ? GameText.Format("defence.notice.cooldown", new TextArg("minutes", (seconds + 59) / 60))
            : GameText.Get(DefenceText.NoticeKey(phase));
        HudNotice notice = phase == DefencePhase.Won ? HudNotice.Info(text) : HudNotice.Warning(text);
        lock (_world.Gate)
        {
            _hudNotifications.Add(notice);
        }
    }
}
