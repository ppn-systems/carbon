// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Abstractions.Persistence.World;
using Carbon.Items.Containers;

namespace Carbon.Host.Tests;

/// <summary>
/// What a run over a field writes down: the messages of the farming in the order they were sent, and after each step the
/// stored rows and the bags. Messages that only move bodies and meters are left out.
/// </summary>
internal sealed class FarmingRecordedRun(TranscriptSink sink)
{
    private static readonly string[] s_kept =
    [
        "SendFarmPlot", "SendInventorySlotChangedEvent", "SendSystemNoticeEvent", "SendStructureChanged", "SendConstructionChanged",
        "SendCodexProgress", "SendQuestChangedEvent",
    ];

    private readonly List<string> _lines = [];
    private int _read;

    public string Text => string.Join('\n', _lines) + "\n";

    /// <summary>Writes down the messages since the last step, then what the caller knows of the step.</summary>
    public void Step(string name, params IEnumerable<string>[] state)
    {
        _lines.Add($"== {name}");
        string text = sink.Text;
        foreach (string line in text[_read..].Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (Array.Exists(s_kept, k => line.StartsWith(k + " ", StringComparison.Ordinal)))
            {
                _lines.Add(line);
            }
        }

        _read = text.Length;
        foreach (IEnumerable<string> part in state)
        {
            _lines.AddRange(part);
        }
    }

    public static IEnumerable<string> Rows(IEnumerable<FarmPlotRecord> rows, Func<ulong, string> owner) =>
        rows.OrderBy(r => r.TileY).ThenBy(r => r.TileX).Select(r =>
            $"row {r.TileX},{r.TileY} {owner(r.OwnerId)} crop={r.Crop} planted={r.PlantedAt} grown={r.GrownSeconds} settled={r.SettledAt} watered={r.WateredUntil}");

    public static IEnumerable<string> Bag(string name, InventoryContainer bag)
    {
        List<string> slots = [];
        for (int i = 0; i < bag.Capacity; i++)
        {
            ItemSlot slot = bag.GetSlot(i);
            if (!slot.IsEmpty)
            {
                slots.Add($"{i}:{slot.ItemId}x{slot.Quantity}:{slot.Durability:R}");
            }
        }

        return [$"bag {name} {string.Join(' ', slots)}"];
    }
}
