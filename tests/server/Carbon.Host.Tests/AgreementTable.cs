// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// Reasons against an agreement, in the order they are answered. All of them apply at once; each row expects its own
/// answer and is then taken away, so a row that answered out of turn shows up.
/// </summary>
internal sealed class AgreementTable<TResult>(Func<TResult> ask, params (TResult Expected, Action Apply, Action Undo)[] rows)
    where TResult : struct, Enum
{
    public void Check()
    {
        foreach ((TResult _, Action apply, Action _) in rows)
        {
            apply();
        }

        for (int i = 0; i < rows.Length; i++)
        {
            ask().Should().Be(rows[i].Expected, "row " + i);
            rows[i].Undo();
        }
    }
}
