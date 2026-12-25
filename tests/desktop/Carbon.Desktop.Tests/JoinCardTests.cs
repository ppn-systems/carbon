// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// What each card of the join screen (ADR-075) puts on a headless frame: the panel, the boxes of its controls, the lines
/// of text with their places, and the order Tab walks them.
/// </summary>
[Collection("GameText")]
public sealed partial class JoinCardTests : JoinTestsStage
{
    private const int GlyphWidth = 8;
    private const string Glyphs = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u2022";

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly Texture2D _texture;
    private readonly BitmapFont _font;
    private readonly NineSliceUiSkin _skin;
    private readonly SpriteBatch _sprites;
    private readonly HeadlessGeometry _geometry = new();

    public JoinCardTests()
    {
        _texture = new Texture2D(_device.Gl, _device.StateCache, (uint)(Glyphs.Length * GlyphWidth), 16);
        BitmapFontAtlas atlas = new(_texture);
        for (int i = 0; i < Glyphs.Length; i++)
        {
            atlas.AddGlyph(new FontGlyph(Glyphs[i], new RectangleF(i * GlyphWidth, 0f, GlyphWidth, 16f), 0f, 0f, GlyphWidth));
        }

        _font = new BitmapFont("codes", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 8f));
        _skin = NineSliceUiSkin.Load(_device);
        _sprites = new SpriteBatch(_device);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sprites.Dispose();
            _skin.Dispose();
            _font.Dispose();
            _texture.Dispose();
            _geometry.Dispose();
            _device.Dispose();
        }

        base.Dispose(disposing);
    }

    [Theory]
    [InlineData("connecting", false)]
    [InlineData("connecting", true)]
    [InlineData("continuing", false)]
    [InlineData("continuing", true)]
    [InlineData("entering", false)]
    [InlineData("entering", true)]
    [InlineData("error", false)]
    [InlineData("error", true)]
    [InlineData("choose name", false)]
    [InlineData("choose name", true)]
    [InlineData("change name", false)]
    [InlineData("change name", true)]
    [InlineData("login", false)]
    [InlineData("login", true)]
    [InlineData("login notice", false)]
    [InlineData("login notice", true)]
    [InlineData("register", false)]
    [InlineData("register", true)]
    [InlineData("register notice", false)]
    [InlineData("register notice", true)]
    [InlineData("signing in", false)]
    [InlineData("signing in", true)]
    [InlineData("registering", false)]
    [InlineData("registering", true)]
    [InlineData("continuing as", false)]
    [InlineData("login refused", false)]
    [InlineData("login refused", true)]
    [InlineData("register refused", false)]
    [InlineData("register refused", true)]
    [InlineData("name refused", false)]
    [InlineData("name refused", true)]
    public void Join_Card_DrawsAndWalksAsBefore(string step, bool other) =>
        this.Card(this.Reach(step, other)).Should().Be(Expected(step, other).ReplaceLineEndings("\n"));

    private static string Expected(string step, bool other) => (step, other) switch
    {
        ("connecting", false) =>
            """
            Connecting [400,257,480,206] focus Password status -
            skins [550,405,180,38]
            shapes 
            texts 'login.server.custom'@570,329 'login.back'@600,414 'server_join.connecting'@552,365
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("connecting", true) =>
            """
            Connecting [400,257,480,206] focus Password status -
            skins [550,405,180,38]
            shapes 
            texts 'login.server.custom'@570,329 'login.back'@600,414 'server_join.connecting'@552,365
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("continuing", false) =>
            """
            Connecting [400,241,480,238] focus Password status login.status.continuing kestrel
            skins [550,389,180,38]
            shapes 
            texts 'login.server.custom'@570,313 'login.back'@600,398 'server_join.connecting'@552,349
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("continuing", true) =>
            """
            Connecting [400,241,480,238] focus Password status login.status.continuing kestrel
            skins [550,389,180,38]
            shapes 
            texts 'login.server.custom'@570,313 'login.back'@600,398 'server_join.connecting'@552,349
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("entering", false) =>
            """
            EnteringWorld [400,257,480,206] focus Password status -
            skins [550,405,180,38]
            shapes 
            texts 'login.server.custom'@570,329 'login.back'@600,414 'server_join.entering_world'@536,365
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("entering", true) =>
            """
            EnteringWorld [400,257,480,206] focus Password status -
            skins [550,405,180,38]
            shapes 
            texts 'login.server.custom'@570,329 'login.back'@600,414 'server_join.entering_world'@536,365
            tab Password>Back>Back
            shift-tab Back>Back
            """,
        ("error", false) =>
            """
            Error [400,240,480,240] focus Submit status down
            skins [432,388,202,40] [646,388,202,40]
            shapes [427,383,212,50]
            texts 'login.server.custom'@570,312 'login.back'@707,398 'server_join.error.connection_failed'@500,348
              'server_join.retry'@465,398
            tab Submit>Back>Submit
            shift-tab Submit>Back>Submit
            """,
        ("error", true) =>
            """
            Error [400,240,480,240] focus Submit status down
            skins [432,388,202,40] [646,388,202,40]
            shapes [427,383,212,50]
            texts 'login.server.custom'@570,312 'login.back'@707,398 'server_join.error.connection_failed'@500,348
              'server_join.retry'@465,398
            tab Submit>Back>Submit
            shift-tab Submit>Back>Submit
            """,
        ("choose name", false) =>
            """
            ChangeName [400,204,480,312] focus Name status server_join.choose_name
            skins [432,354,416,38] [432,426,202,40] [646,426,202,40]
            shapes [427,349,426,48]
            texts 'login.server.custom'@570,276 'login.back'@707,436 'server_join.change_name_subtitle'@522,305
              'character.field.name'@432,331 'character.hint.name'@464,363 'server_join.continue_name'@433,436
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        ("choose name", true) =>
            """
            ChangeName [400,204,480,312] focus Name status server_join.choose_name
            skins [432,354,416,38] [432,426,202,40] [646,426,202,40]
            shapes [427,349,426,48]
            texts 'login.server.custom'@570,276 'login.back'@707,436 'server_join.change_name_subtitle'@522,305
              'character.field.name'@432,331 'character.hint.name'@464,363 'server_join.continue_name'@433,436
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        ("change name", false) =>
            """
            ChangeName [400,220,480,280] focus Name status -
            skins [432,370,416,38] [432,442,202,40] [646,442,202,40]
            shapes [427,365,426,48]
            texts 'login.server.custom'@570,292 'login.back'@707,452 'server_join.change_name_subtitle'@522,321
              'character.field.name'@432,347 'kestrel'@464,379 'server_join.continue_name'@433,452
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        ("change name", true) =>
            """
            ChangeName [400,220,480,280] focus Name status -
            skins [432,370,416,38] [432,442,202,40] [646,442,202,40]
            shapes [427,365,426,48]
            texts 'login.server.custom'@570,292 'login.back'@707,452 'server_join.change_name_subtitle'@522,321
              'character.field.name'@432,347 'kestrel'@464,379 'server_join.continue_name'@433,452
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        ("login", false) =>
            """
            Login [400,189,480,342] focus Password status -
            skins [432,289,302,34] [744,289,104,34] [432,355,416,38] [432,428,22,22] [432,473,202,40] [646,473,202,40]
            shapes [427,350,426,48] [435.8,433.1,14.3,11.9]
            texts 'login.server.custom'@570,261 'login.back'@493,483 'server_join.login_subtitle kestrel'@442,297
              'server_join.change_name'@704,296 'login.field.password'@432,332 'login.hint.password'@464,364
              'login.remember_me'@464,429 'login.remember_note'@464,450 'server_join.login_enter'@655,483
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login", true) =>
            """
            Login [400,162,480,396] focus Password status -
            skins [432,262,296,36] [738,262,110,36] [432,316,302,34] [744,316,104,34] [432,382,416,38] [432,455,22,22]
              [432,500,202,40] [646,500,202,40]
            shapes [432,307,416,1] [427,377,426,48] [435.8,460.1,14.3,11.9]
            texts 'login.server.custom'@570,234 'login.back'@493,510 'login.continue_as magpie'@484,270
              'server_join.clear_saved'@701,270 'server_join.login_subtitle kestrel'@442,324 'server_join.change_name'@704,323
              'login.field.password'@432,359 'login.hint.password'@464,391 'login.remember_me'@464,456 'login.remember_note'@464,477
              'server_join.login_enter'@655,510
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login notice", false) =>
            """
            Login [400,173,480,374] focus Password status file.notice
            skins [432,273,302,34] [744,273,104,34] [432,339,416,38] [432,412,22,22] [432,457,202,40] [646,457,202,40]
            shapes [427,334,426,48] [435.8,417.1,14.3,11.9]
            texts 'login.server.custom'@570,245 'login.back'@493,467 'server_join.login_subtitle kestrel'@442,281
              'server_join.change_name'@704,280 'login.field.password'@432,316 'login.hint.password'@464,348
              'login.remember_me'@464,413 'login.remember_note'@464,434 'server_join.login_enter'@655,467
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login notice", true) =>
            """
            Login [400,146,480,428] focus Password status file.notice
            skins [432,246,296,36] [738,246,110,36] [432,300,302,34] [744,300,104,34] [432,366,416,38] [432,439,22,22]
              [432,484,202,40] [646,484,202,40]
            shapes [432,291,416,1] [427,361,426,48] [435.8,444.1,14.3,11.9]
            texts 'login.server.custom'@570,218 'login.back'@493,494 'login.continue_as magpie'@484,254
              'server_join.clear_saved'@701,254 'server_join.login_subtitle kestrel'@442,308 'server_join.change_name'@704,307
              'login.field.password'@432,343 'login.hint.password'@464,375 'login.remember_me'@464,440 'login.remember_note'@464,461
              'server_join.login_enter'@655,494
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("register", false) =>
            """
            Register [400,145,480,430] focus Password status -
            skins [432,245,302,34] [744,245,104,34] [432,311,416,38] [432,399,416,38] [432,472,22,22] [432,517,202,40]
              [646,517,202,40]
            shapes [427,306,426,48] [822.4,410.2,19.1,15.5] [442,410.8,12,15.2] [435.8,477.1,14.3,11.9]
            texts 'login.server.custom'@570,217 'login.back'@493,527 'server_join.register_subtitle kes..'@442,253
              'server_join.change_name'@704,252 'login.field.password'@432,288 'login.hint.password'@464,320
              'login.field.confirm'@432,376 'login.remember_me'@464,473 'login.remember_note'@464,494
              'server_join.register_enter'@643,527
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register", true) =>
            """
            Register [400,118,480,484] focus Password status -
            skins [432,218,296,36] [738,218,110,36] [432,272,302,34] [744,272,104,34] [432,338,416,38] [432,426,416,38]
              [432,499,22,22] [432,544,202,40] [646,544,202,40]
            shapes [432,263,416,1] [427,333,426,48] [822.4,437.2,19.1,15.5] [442,437.8,12,15.2] [435.8,504.1,14.3,11.9]
            texts 'login.server.custom'@570,190 'login.back'@493,554 'login.continue_as magpie'@484,226
              'server_join.clear_saved'@701,226 'server_join.register_subtitle kes..'@442,280 'server_join.change_name'@704,279
              'login.field.password'@432,315 'login.hint.password'@464,347 'login.field.confirm'@432,403 'login.remember_me'@464,500
              'login.remember_note'@464,521 'server_join.register_enter'@643,554
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register notice", false) =>
            """
            Register [400,129,480,462] focus Password status file.notice
            skins [432,229,302,34] [744,229,104,34] [432,295,416,38] [432,383,416,38] [432,456,22,22] [432,501,202,40]
              [646,501,202,40]
            shapes [427,290,426,48] [822.4,394.2,19.1,15.5] [442,394.8,12,15.2] [435.8,461.1,14.3,11.9]
            texts 'login.server.custom'@570,201 'login.back'@493,511 'server_join.register_subtitle kes..'@442,237
              'server_join.change_name'@704,236 'login.field.password'@432,272 'login.hint.password'@464,304
              'login.field.confirm'@432,360 'login.remember_me'@464,457 'login.remember_note'@464,478
              'server_join.register_enter'@643,511
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register notice", true) =>
            """
            Register [400,102,480,516] focus Password status file.notice
            skins [432,202,296,36] [738,202,110,36] [432,256,302,34] [744,256,104,34] [432,322,416,38] [432,410,416,38]
              [432,483,22,22] [432,528,202,40] [646,528,202,40]
            shapes [432,247,416,1] [427,317,426,48] [822.4,421.2,19.1,15.5] [442,421.8,12,15.2] [435.8,488.1,14.3,11.9]
            texts 'login.server.custom'@570,174 'login.back'@493,538 'login.continue_as magpie'@484,210
              'server_join.clear_saved'@701,210 'server_join.register_subtitle kes..'@442,264 'server_join.change_name'@704,263
              'login.field.password'@432,299 'login.hint.password'@464,331 'login.field.confirm'@432,387 'login.remember_me'@464,484
              'login.remember_note'@464,505 'server_join.register_enter'@643,538
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("signing in", false) =>
            """
            Login [400,173,480,374] focus Password status login.status.signing_in
            skins [432,273,302,34] [744,273,104,34] [432,339,416,38] [432,412,22,22] [432,457,202,40] [646,457,202,40]
            shapes [427,334,426,48] [435.8,417.1,14.3,11.9] [666.2,468.4,3.6,3.1] [661.3,470.5,3.6,3.1] [671.1,470.5,3.6,3.1]
              [659.2,475.4,3.6,3.1] [673.2,475.4,3.6,3.1] [661.3,480.4,3.6,3.1] [671.1,480.4,3.6,3.1] [666.2,482.4,3.6,3.1]
            texts 'login.server.custom'@570,245 'login.back'@493,467 'server_join.login_subtitle kestrel'@442,281
              'server_join.change_name'@704,280 'login.field.password'@432,316 '*********'@464,348 'login.remember_me'@464,413
              'login.remember_note'@464,434 'server_join.login_enter'@655,467
            tab Password>Password
            shift-tab Password>Password
            """,
        ("signing in", true) =>
            """
            Login [400,146,480,428] focus Password status login.status.signing_in
            skins [432,246,296,36] [738,246,110,36] [432,300,302,34] [744,300,104,34] [432,366,416,38] [432,439,22,22]
              [432,484,202,40] [646,484,202,40]
            shapes [432,291,416,1] [427,361,426,48] [435.8,444.1,14.3,11.9] [666.2,495.4,3.6,3.1] [661.3,497.5,3.6,3.1]
              [671.1,497.5,3.6,3.1] [659.2,502.4,3.6,3.1] [673.2,502.4,3.6,3.1] [661.3,507.4,3.6,3.1] [671.1,507.4,3.6,3.1]
              [666.2,509.4,3.6,3.1]
            texts 'login.server.custom'@570,218 'login.back'@493,494 'login.continue_as magpie'@484,254
              'server_join.clear_saved'@701,254 'server_join.login_subtitle kestrel'@442,308 'server_join.change_name'@704,307
              'login.field.password'@432,343 '*********'@464,375 'login.remember_me'@464,440 'login.remember_note'@464,461
              'server_join.login_enter'@655,494
            tab Password>Password
            shift-tab Password>Password
            """,
        ("registering", false) =>
            """
            Register [400,129,480,462] focus Password status login.status.registering
            skins [432,229,302,34] [744,229,104,34] [432,295,416,38] [432,383,416,38] [432,456,22,22] [432,501,202,40]
              [646,501,202,40]
            shapes [427,290,426,48] [700,343,34,5] [738,343,34,5] [776,343,34,5] [814,343,34,5] [822.4,394.2,19.1,15.5]
              [442,394.8,12,15.2] [793,396.2,14,11.6] [435.8,461.1,14.3,11.9] [666.2,512.4,3.6,3.1] [661.3,514.5,3.6,3.1]
              [671.1,514.5,3.6,3.1] [659.2,519.4,3.6,3.1] [673.2,519.4,3.6,3.1] [661.3,524.4,3.6,3.1] [671.1,524.4,3.6,3.1]
              [666.2,526.4,3.6,3.1]
            texts 'login.server.custom'@570,201 'login.back'@493,511 'server_join.register_subtitle kes..'@442,237
              'server_join.change_name'@704,236 'login.field.password'@432,272 '*********'@464,304 'login.strength.label
              login.strength.fair'@432,337 'login.field.confirm'@432,360 '*********'@464,392 'login.passwords_match'@432,425
              'login.remember_me'@464,457 'login.remember_note'@464,478 'server_join.register_enter'@643,511
            tab Password>Password
            shift-tab Password>Password
            """,
        ("registering", true) =>
            """
            Register [400,102,480,516] focus Password status login.status.registering
            skins [432,202,296,36] [738,202,110,36] [432,256,302,34] [744,256,104,34] [432,322,416,38] [432,410,416,38]
              [432,483,22,22] [432,528,202,40] [646,528,202,40]
            shapes [432,247,416,1] [427,317,426,48] [700,370,34,5] [738,370,34,5] [776,370,34,5] [814,370,34,5]
              [822.4,421.2,19.1,15.5] [442,421.8,12,15.2] [793,423.2,14,11.6] [435.8,488.1,14.3,11.9] [666.2,539.4,3.6,3.1]
              [661.3,541.5,3.6,3.1] [671.1,541.5,3.6,3.1] [659.2,546.4,3.6,3.1] [673.2,546.4,3.6,3.1] [661.3,551.4,3.6,3.1]
              [671.1,551.4,3.6,3.1] [666.2,553.4,3.6,3.1]
            texts 'login.server.custom'@570,174 'login.back'@493,538 'login.continue_as magpie'@484,210
              'server_join.clear_saved'@701,210 'server_join.register_subtitle kes..'@442,264 'server_join.change_name'@704,263
              'login.field.password'@432,299 '*********'@464,331 'login.strength.label login.strength.fair'@432,364
              'login.field.confirm'@432,387 '*********'@464,419 'login.passwords_match'@432,452 'login.remember_me'@464,484
              'login.remember_note'@464,505 'server_join.register_enter'@643,538
            tab Password>Password
            shift-tab Password>Password
            """,
        ("continuing as", false) =>
            """
            Login [400,173,480,374] focus Continue status login.status.continuing magpie
            skins [432,273,302,34] [744,273,104,34] [432,339,416,38] [432,412,22,22] [432,457,202,40] [646,457,202,40]
            shapes [822.4,350.2,19.1,15.5] [442,350.8,12,15.2] [435.8,417.1,14.3,11.9]
            texts 'login.server.custom'@570,245 'login.back'@493,467 'server_join.login_subtitle magpie'@442,281
              'server_join.change_name'@704,280 'login.field.password'@432,316 'login.hint.password'@464,348
              'login.remember_me'@464,413 'login.remember_note'@464,434 'server_join.login_enter'@655,467
            tab Continue>Continue
            shift-tab Continue>Continue
            """,
        ("login refused", false) =>
            """
            Login [400,173,480,374] focus Password status auth.credentials_required
            skins [432,273,302,34] [744,273,104,34] [432,339,416,38] [432,412,22,22] [432,457,202,40] [646,457,202,40]
            shapes [427,334,426,48] [432,383.2,12,11.7] [435.8,417.1,14.3,11.9]
            texts 'login.server.custom'@570,245 'login.back'@493,467 'server_join.login_subtitle kestrel'@442,281
              'server_join.change_name'@704,280 'login.field.password'@432,316 'login.hint.password'@464,348
              'login.error.password_required'@450,381 'login.remember_me'@464,413 'login.remember_note'@464,434
              'server_join.login_enter'@655,467
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login refused", true) =>
            """
            Login [400,146,480,428] focus Password status auth.credentials_required
            skins [432,246,296,36] [738,246,110,36] [432,300,302,34] [744,300,104,34] [432,366,416,38] [432,439,22,22]
              [432,484,202,40] [646,484,202,40]
            shapes [432,291,416,1] [427,361,426,48] [432,410.2,12,11.7] [435.8,444.1,14.3,11.9]
            texts 'login.server.custom'@570,218 'login.back'@493,494 'login.continue_as magpie'@484,254
              'server_join.clear_saved'@701,254 'server_join.login_subtitle kestrel'@442,308 'server_join.change_name'@704,307
              'login.field.password'@432,343 'login.hint.password'@464,375 'login.error.password_required'@450,408
              'login.remember_me'@464,440 'login.remember_note'@464,461 'server_join.login_enter'@655,494
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("register refused", false) =>
            """
            Register [400,129,480,462] focus Password status login.error.password_length
            skins [432,229,302,34] [744,229,104,34] [432,295,416,38] [432,383,416,38] [432,456,22,22] [432,501,202,40]
              [646,501,202,40]
            shapes [427,290,426,48] [432,339.2,12,11.7] [822.4,394.2,19.1,15.5] [442,394.8,12,15.2] [435.8,461.1,14.3,11.9]
            texts 'login.server.custom'@570,201 'login.back'@493,511 'server_join.register_subtitle kes..'@442,237
              'server_join.change_name'@704,236 'login.field.password'@432,272 'login.hint.password'@464,304
              'login.error.password_length'@450,337 'login.field.confirm'@432,360 'login.remember_me'@464,457
              'login.remember_note'@464,478 'server_join.register_enter'@643,511
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register refused", true) =>
            """
            Register [400,102,480,516] focus Password status login.error.password_length
            skins [432,202,296,36] [738,202,110,36] [432,256,302,34] [744,256,104,34] [432,322,416,38] [432,410,416,38]
              [432,483,22,22] [432,528,202,40] [646,528,202,40]
            shapes [432,247,416,1] [427,317,426,48] [432,366.2,12,11.7] [822.4,421.2,19.1,15.5] [442,421.8,12,15.2]
              [435.8,488.1,14.3,11.9]
            texts 'login.server.custom'@570,174 'login.back'@493,538 'login.continue_as magpie'@484,210
              'server_join.clear_saved'@701,210 'server_join.register_subtitle kes..'@442,264 'server_join.change_name'@704,263
              'login.field.password'@432,299 'login.hint.password'@464,331 'login.error.password_length'@450,364
              'login.field.confirm'@432,387 'login.remember_me'@464,484 'login.remember_note'@464,505
              'server_join.register_enter'@643,538
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("name refused", false) =>
            """
            ChangeName [400,204,480,312] focus Name status character.name.length
            skins [432,354,416,38] [432,426,202,40] [646,426,202,40]
            shapes [427,349,426,48] [432,398.2,12,11.7]
            texts 'login.server.custom'@570,276 'login.back'@707,436 'server_join.change_name_subtitle'@522,305
              'character.field.name'@432,331 'a'@464,363 'character.name.length'@450,396 'server_join.continue_name'@433,436
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        ("name refused", true) =>
            """
            ChangeName [400,204,480,312] focus Name status character.name.length
            skins [432,354,416,38] [432,426,202,40] [646,426,202,40]
            shapes [427,349,426,48] [432,398.2,12,11.7]
            texts 'login.server.custom'@570,276 'login.back'@707,436 'server_join.change_name_subtitle'@522,305
              'character.field.name'@432,331 'a'@464,363 'character.name.length'@450,396 'server_join.continue_name'@433,436
            tab Name>Submit>Back>Name
            shift-tab Name>Back>Submit>Name
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, null),
    };

    // The scene stops in the step named, with the card it draws there.
    private ServerJoinScene Reach(string step, bool other)
    {
        if (other)
        {
            _ = this.Remember("magpie");
        }

        ServerJoinScene scene;
        switch (step)
        {
            case "connecting":
                this.Session.CheckProfileStatusAsync(Host, Port, "kestrel", Arg.Any<CancellationToken>())
                    .Returns(new TaskCompletionSource<ProfileStatusOutcome>().Task);
                scene = this.Enter();
                break;
            case "continuing":
                _ = this.Remember("kestrel");
                this.Session.LoginWithTokenAsync(Host, Port, Arg.Any<Nalix.Abstractions.Primitives.Bytes32>(), Arg.Any<CancellationToken>())
                    .Returns(new TaskCompletionSource<AuthenticationOutcome>().Task);
                scene = this.Enter();
                break;
            case "entering":
                _ = this.Remember("kestrel");
                this.Session.LoginWithTokenAsync(Host, Port, Arg.Any<Nalix.Abstractions.Primitives.Bytes32>(), Arg.Any<CancellationToken>())
                    .Returns(Answer(AuthenticationStatus.SignedIn));
                this.Session.ListCharactersAsync(Arg.Any<CancellationToken>())
                    .Returns(new TaskCompletionSource<IReadOnlyList<CharacterRosterEntry>>().Task);
                scene = this.Enter();
                break;
            case "error":
                this.Probe("kestrel", ProfileAvailability.Locked, "down", reachable: false);
                scene = this.Enter();
                break;
            case "choose name":
                this.SaveName(HeroProfile.DefaultName);
                scene = this.Enter();
                break;
            case "change name":
                this.Probe("kestrel", ProfileAvailability.Registered);
                scene = this.Enter();
                this.Settle(scene);
                this.TabTo(scene, ServerJoinFocus.ChangeName);
                this.Press(scene, Key.Enter);
                break;
            case "login":
            case "login notice":
                this.Probe("kestrel", ProfileAvailability.Registered);
                if (step.EndsWith("notice", StringComparison.Ordinal))
                {
                    this.Flow.Notice.Tell("file.notice");
                }

                scene = this.Enter();
                break;
            case "register":
            case "register notice":
                this.Probe("kestrel", ProfileAvailability.Available);
                if (step.EndsWith("notice", StringComparison.Ordinal))
                {
                    this.Flow.Notice.Tell("file.notice");
                }

                scene = this.Enter();
                break;
            case "signing in":
            case "registering":
                bool registers = step == "registering";
                this.Probe("kestrel", registers ? ProfileAvailability.Available : ProfileAvailability.Registered);
                TaskCompletionSource<AuthenticationOutcome> silent = new();
                this.Session.LoginAsync(Host, Port, "kestrel", "secret123", Arg.Any<CancellationToken>()).Returns(silent.Task);
                this.Session.RegisterAsync(Host, Port, "kestrel", "secret123", Arg.Any<CancellationToken>()).Returns(silent.Task);
                scene = this.Enter();
                this.Settle(scene);
                Type(scene, "secret123");
                this.Click(scene, scene.PrimaryButtonBounds);
                break;
            case "continuing as":
                Nalix.Abstractions.Primitives.Bytes32 magpie = this.Remember("magpie");
                this.Probe("kestrel", ProfileAvailability.Registered);
                this.Session.LoginWithTokenAsync(Host, Port, magpie, Arg.Any<CancellationToken>())
                    .Returns(new TaskCompletionSource<AuthenticationOutcome>().Task);
                scene = this.Enter();
                this.Settle(scene);
                this.TabTo(scene, ServerJoinFocus.Continue);
                this.Press(scene, Key.Enter);
                break;
            case "login refused":
            case "register refused":
                this.Probe("kestrel", step == "login refused" ? ProfileAvailability.Registered : ProfileAvailability.Available);
                scene = this.Enter();
                this.Settle(scene);
                this.Click(scene, scene.PrimaryButtonBounds);
                break;
            case "name refused":
                this.SaveName(HeroProfile.DefaultName);
                scene = this.Enter();
                this.Settle(scene);
                scene.NameField.Text = "a";
                this.Click(scene, scene.PrimaryButtonBounds);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(step), step, null);
        }

        this.Settle(scene);
        return scene;
    }

    private string Card(ServerJoinScene scene)
    {
        StringBuilder card = new();
        _ = card.Append(scene.Mode).Append(' ').Append(Rect(scene.PanelBounds)).Append(" focus ").Append(scene.Focus)
            .Append(" status ").Append(scene.CurrentStatusMessage.Length == 0 ? "-" : scene.CurrentStatusMessage).Append('\n');
        _ = card.Append("skins ").Append(this.Skins(scene)).Append('\n');
        _ = card.Append("shapes ").Append(this.Shapes(scene)).Append('\n');
        _ = card.Append("texts ").Append(this.Texts(scene)).Append('\n');
        _ = card.Append("tab ").Append(this.Ring(scene, reverse: false)).Append('\n');
        _ = card.Append("shift-tab ").Append(this.Ring(scene, reverse: true));
        return Wrapped(card.ToString());
    }

    // Long lines of a record are broken between their items, so the expected text reads in the source.
    private static string Wrapped(string record)
    {
        StringBuilder wrapped = new();
        foreach (string line in record.Split('\n'))
        {
            int width = 0;
            foreach (string item in line.Split(' '))
            {
                if (width > 0 && width + item.Length >= 120)
                {
                    _ = wrapped.Append('\n').Append("  ");
                    width = 2;
                }
                else if (width > 0)
                {
                    _ = wrapped.Append(' ');
                    width++;
                }

                _ = wrapped.Append(item);
                width += item.Length;
            }

            _ = wrapped.Append('\n');
        }

        return wrapped.ToString().TrimEnd('\n');
    }

    private static void Draw(ServerJoinScene scene, string method, params object[] arguments) =>
        typeof(ServerJoinScene).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(scene, arguments);

    private string Skins(ServerJoinScene scene)
    {
        _sprites.Begin();
        Draw(scene, "DrawSkins", _sprites, _skin);
        string boxes = Boxes(BatchContents.SpriteBounds(_sprites));
        _sprites.End();
        return boxes;
    }

    private string Shapes(ServerJoinScene scene)
    {
        _geometry.Clear();
        Draw(scene, "DrawGeometry", _geometry.Batch, _font);
        List<RectangleF> triangles = [];
        ReadOnlySpan<ushort> indices = _geometry.Indices;
        for (int i = 0; i + 2 < indices.Length; i += 3)
        {
            System.Numerics.Vector2 a = _geometry.Vertices[indices[i]].Position;
            System.Numerics.Vector2 b = _geometry.Vertices[indices[i + 1]].Position;
            System.Numerics.Vector2 c = _geometry.Vertices[indices[i + 2]].Position;
            System.Numerics.Vector2 low = System.Numerics.Vector2.Min(a, System.Numerics.Vector2.Min(b, c));
            System.Numerics.Vector2 high = System.Numerics.Vector2.Max(a, System.Numerics.Vector2.Max(b, c));
            triangles.Add(new RectangleF(low.X, low.Y, high.X - low.X, high.Y - low.Y));
        }

        return Boxes(triangles);
    }

    // The glyphs of one line stand next to each other in the same colour; the outline under them is left out.
    private string Texts(ServerJoinScene scene)
    {
        _sprites.Begin();
        Draw(scene, "DrawTexts", _sprites, _font);
        List<string> lines = [];
        StringBuilder line = new();
        float startX = 0f;
        float startY = 0f;
        float end = 0f;
        uint color = 0;
        foreach ((RectangleF bounds, uint tint, System.Numerics.Vector2 uv, _) in BatchContents.Sprites(_sprites))
        {
            if (tint == UiPalette.TextOutline.PackedValue)
            {
                continue;
            }

            char glyph = Glyphs[(int)MathF.Round(uv.X * Glyphs.Length)];
            if (line.Length > 0 && (tint != color || MathF.Abs(bounds.Y - startY) > 0.5f || bounds.X - end > 10f || bounds.X < end - 1f))
            {
                lines.Add($"'{line}'@{Number(startX)},{Number(startY)}");
                _ = line.Clear();
            }

            if (line.Length == 0)
            {
                (startX, startY, color) = (bounds.X, bounds.Y, tint);
            }
            else if (bounds.X - end > 4f)
            {
                _ = line.Append(' ');
            }

            _ = line.Append(glyph);
            end = bounds.Right;
        }

        if (line.Length > 0)
        {
            lines.Add($"'{line}'@{Number(startX)},{Number(startY)}");
        }

        _sprites.End();
        return string.Join(' ', lines);
    }

    // Tab until a stop comes round again.
    private string Ring(ServerJoinScene scene, bool reverse)
    {
        List<ServerJoinFocus> stops = [scene.Focus];
        for (int i = 0; i < 14; i++)
        {
            this.Press(scene, Key.Tab, reverse);
            if (stops.Contains(scene.Focus))
            {
                stops.Add(scene.Focus);
                break;
            }

            stops.Add(scene.Focus);
        }

        return string.Join('>', stops);
    }

    // Rectangles that touch are one box: the nine slices of a control, or the strokes of a mark.
    private static string Boxes(IEnumerable<RectangleF> rects)
    {
        List<RectangleF> boxes = [];
        foreach (RectangleF rect in rects)
        {
            RectangleF grown = rect;
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                RectangleF other = boxes[i];
                if (grown.X <= other.Right + 0.5f && other.X <= grown.Right + 0.5f && grown.Y <= other.Bottom + 0.5f && other.Y <= grown.Bottom + 0.5f)
                {
                    float x = MathF.Min(grown.X, other.X);
                    float y = MathF.Min(grown.Y, other.Y);
                    grown = new RectangleF(x, y, MathF.Max(grown.Right, other.Right) - x, MathF.Max(grown.Bottom, other.Bottom) - y);
                    boxes.RemoveAt(i);
                    i = boxes.Count;
                }
            }

            boxes.Add(grown);
        }

        return string.Join(' ', boxes.OrderBy(b => b.Y).ThenBy(b => b.X).Select(Rect));
    }

    private static string Rect(RectangleF r) => $"[{Number(r.X)},{Number(r.Y)},{Number(r.Width)},{Number(r.Height)}]";

    private static string Number(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);
}
