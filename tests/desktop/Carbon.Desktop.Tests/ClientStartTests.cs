// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Diagnostics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Linq;
using Carbon.App.Abstractions.Diagnostics;
using Carbon.App.Abstractions.Localization;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client starts without a terminal, and a start that fails still says so.</summary>
[Collection("GameText")]
public sealed class ClientStartTests : IDisposable
{
    private readonly ILocalizer _previous = GameText.Current;

    public ClientStartTests() => GameText.Current = EnglishText.Create();

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void The_client_is_a_window_program()
    {
        XDocument project = XDocument.Load(Path.Combine(RepositoryPaths.Root, "desktop", "Carbon.Desktop", "Carbon.Desktop.csproj"));

        project.Descendants("OutputType").Should().ContainSingle()
            .Which.Value.Should().Be("WinExe", "a console program opens a terminal beside the game on Windows");
    }

    [Fact]
    public void Report_AFaultBeforeTheFirstFrame_ShowsOneSentenceAndKeepsTheStack()
    {
        RecordingBox box = new();
        using StringWriter error = new();
        StartFailure failure = new(new RunDiagnostics(new LogRing(), "/home/player/logs"), box, error);

        int code = failure.Report(Thrown("OpenGL 3.3 is needed."));

        code.Should().Be(StartFailure.ExitCode).And.NotBe(0);
        box.Shown.Should().ContainSingle().Which.Should().Be(
            ("Carbon", $"Carbon could not start: OpenGL 3.3 is needed. The log is at {Path.Combine("/home/player/logs", LogFile.FileName)}."));
        error.ToString().Should().Contain("[Fatal] System.InvalidOperationException: OpenGL 3.3 is needed.").And.Contain(nameof(Thrown));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Report_WordsMissingOrUnreadable_ShowsTheReasonAndTheLog(bool unreadable)
    {
        ILocalizer words = new KeyLocalizer();
        if (unreadable)
        {
            words = Substitute.For<ILocalizer>();
            _ = words.TryGet(default!, out _).ReturnsForAnyArgs(static _ => throw new InvalidDataException("broken locale file"));
        }

        GameText.Current = words;
        RecordingBox box = new();
        using StringWriter error = new();

        _ = new StartFailure(new RunDiagnostics(new LogRing(), "logs"), box, error).Report(Thrown("No window."));

        box.Shown.Should().ContainSingle().Which.Should().Be(
            ("Carbon", string.Join(Environment.NewLine, "No window", Path.Combine("logs", LogFile.FileName))));
    }

    [Fact]
    public void Report_AFaultInTheRunningGame_IsLoggedWithoutABox()
    {
        RecordingBox box = new();
        using StringWriter error = new();
        RunDiagnostics diagnostics = new(new LogRing(), "logs") { HasDrawn = true };

        int code = new StartFailure(diagnostics, box, error).Report(Thrown("late"));

        code.Should().Be(StartFailure.ExitCode);
        box.Shown.Should().BeEmpty();
        error.ToString().Should().Contain("late").And.Contain(nameof(Thrown));
    }

    private static InvalidOperationException Thrown(string message)
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch (InvalidOperationException ex)
        {
            return ex;
        }
    }

    private sealed class RecordingBox : IFailureBox
    {
        public List<(string Title, string Text)> Shown { get; } = [];

        public void Show(string title, string text) => this.Shown.Add((title, text));
    }
}
