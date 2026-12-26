// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Items.Catalog;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool.Previews;

/// <summary>
/// <c>item-break:N</c> (ADR-035): the break toast for the item in slot N every 2 s, and its shatter shards every 0.4 s so any
/// capture frame shows them. The item is not touched.
/// </summary>
/// <param name="seed">What the preview is made from.</param>
internal sealed class ItemBreakPreview(PreviewSeed seed) : UiPreview
{
    private long _nextToastMs;
    private long _nextShatterMs;

    public override Vector2? Apply(in PreviewFrame frame)
    {
        if (!int.TryParse(seed.Argument, NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) ||
            slot < 0 || slot >= PlayerInventoryLayout.TotalCapacity)
        {
            return null;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        seed.Session.CopyInventorySlots(slots);
        ItemSlot item = slots[slot];
        if (item.IsEmpty)
        {
            return null;
        }

        long nowMs = Environment.TickCount64;
        if (nowMs >= _nextToastMs)
        {
            // Repeated every 2 s so a capture frame always holds the toast (it collapses into one with a count).
            _nextToastMs = nowMs + 2000L;
            seed.Hud.PushNotification(GameText.Format("durability.broke", new TextArg("item", seed.Session.Items.GetDisplayName(item.ItemId))), NoticeTone.Error);
        }

        long now = Environment.TickCount64;
        if (frame.Feedback is { } feedback && now >= _nextShatterMs)
        {
            _nextShatterMs = now + 400L;
            feedback.SpawnItemBreakShatter(new ItemBreakEvent(seed.Session.LocalPlayerInterpolatedPosition, item.ItemId, item.UpgradeLevel), now / 1000f);
        }

        return null;
    }
}
