// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Desktop.Abstractions.Diagnostics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Settings;

namespace Carbon.Desktop.Hud.Diagnostics;

/// <summary>The lines of the debug panel: the facts, then the newest lines of the log. A line is made again only when it changes.</summary>
internal sealed class DebugPanelText(LogRing log)
{
    /// <summary>How many lines of the log show.</summary>
    public const int LogLines = 8;

    private const int MostFacts = 7;

    private readonly CachedText[] _cache = CachedText.CreateArray(MostFacts);
    private readonly string[] _facts = new string[MostFacts];
    private readonly LogLine[] _latest = new LogLine[LogLines];
    private readonly (string Text, bool IsError)[] _lines = new (string, bool)[LogLines];
    private long _revision = -1;
    private int _factCount;
    private int _lineCount;

    /// <summary>Gets the lines of the facts.</summary>
    public ReadOnlySpan<string> Facts => _facts.AsSpan(0, _factCount);

    /// <summary>Gets the newest lines of the log, oldest first.</summary>
    public ReadOnlySpan<(string Text, bool IsError)> Log => _lines.AsSpan(0, _lineCount);

    /// <summary>Takes the facts of this moment and the log's newest lines.</summary>
    public void Take(in DebugFacts facts)
    {
        _factCount = 0;
        this.Add("debug.frames", new TextArg("fps", facts.Fps), new TextArg("ms", facts.WorstFrameMs));
        this.AddPing(facts.Ping);
        if (facts.ServerAddress is { } address)
        {
            this.Add("debug.server", new TextArg("address", address));
        }
        else
        {
            _facts[_factCount++] = GameText.Get("debug.own_world");
        }

        if (facts.Place is { } place)
        {
            this.Add("debug.place", new TextArg("x", place.TileX), new TextArg("y", place.TileY), new TextArg("biome", GameText.Get(place.BiomeKey)));
        }

        this.Add("debug.drawn", new TextArg("draws", facts.DrawCalls), new TextArg("vertices", facts.Vertices));
        _facts[_factCount++] = facts.GraphicsCard;
        this.Add(
            "debug.graphics",
            new TextArg("quality", GameText.Get(SettingsOptionLabels.GraphicsQualityLabelKey(facts.Quality))),
            new TextArg("version", facts.Version));
        this.TakeLog();
    }

    // No old number stays for now; what the last minute came to stays, which matters most while nothing answers.
    private void AddPing(in PingReading ping)
    {
        bool known = ping.State == PingState.Measured;
        if (!known && ping.Worst == 0 && ping.Lost == 0)
        {
            _facts[_factCount++] = GameText.Get("debug.ping_none");
            return;
        }

        this.Add(
            "debug.ping",
            known ? new TextArg("now", ping.Milliseconds) : new TextArg("now", GameText.Get("debug.ping_unknown")),
            new TextArg("avg", ping.Average),
            new TextArg("worst", ping.Worst),
            new TextArg("lost", ping.Lost));
    }

    private void Add(string key, params ReadOnlySpan<TextArg> args)
    {
        _facts[_factCount] = _cache[_factCount].Format(key, args);
        _factCount++;
    }

    private void TakeLog()
    {
        long revision = log.Revision;
        if (revision == _revision)
        {
            return;
        }

        _revision = revision;
        _lineCount = log.CopyLatest(_latest);
        for (int i = 0; i < _lineCount; i++)
        {
            LogLine line = _latest[i];
            _lines[i] = (string.Create(CultureInfo.InvariantCulture, $"{line.At:HH:mm:ss} {line.Text}"), line.IsError);
        }
    }
}
