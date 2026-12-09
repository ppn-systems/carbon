// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.ModTool;

internal static class Program
{
    private static int Main(string[] args) =>
        ModToolRunner.Run(args, Console.Out, Console.Error);
}
