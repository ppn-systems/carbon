// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Scenes.Joining;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// The line under a checkbox fits its place in each language with the shipped fonts, and the world form and the sign-in
/// card cut a text that does not without making a string each frame.
/// </summary>
[Collection("GameText")]
public sealed class MenuCheckboxNoteTests : IDisposable
{
    private const string TooLong =
        "Only the sign-in code is kept and never the password, which is a long way of saying what one line cannot hold at all.";

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly SpriteBatch _sprites;

    public MenuCheckboxNoteTests() => _sprites = new SpriteBatch(_device);

    public void Dispose()
    {
        _sprites.Dispose();
        _device.Dispose();
        _ = GameText.Initialize("en");
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryNote_FitsItsRow(string language)
    {
        _ = GameText.Initialize(language);
        using BitmapFont font = Font();
        using MenuRecordStage stage = new(1280, 720, 1, 0);

        AssertFits(font, WorldForm(stage).Form.Controls.Cheats);
        AssertFits(font, SignIn(stage).Cards().SignIn.RememberBox);
    }

    [Fact]
    public void WorldForm_WithATextTooLong_DrawsWithoutAllocating()
    {
        _ = GameText.Initialize("en");
        using BitmapFont font = Font();
        using MenuRecordStage stage = new(1280, 720, 1, 0);
        SingleplayerWorldScene worlds = WorldForm(stage);
        worlds.Form.Controls.Cheats.Note = TooLong;
        worlds.Form.Controls.Mode.Text = TooLong;

        this.AssertDrawsWithoutAllocating(() => worlds.Form.DrawTexts(_sprites, font, default));
    }

    [Fact]
    public void SignInCard_WithATextTooLong_DrawsWithoutAllocating()
    {
        _ = GameText.Initialize("en");
        using BitmapFont font = Font();
        using MenuRecordStage stage = new(1280, 720, 1, 0);
        SignInJoinCard card = SignIn(stage).Cards().SignIn;
        card.RememberBox.Note = TooLong;

        this.AssertDrawsWithoutAllocating(() => card.DrawTexts(_sprites, font));
    }

    private static BitmapFont Font() =>
        TestFonts.Bake(new GameFontFiles(GameFontFiles.TryFindDirectory()!).Faces(GameText.Current.Locales[0]), 1f);

    private static void AssertFits(BitmapFont font, MenuCheckbox box)
    {
        // The note starts after the box (22) and its gap (10).
        float room = box.Bounds.Width - 32f;
        room.Should().BeGreaterThan(0f, "the box is placed");
        font.MeasureString(box.Note, TextLayoutOptions.Default, 1f).Width.Should().BeLessThanOrEqualTo(room, "'{0}' is cut otherwise", box.Note);
    }

    private static SingleplayerWorldScene WorldForm(MenuRecordStage stage)
    {
        SingleplayerWorldScene worlds = (SingleplayerWorldScene)stage.Open("worlds");
        stage.Send(worlds, "click:640,424"); // Create, in the empty box
        worlds.IsCreateMode.Should().BeTrue();
        return worlds;
    }

    private static ServerJoinScene SignIn(MenuRecordStage stage)
    {
        stage.Flow.Files.Heroes.Profile.Name = "kestrel";
        stage.Session.CheckProfileStatusAsync(default!, default, default!, default)
            .ReturnsForAnyArgs(Task.FromResult(new ProfileStatusOutcome(true, ProfileAvailability.Registered, string.Empty)));
        ServerJoinScene join = (ServerJoinScene)stage.Screen("join");
        for (int i = 0; i < 200 && join.Cards().SignIn.RememberBox.Bounds.Width <= 0f; i++)
        {
            stage.Frame(join);
        }

        join.Cards().SignIn.RememberBox.Bounds.Width.Should().BeGreaterThan(0f, "the sign-in card is open");
        return join;
    }

    private void AssertDrawsWithoutAllocating(Action draw)
    {
        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ =>
        {
            _sprites.Begin();
            draw();
            _sprites.End();
        });

        window.Bytes.Should().Be(0, $"every frame draws it ({window})");
    }
}

/// <summary>The cards of a joining screen, which only it holds.</summary>
internal static class JoinSceneCards
{
    public static JoinCards Cards(this ServerJoinScene scene) =>
        (JoinCards)typeof(ServerJoinScene).GetField("_cards", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(scene)!;
}
