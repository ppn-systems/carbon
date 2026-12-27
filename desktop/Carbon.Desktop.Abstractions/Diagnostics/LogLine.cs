// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.Diagnostics;

/// <summary>One line the program printed.</summary>
/// <param name="At">When, on the clock of the log.</param>
/// <param name="Text">The line without its end.</param>
/// <param name="IsError">Whether it was written to the error stream.</param>
public readonly record struct LogLine(DateTimeOffset At, string Text, bool IsError);
