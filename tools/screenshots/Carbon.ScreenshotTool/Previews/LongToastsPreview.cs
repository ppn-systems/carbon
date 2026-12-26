// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>toasts-long</c>: the longest toasts (prompt 236), pushed again every 4 s so any capture frame holds them.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class LongToastsPreview(PreviewSeed seed) : UiPreview
{
    private long _nextMs;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        long nowMs = Environment.TickCount64;
        if (nowMs >= _nextMs)
        {
            _nextMs = nowMs + 4000L;
            seed.Hud.PushNotification(GameText.Format("net.server_busy_wait", new TextArg("seconds", 120)), NoticeTone.Warning);
            seed.Hud.PushNotification(GameText.Get("forge.need_station"), NoticeTone.Info);
            seed.Hud.PushNotification(GameText.Get("pets.result.not_yours"), NoticeTone.Error);
            seed.Hud.PushNotification(GameText.Get("defence.notice.bag_locked"), NoticeTone.Warning);
            seed.Hud.PushNotification(GameText.Get("duel.invite_sent"), NoticeTone.Success);
        }

        return null;
    }
}
