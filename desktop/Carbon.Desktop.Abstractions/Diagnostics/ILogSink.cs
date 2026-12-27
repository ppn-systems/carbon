// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Diagnostics;

/// <summary>Takes every whole line the program printed. Any thread calls it.</summary>
public interface ILogSink
{
    /// <summary>Takes <paramref name="line"/>.</summary>
    void Take(in LogLine line);
}
