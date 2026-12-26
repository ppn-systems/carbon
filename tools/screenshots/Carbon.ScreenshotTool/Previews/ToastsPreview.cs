// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.ScreenshotTool.Previews;

/// <summary><c>toasts</c>: a full stack of five toasts of every tone, pushed again every 4 s so any capture frame holds them.</summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class ToastsPreview(PreviewSeed seed) : UiPreview
{
    private long _nextMs;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        long nowMs = Environment.TickCount64;
        if (nowMs >= _nextMs)
        {
            _nextMs = nowMs + 4000L;
            seed.Hud.PushNotification(GameText.Get("refusal.bag_full"), NoticeTone.Warning);
            seed.Hud.PushNotification(GameText.Get("player_trade.request_sent"));
            seed.Hud.PushNotification(GameText.Get("duel.invite_sent"), NoticeTone.Success);
            seed.Hud.PushNotification(GameText.Get("build.trust.failed"), NoticeTone.Error);
            seed.Hud.PushNotification(GameText.Get("fishing.bag_full"), NoticeTone.Warning);
        }

        return null;
    }
}
