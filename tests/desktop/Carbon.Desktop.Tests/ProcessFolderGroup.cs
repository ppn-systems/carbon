// Copyright (c) 2026 PPN Systems. All rights reserved.

using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Tests that move the process's working folder or data folder run alone.</summary>
[CollectionDefinition(nameof(ProcessFolderGroup), DisableParallelization = true)]
public sealed class ProcessFolderGroup;
