// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Gameplay.Input;
using Carbon.App.Hud.Activities.Quests;
using Carbon.App.Hud.Activities.Quests.Story;
using Carbon.App.Hud.Common.Frames;
using Carbon.App.Hud.Windows.Stations;
using Carbon.App.Input;
using Carbon.App.Networking.Player.Activities;
using Carbon.Contracts.Common;
using Carbon.Graphics.Batching.Common;
using Carbon.Progression.Quests;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The story of the quest book (ADR-223): the parts and variants of a letter, its scenes and its question, and that a
/// hand-in is sent only when both are done. The words are the test's own.
/// </summary>
[Collection("GameText")]
public sealed class QuestStoryTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly QuestCatalog s_chain = QuestCatalog.LoadFromJson(
        """
        {"version":1,"quests":[
          {"id":"a","chapter":1,"kind":"Gather","target":"wood_log","count":1,"speaker":"elder","recommendedLevel":2,"gold":1,"xp":1,
           "scene":"s","choice":"first_ember"},
          {"id":"b","chapter":1,"kind":"Gather","target":"wood_log","count":1,"speaker":"innkeeper","recommendedLevel":2,"gold":1,"xp":1}
        ]}
        """);

    private static readonly Dictionary<string, string> s_words = new(StringComparer.Ordinal)
    {
        ["quest.a.title"] = "A",
        ["quest.a.text"] = "offered",
        ["quest.a.waiting"] = "waiting",
        ["quest.a.done"] = "done",
        ["quest.a.hint"] = "press {key}",
        ["quest.b.title"] = "B",
        ["quest.b.text"] = "plain",
        ["quest.b.text.first_ember_1"] = "kept",
        ["quest.b.text.first_ember_2"] = "left",
        ["quest.b.text.confession_2"] = "told",
        ["scene.s.1.text"] = "one",
        ["scene.s.1.speaker"] = "elder",
        ["scene.s.2.text"] = "two",
        ["scene.s.2.speaker"] = "innkeeper",
        ["scene.awakening.1.text"] = "wake",
        ["scene.ending.1.text"] = "end",
        ["scene.ending.2.text.first_ember_1"] = "you kept it",
        ["scene.ending.2.text.first_ember_2"] = "you left it",
        ["scene.ending.3.text"] = "goodbye",
        ["scene.v.1.text"] = "always",
        ["scene.v.2.text.first_ember_1"] = "only one",
        ["scene.v.2.text.first_ember_2"] = "only two",
        ["quest.choice.first_ember.ask"] = "which",
        ["quest.choice.first_ember.1"] = "first",
        ["quest.choice.first_ember.1.leads"] = "up",
        ["quest.choice.first_ember.2"] = "second",
        ["quest.choice.first_ember.2.leads"] = "down",
    };

    private readonly ILocalizer _previous = GameText.Current;
    private readonly WindowRecordStage _stage;
    private readonly WindowKeyboard _keyboard = new();
    private readonly List<byte> _sent = [];
    private QuestView _view = new(true, 0, false, 0L, false);
    private float _time = 1f;

    public QuestStoryTests()
    {
        GameText.Current = new Localizer(
            LocaleCatalog.FromTables(
                new LocaleManifest { Locales = [new LocaleInfo { Code = LocaleCatalog.FallbackLocale, NativeName = "English" }] },
                new Dictionary<string, IReadOnlyDictionary<string, string>> { [LocaleCatalog.FallbackLocale] = s_words }),
            static _ => { });
        _stage = new WindowRecordStage();
        this.FakeQuests();
        this.Open();
    }

    public void Dispose()
    {
        _stage.Dispose();
        GameText.Current = _previous;
    }

    private QuestWindow Window => _stage.Hud.QuestWindow;

    private static RectangleF Panel => QuestWindowLayout.Panel(Width, Height);

    [Fact]
    public void Keyboard_WalksFromOfferThroughSceneAndChoiceToTheStamp()
    {
        this.PassOpening();
        this.Choose(QuestWindowLayout.Primary(Panel));
        this.Goal(met: true);

        this.Choose(QuestWindowLayout.Primary(Panel));
        this.Window.Story.Step.Should().Be(QuestStoryStep.Scene);
        this.PressEnter();
        this.Window.Story.PageNumber.Should().Be(1, "Enter alone turns the page");
        this.PressEnter();
        this.Window.Story.Step.Should().Be(QuestStoryStep.Question);
        this.PressEnter();
        this.Window.Story.Picked.Should().Be(0, "Enter alone makes no choice");
        this.Choose(QuestWindowLayout.Option(Panel, 1));
        _sent.Should().BeEmpty("the pick is asked once more");
        this.Choose(QuestWindowLayout.Primary(Panel));

        _sent.Should().Equal(2);
        this.Stamped();
    }

    [Fact]
    public void Mouse_WalksFromOfferThroughSceneAndChoiceToTheStamp()
    {
        this.PassOpening();
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Goal(met: true);

        this.Press(QuestWindowLayout.Primary(Panel));
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Window.Story.Step.Should().Be(QuestStoryStep.Question);
        this.Press(QuestWindowLayout.Option(Panel, 0));
        this.Press(QuestWindowLayout.Skip(Panel));
        this.Window.Story.Picked.Should().Be(0, "not yet takes the pick back");
        this.Press(QuestWindowLayout.Option(Panel, 0));
        _sent.Should().BeEmpty();
        this.Press(QuestWindowLayout.Primary(Panel));

        _sent.Should().Equal(1);
        this.Stamped();
    }

    [Fact]
    public void ClosingAtTheQuestion_SendsNothing_AndTheSceneIsPlayedAgain()
    {
        this.ReachQuestion();
        this.Press(QuestWindowLayout.Option(Panel, 0));

        this.Press(QuestWindowLayout.Close(Panel));

        this.Window.IsOpen.Should().BeFalse();
        _sent.Should().BeEmpty();
        this.Open();
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Window.Story.Step.Should().Be(QuestStoryStep.Scene);
        this.Window.Story.PageNumber.Should().Be(0);
    }

    [Fact]
    public void RefusedHandIn_KeepsTheLetter()
    {
        this.ReachQuestion();
        this.Press(QuestWindowLayout.Option(Panel, 0));
        this.Press(QuestWindowLayout.Primary(Panel));

        // The server refuses: its status stays as it was.
        this.Draw();

        this.Window.Story.Running.Should().BeFalse();
        this.Window.HandIn.Shown.Should().BeNull();
        this.Window.Log.Chosen.Should().Be(0);
        QuestSession.RefusalKey(OpStatus.Invalid, "quest.error_refused").Should().Be("quest.error_refused");
        QuestSession.RefusalKey(OpStatus.Conflict, "quest.error_refused").Should().Be("quest.error_refused");
        QuestSession.RefusalKey(OpStatus.Invalid, refused: null).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovingOrBeingHit_EndsTheStory_AndSendsNothing(bool hit)
    {
        _ = _stage.World.Inner.LocalPlayerHealth.Returns(50f);
        this.ReachQuestion();

        if (hit)
        {
            _ = _stage.World.Inner.LocalPlayerHealth.Returns(40f);
        }
        else
        {
            _ = _stage.World.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2(40f, 0f));
        }

        this.Press(QuestWindowLayout.Option(Panel, 0));

        this.Window.Story.Running.Should().BeFalse();
        this.Window.IsOpen.Should().BeTrue();
        _sent.Should().BeEmpty();
    }

    [Fact]
    public void TheDropKey_PassesOverTheSceneToTheQuestion()
    {
        this.PassOpening();
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Goal(met: true);
        this.Press(QuestWindowLayout.Primary(Panel));

        this.Deliver(default(DesktopInputFrame) with { DropItemPressed = true });

        this.Window.Story.Step.Should().Be(QuestStoryStep.Question);
        _sent.Should().BeEmpty();
    }

    [Fact]
    public void Opening_ShowsOnceAVisit_AndAFinishedChainOpensQuietly()
    {
        this.Draw();
        this.Window.Story.Page.TextKey.Should().Be("scene.awakening.1.text");
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Open();
        this.Draw();
        this.Window.Story.Running.Should().BeFalse();

        _view = _view with { Completed = 2, Answers = new QuestAnswers(1, 0, 0, 0) };
        for (int visit = 0; visit < 2; visit++)
        {
            this.Open();
            this.Draw();
            this.Window.Story.Running.Should().BeFalse("the ending opens only after the last hand-in");
        }
    }

    [Fact]
    public void LastQuest_ReadsTheEndingAgain_AndSendsNothing()
    {
        _view = new QuestView(true, 2, false, 0L, false, new QuestAnswers(1, 0, 0, 0));
        this.Open();
        this.Draw();

        this.Choose(QuestWindowLayout.Replay(Panel));
        this.Window.Story.Page.TextKey.Should().Be("scene.ending.1.text");
        this.PressEnter();

        this.Window.Story.Running.Should().BeFalse();
        _sent.Should().BeEmpty();
    }

    [Fact]
    public void Ending_IsOneLetterOfTheRoadTaken()
    {
        QuestScenePage letter = QuestScenes.Read(QuestScenes.Ending, new QuestAnswers(2, 0, 0, 0)).Single();

        letter.TextKey.Should().Be("scene.ending.1.text");
        letter.More.Should().Be("scene.ending.2.text.first_ember_2 scene.ending.3.text");
    }

    [Fact]
    public void Letter_RunsDownToTheButton_AndAPageOfASceneStaysAboveItsNumber()
    {
        RectangleF panel = Panel;
        QuestScenePage page = new("scene.s.1.text", 1);
        QuestScenePage letter = page with { More = "scene.s.2.text" };

        QuestStoryView.SceneBody(in panel, in page).Should().Be(QuestWindowLayout.Body(in panel, speaker: true));
        QuestStoryView.SceneBody(in panel, in letter).Bottom
            .Should().BeGreaterThan(QuestWindowLayout.Goal(in panel).Y)
            .And.BeLessThan(QuestWindowLayout.Primary(in panel).Y);
    }

    [Fact]
    public void LastHandIn_OpensTheEndingOnceItsStampedLetterHasHadItsMoment()
    {
        this.HandInTheLast();
        this.Draw();
        this.Window.Story.Running.Should().BeFalse("the server has not counted it yet");

        this.Counted();
        this.Window.HandIn.Shown.Should().Be(1);
        this.Window.Story.Running.Should().BeFalse("the stamped letter has its moment first");
        this.PassTheMoment();

        this.Window.Story.Page.TextKey.Should().Be("scene.ending.1.text");
        this.Press(QuestWindowLayout.Primary(Panel));
        this.PassTheMoment();
        this.Window.Story.Running.Should().BeFalse("it is told once");

        this.Open();
        this.Draw();
        this.Window.Story.Running.Should().BeFalse("a second visit is quiet");
    }

    [Fact]
    public void AClickThatEndsTheLastMoment_OnlyEndsIt()
    {
        this.HandInTheLast();
        this.Counted();

        this.Press(QuestWindowLayout.Primary(Panel));

        this.Window.HandIn.Shown.Should().BeNull();
        this.Window.Story.Page.TextKey.Should().Be("scene.ending.1.text", "the click did not pass it over");
        _sent.Should().Equal(0);
    }

    [Fact]
    public void RefusedLastHandIn_TellsNoEnding()
    {
        this.HandInTheLast();

        this.PassTheMoment();

        this.Window.Story.Running.Should().BeFalse();
    }

    [Fact]
    public void FinishedQuest_ReadsItsSceneAgain_AndSendsNothing()
    {
        _view = new QuestView(true, 1, false, 0L, false, new QuestAnswers(1, 0, 0, 0));
        this.Open();
        this.Draw();
        this.Window.Log.Rows(QuestWindowLayout.List(Panel)).TryGetRect(1, out RectangleF first).Should().BeTrue();
        this.Press(first);
        this.Draw();

        this.Choose(QuestWindowLayout.Replay(Panel));
        this.Window.Story.Page.TextKey.Should().Be("scene.s.1.text");
        this.PressEnter();
        this.PressEnter();

        this.Window.Story.Running.Should().BeFalse();
        _sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 0, "quest.b.text")]
    [InlineData(1, 0, "quest.b.text.first_ember_1")]
    [InlineData(2, 0, "quest.b.text.first_ember_2")]
    [InlineData(1, 1, "quest.b.text.first_ember_1")]
    [InlineData(1, 2, "quest.b.text.confession_2")]
    public void Words_TakeTheFormOfTheLatestAnswerThatFits(byte ember, byte confession, string expected) =>
        QuestText.Pick("quest.b.text", new QuestAnswers(ember, confession, 0, 0)).Should().Be(expected);

    [Fact]
    public void Scene_APageMayExistOnlyInTheFormsOfOneChoice()
    {
        QuestScenes.Read("v", new QuestAnswers(2, 0, 0, 0)).Select(page => page.TextKey)
            .Should().Equal("scene.v.1.text", "scene.v.2.text.first_ember_2");
    }

    [Theory]
    [InlineData((int)QuestLetterPart.Text, true, "quest.a.text", true)]
    [InlineData((int)QuestLetterPart.Waiting, true, "quest.a.waiting", true)]
    [InlineData((int)QuestLetterPart.Done, true, "quest.a.done", false)]
    [InlineData((int)QuestLetterPart.Done, false, "quest.a.done", false)]
    public void Letter_ReadsThePartOfItsPlace(int part, bool current, string words, bool hint)
    {
        (string? read, string? hinted, _) = QuestLetter.Keys(s_chain[0], (QuestLetterPart)part, current, false, default);

        read.Should().Be(words);
        hinted.Should().Be(hint ? "quest.a.hint" : null);
    }

    [Fact]
    public void Letter_WithoutAPartShowsTheText_AndAFinishedOneTheAnswer()
    {
        QuestLetter.Keys(s_chain[1], QuestLetterPart.Waiting, true, false, default).Words.Should().Be("quest.b.text");
        QuestLetter.Keys(s_chain[0], QuestLetterPart.Done, false, false, new QuestAnswers(2, 0, 0, 0)).Answer
            .Should().Be("quest.choice.first_ember.2");
    }

    [Fact]
    public void LongWords_ScrollByThePointerTheWheelAndTheKeyboard()
    {
        s_words.TryGetValue("quest.a.text", out string? before);
        GameText.Current = new Localizer(
            LocaleCatalog.FromTables(
                new LocaleManifest { Locales = [new LocaleInfo { Code = LocaleCatalog.FallbackLocale, NativeName = "English" }] },
                new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    [LocaleCatalog.FallbackLocale] = new Dictionary<string, string>(s_words)
                    {
                        ["quest.a.text"] = string.Join(' ', Enumerable.Repeat("word", 900)),
                    },
                }),
            static _ => { });
        this.PassOpening();
        this.Draw();
        this.Window.Prose.Range.IsScrollable.Should().BeTrue();

        this.Choose(this.Window.BodyOf(Panel));
        int paged = this.Window.Prose.Range.First;
        WindowInput wheel = new(this.Window.BodyOf(Panel).Center, Width, Height);
        _ = this.Window.HandleWheel(in wheel, 1);

        paged.Should().BeGreaterThan(0);
        this.Window.Prose.Range.First.Should().Be(paged + 1);
        _view.Accepted.Should().BeFalse("the words are not a button of the quest");
        before.Should().Be("offered");
    }

    private void FakeQuests()
    {
        _ = _stage.World.Inner.Quests.Catalog.Returns(s_chain);
        _ = _stage.World.Inner.Quests.View.Returns(_ => _view);
        _ = _stage.World.Inner.Quests.TryAccept().Returns(_ =>
        {
            _view = _view with { Accepted = true };
            return true;
        });
        _ = _stage.World.Inner.Quests.TryTurnIn(default, default).ReturnsForAnyArgs(call =>
        {
            _sent.Add((byte)call[1]);
            return true;
        });
    }

    private void Open() => this.Window.Open(0UL);

    private void Goal(bool met)
    {
        _view = _view with { Progress = met ? 1L : 0L };
        this.Draw();
    }

    private void PassOpening()
    {
        this.Draw();
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Window.Story.Running.Should().BeFalse();
        this.Draw();
    }

    private void ReachQuestion()
    {
        this.PassOpening();
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Goal(met: true);
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Press(QuestWindowLayout.Primary(Panel));
        this.Window.Story.Step.Should().Be(QuestStoryStep.Question);
    }

    private void Stamped()
    {
        _view = _view with { Completed = 1, Accepted = false, Progress = 0L };
        this.Draw();
        this.Window.HandIn.Shown.Should().Be(0);
        this.Window.Log.Chosen.Should().Be(0);
    }

    private void HandInTheLast()
    {
        _view = new QuestView(true, 1, true, 1L, false, new QuestAnswers(1, 0, 0, 0));
        this.Open();
        this.Draw();
        this.Press(QuestWindowLayout.Primary(Panel));
        _sent.Should().Equal(0);
    }

    private void Counted()
    {
        _view = _view with { Completed = 2, Accepted = false, Progress = 0L };
        this.Draw();
    }

    // Longer than a stamped letter stays, and one frame more.
    private void PassTheMoment()
    {
        _time += 60f;
        this.Draw();
        this.Draw();
    }

    private void Draw() => _stage.Draw(this.Window, Width, Height, at: _time += 0.01f);

    private void Press(RectangleF rect)
    {
        WindowInput press = new(rect.Center, Width, Height, LeftPressed: true);
        _ = this.Window.HandlePointer(in press);
        this.Draw();
    }

    // Tabs to the control and presses Enter on it.
    private void Choose(RectangleF rect)
    {
        for (int i = 0; i < 40 && _stage.Hud.Input.FocusedRect != rect; i++)
        {
            this.Deliver(default(DesktopInputFrame) with { ChatTabPressed = true });
        }

        _stage.Hud.Input.FocusedRect.Should().Be(rect, "the control takes the keyboard's focus");
        this.PressEnter();
    }

    private void PressEnter()
    {
        for (int frame = 0; frame < 3; frame++)
        {
            this.Deliver(default(DesktopInputFrame) with { ConfirmPressed = frame == 0 });
        }
    }

    // What the world scene does with a frame while a window is open.
    private void Deliver(DesktopInputFrame input)
    {
        input = _keyboard.Apply(in input, _stage.World.Death, _stage.Hud, _stage.State, Width, Height);
        WindowInput window = WindowFrames.Of(in input, Width, Height);
        _ = _stage.Hud.Input.DeliverInput(in window);
        this.Draw();
    }
}
