// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Profiles;
using Carbon.App.Abstractions.Identity;
using Carbon.App.Ui.Menu.Forms;
using Carbon.App.Ui.Skin;
using Carbon.Contracts.Identity.Profiles;
using Carbon.App.Scenes;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Graphics.Windowing.Input;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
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
        _skin = NineSliceUiSkin.Load(_device, TestMachine.Resources);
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
            Login [400,184,480,352] focus Password status -
            skins [744,284,104,34] [432,350,416,38] [432,423,22,22] [432,478,202,40] [646,478,202,40]
            shapes [437.1,293.2,13.9,15.6] [432,322,416,1] [427,345,426,48] [435.8,428.1,14.3,11.9]
            texts 'login.server.custom'@570,256 'login.back'@493,488 'server_join.login_subtitle kestrel'@460,292
              'server_join.change_name'@704,291 'login.field.password'@432,327 'login.hint.password'@464,359
              'login.remember_me'@464,424 'login.remember_note'@464,445 'server_join.login_enter'@655,488
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login", true) =>
            """
            Login [400,157,480,406] focus Password status -
            skins [432,257,296,36] [738,257,110,36] [744,311,104,34] [432,377,416,38] [432,450,22,22] [432,505,202,40]
              [646,505,202,40]
            shapes [432,302,416,1] [437.1,320.2,13.9,15.6] [432,349,416,1] [427,372,426,48] [435.8,455.1,14.3,11.9]
            texts 'login.server.custom'@570,229 'login.back'@493,515 'login.continue_as magpie'@484,265
              'server_join.clear_saved'@701,265 'server_join.login_subtitle kestrel'@460,319 'server_join.change_name'@704,318
              'login.field.password'@432,354 'login.hint.password'@464,386 'login.remember_me'@464,451 'login.remember_note'@464,472
              'server_join.login_enter'@655,515
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login notice", false) =>
            """
            Login [400,168,480,384] focus Password status file.notice
            skins [744,268,104,34] [432,334,416,38] [432,407,22,22] [432,462,202,40] [646,462,202,40]
            shapes [437.1,277.2,13.9,15.6] [432,306,416,1] [427,329,426,48] [435.8,412.1,14.3,11.9]
            texts 'login.server.custom'@570,240 'login.back'@493,472 'server_join.login_subtitle kestrel'@460,276
              'server_join.change_name'@704,275 'login.field.password'@432,311 'login.hint.password'@464,343
              'login.remember_me'@464,408 'login.remember_note'@464,429 'server_join.login_enter'@655,472
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login notice", true) =>
            """
            Login [400,141,480,438] focus Password status file.notice
            skins [432,241,296,36] [738,241,110,36] [744,295,104,34] [432,361,416,38] [432,434,22,22] [432,489,202,40]
              [646,489,202,40]
            shapes [432,286,416,1] [437.1,304.2,13.9,15.6] [432,333,416,1] [427,356,426,48] [435.8,439.1,14.3,11.9]
            texts 'login.server.custom'@570,213 'login.back'@493,499 'login.continue_as magpie'@484,249
              'server_join.clear_saved'@701,249 'server_join.login_subtitle kestrel'@460,303 'server_join.change_name'@704,302
              'login.field.password'@432,338 'login.hint.password'@464,370 'login.remember_me'@464,435 'login.remember_note'@464,456
              'server_join.login_enter'@655,499
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("register", false) =>
            """
            Register [400,140,480,440] focus Password status -
            skins [744,240,104,34] [432,306,416,38] [432,394,416,38] [432,467,22,22] [432,522,202,40] [646,522,202,40]
            shapes [437.1,249.2,13.9,15.6] [432,278,416,1] [427,301,426,48] [822.4,405.2,19.1,15.5] [442,405.8,12,15.2]
              [435.8,472.1,14.3,11.9]
            texts 'login.server.custom'@570,212 'login.back'@493,532 'server_join.register_subtitle kes..'@460,248
              'server_join.change_name'@704,247 'login.field.password'@432,283 'login.hint.password'@464,315
              'login.field.confirm'@432,371 'login.remember_me'@464,468 'login.remember_note'@464,489
              'server_join.register_enter'@643,532
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register", true) =>
            """
            Register [400,113,480,494] focus Password status -
            skins [432,213,296,36] [738,213,110,36] [744,267,104,34] [432,333,416,38] [432,421,416,38] [432,494,22,22]
              [432,549,202,40] [646,549,202,40]
            shapes [432,258,416,1] [437.1,276.2,13.9,15.6] [432,305,416,1] [427,328,426,48] [822.4,432.2,19.1,15.5]
              [442,432.8,12,15.2] [435.8,499.1,14.3,11.9]
            texts 'login.server.custom'@570,185 'login.back'@493,559 'login.continue_as magpie'@484,221
              'server_join.clear_saved'@701,221 'server_join.register_subtitle kes..'@460,275 'server_join.change_name'@704,274
              'login.field.password'@432,310 'login.hint.password'@464,342 'login.field.confirm'@432,398 'login.remember_me'@464,495
              'login.remember_note'@464,516 'server_join.register_enter'@643,559
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register notice", false) =>
            """
            Register [400,124,480,472] focus Password status file.notice
            skins [744,224,104,34] [432,290,416,38] [432,378,416,38] [432,451,22,22] [432,506,202,40] [646,506,202,40]
            shapes [437.1,233.2,13.9,15.6] [432,262,416,1] [427,285,426,48] [822.4,389.2,19.1,15.5] [442,389.8,12,15.2]
              [435.8,456.1,14.3,11.9]
            texts 'login.server.custom'@570,196 'login.back'@493,516 'server_join.register_subtitle kes..'@460,232
              'server_join.change_name'@704,231 'login.field.password'@432,267 'login.hint.password'@464,299
              'login.field.confirm'@432,355 'login.remember_me'@464,452 'login.remember_note'@464,473
              'server_join.register_enter'@643,516
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register notice", true) =>
            """
            Register [400,97,480,526] focus Password status file.notice
            skins [432,197,296,36] [738,197,110,36] [744,251,104,34] [432,317,416,38] [432,405,416,38] [432,478,22,22]
              [432,533,202,40] [646,533,202,40]
            shapes [432,242,416,1] [437.1,260.2,13.9,15.6] [432,289,416,1] [427,312,426,48] [822.4,416.2,19.1,15.5]
              [442,416.8,12,15.2] [435.8,483.1,14.3,11.9]
            texts 'login.server.custom'@570,169 'login.back'@493,543 'login.continue_as magpie'@484,205
              'server_join.clear_saved'@701,205 'server_join.register_subtitle kes..'@460,259 'server_join.change_name'@704,258
              'login.field.password'@432,294 'login.hint.password'@464,326 'login.field.confirm'@432,382 'login.remember_me'@464,479
              'login.remember_note'@464,500 'server_join.register_enter'@643,543
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("signing in", false) =>
            """
            Login [400,168,480,384] focus Password status login.status.signing_in
            skins [744,268,104,34] [432,334,416,38] [432,407,22,22] [432,462,202,40] [646,462,202,40]
            shapes [437.1,277.2,13.9,15.6] [432,306,416,1] [427,329,426,48] [435.8,412.1,14.3,11.9] [666.2,473.4,3.6,3.1]
              [661.3,475.5,3.6,3.1] [671.1,475.5,3.6,3.1] [659.2,480.4,3.6,3.1] [673.2,480.4,3.6,3.1] [661.3,485.4,3.6,3.1]
              [671.1,485.4,3.6,3.1] [666.2,487.4,3.6,3.1]
            texts 'login.server.custom'@570,240 'login.back'@493,472 'server_join.login_subtitle kestrel'@460,276
              'server_join.change_name'@704,275 'login.field.password'@432,311 '*********'@464,343 'login.remember_me'@464,408
              'login.remember_note'@464,429 'server_join.login_enter'@655,472
            tab Password>Password
            shift-tab Password>Password
            """,
        ("signing in", true) =>
            """
            Login [400,141,480,438] focus Password status login.status.signing_in
            skins [432,241,296,36] [738,241,110,36] [744,295,104,34] [432,361,416,38] [432,434,22,22] [432,489,202,40]
              [646,489,202,40]
            shapes [432,286,416,1] [437.1,304.2,13.9,15.6] [432,333,416,1] [427,356,426,48] [435.8,439.1,14.3,11.9]
              [666.2,500.4,3.6,3.1] [661.3,502.5,3.6,3.1] [671.1,502.5,3.6,3.1] [659.2,507.4,3.6,3.1] [673.2,507.4,3.6,3.1]
              [661.3,512.4,3.6,3.1] [671.1,512.4,3.6,3.1] [666.2,514.4,3.6,3.1]
            texts 'login.server.custom'@570,213 'login.back'@493,499 'login.continue_as magpie'@484,249
              'server_join.clear_saved'@701,249 'server_join.login_subtitle kestrel'@460,303 'server_join.change_name'@704,302
              'login.field.password'@432,338 '*********'@464,370 'login.remember_me'@464,435 'login.remember_note'@464,456
              'server_join.login_enter'@655,499
            tab Password>Password
            shift-tab Password>Password
            """,
        ("registering", false) =>
            """
            Register [400,124,480,472] focus Password status login.status.registering
            skins [744,224,104,34] [432,290,416,38] [432,378,416,38] [432,451,22,22] [432,506,202,40] [646,506,202,40]
            shapes [437.1,233.2,13.9,15.6] [432,262,416,1] [427,285,426,48] [700,338,34,5] [738,338,34,5] [776,338,34,5]
              [814,338,34,5] [822.4,389.2,19.1,15.5] [442,389.8,12,15.2] [793,391.2,14,11.6] [435.8,456.1,14.3,11.9]
              [666.2,517.4,3.6,3.1] [661.3,519.5,3.6,3.1] [671.1,519.5,3.6,3.1] [659.2,524.4,3.6,3.1] [673.2,524.4,3.6,3.1]
              [661.3,529.4,3.6,3.1] [671.1,529.4,3.6,3.1] [666.2,531.4,3.6,3.1]
            texts 'login.server.custom'@570,196 'login.back'@493,516 'server_join.register_subtitle kes..'@460,232
              'server_join.change_name'@704,231 'login.field.password'@432,267 '*********'@464,299 'login.strength.label
              login.strength.fair'@432,332 'login.field.confirm'@432,355 '*********'@464,387 'login.passwords_match'@432,420
              'login.remember_me'@464,452 'login.remember_note'@464,473 'server_join.register_enter'@643,516
            tab Password>Password
            shift-tab Password>Password
            """,
        ("registering", true) =>
            """
            Register [400,97,480,526] focus Password status login.status.registering
            skins [432,197,296,36] [738,197,110,36] [744,251,104,34] [432,317,416,38] [432,405,416,38] [432,478,22,22]
              [432,533,202,40] [646,533,202,40]
            shapes [432,242,416,1] [437.1,260.2,13.9,15.6] [432,289,416,1] [427,312,426,48] [700,365,34,5] [738,365,34,5]
              [776,365,34,5] [814,365,34,5] [822.4,416.2,19.1,15.5] [442,416.8,12,15.2] [793,418.2,14,11.6] [435.8,483.1,14.3,11.9]
              [666.2,544.4,3.6,3.1] [661.3,546.5,3.6,3.1] [671.1,546.5,3.6,3.1] [659.2,551.4,3.6,3.1] [673.2,551.4,3.6,3.1]
              [661.3,556.4,3.6,3.1] [671.1,556.4,3.6,3.1] [666.2,558.4,3.6,3.1]
            texts 'login.server.custom'@570,169 'login.back'@493,543 'login.continue_as magpie'@484,205
              'server_join.clear_saved'@701,205 'server_join.register_subtitle kes..'@460,259 'server_join.change_name'@704,258
              'login.field.password'@432,294 '*********'@464,326 'login.strength.label login.strength.fair'@432,359
              'login.field.confirm'@432,382 '*********'@464,414 'login.passwords_match'@432,447 'login.remember_me'@464,479
              'login.remember_note'@464,500 'server_join.register_enter'@643,543
            tab Password>Password
            shift-tab Password>Password
            """,
        ("continuing as", false) =>
            """
            Login [400,168,480,384] focus Continue status login.status.continuing magpie
            skins [744,268,104,34] [432,334,416,38] [432,407,22,22] [432,462,202,40] [646,462,202,40]
            shapes [437.1,277.2,13.9,15.6] [432,306,416,1] [822.4,345.2,19.1,15.5] [442,345.8,12,15.2] [435.8,412.1,14.3,11.9]
            texts 'login.server.custom'@570,240 'login.back'@493,472 'server_join.login_subtitle magpie'@460,276
              'server_join.change_name'@704,275 'login.field.password'@432,311 'login.hint.password'@464,343
              'login.remember_me'@464,408 'login.remember_note'@464,429 'server_join.login_enter'@655,472
            tab Continue>Continue
            shift-tab Continue>Continue
            """,
        ("login refused", false) =>
            """
            Login [400,168,480,384] focus Password status auth.credentials_required
            skins [744,268,104,34] [432,334,416,38] [432,407,22,22] [432,462,202,40] [646,462,202,40]
            shapes [437.1,277.2,13.9,15.6] [432,306,416,1] [427,329,426,48] [432,378.2,12,11.7] [435.8,412.1,14.3,11.9]
            texts 'login.server.custom'@570,240 'login.back'@493,472 'server_join.login_subtitle kestrel'@460,276
              'server_join.change_name'@704,275 'login.field.password'@432,311 'login.hint.password'@464,343
              'login.error.password_required'@450,376 'login.remember_me'@464,408 'login.remember_note'@464,429
              'server_join.login_enter'@655,472
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("login refused", true) =>
            """
            Login [400,141,480,438] focus Password status auth.credentials_required
            skins [432,241,296,36] [738,241,110,36] [744,295,104,34] [432,361,416,38] [432,434,22,22] [432,489,202,40]
              [646,489,202,40]
            shapes [432,286,416,1] [437.1,304.2,13.9,15.6] [432,333,416,1] [427,356,426,48] [432,405.2,12,11.7]
              [435.8,439.1,14.3,11.9]
            texts 'login.server.custom'@570,213 'login.back'@493,499 'login.continue_as magpie'@484,249
              'server_join.clear_saved'@701,249 'server_join.login_subtitle kestrel'@460,303 'server_join.change_name'@704,302
              'login.field.password'@432,338 'login.hint.password'@464,370 'login.error.password_required'@450,403
              'login.remember_me'@464,435 'login.remember_note'@464,456 'server_join.login_enter'@655,499
            tab Password>ShowPassword>RememberMe>Submit>Back>ChangeName>Continue>Forget>Password
            shift-tab Password>Forget>Continue>ChangeName>Back>Submit>RememberMe>ShowPassword>Password
            """,
        ("register refused", false) =>
            """
            Register [400,124,480,472] focus Password status login.error.password_length
            skins [744,224,104,34] [432,290,416,38] [432,378,416,38] [432,451,22,22] [432,506,202,40] [646,506,202,40]
            shapes [437.1,233.2,13.9,15.6] [432,262,416,1] [427,285,426,48] [432,334.2,12,11.7] [822.4,389.2,19.1,15.5]
              [442,389.8,12,15.2] [435.8,456.1,14.3,11.9]
            texts 'login.server.custom'@570,196 'login.back'@493,516 'server_join.register_subtitle kes..'@460,232
              'server_join.change_name'@704,231 'login.field.password'@432,267 'login.hint.password'@464,299
              'login.error.password_length'@450,332 'login.field.confirm'@432,355 'login.remember_me'@464,452
              'login.remember_note'@464,473 'server_join.register_enter'@643,516
            tab Password>ShowPassword>Confirm>RememberMe>Submit>Back>ChangeName>Password
            shift-tab Password>ChangeName>Back>Submit>RememberMe>Confirm>ShowPassword>Password
            """,
        ("register refused", true) =>
            """
            Register [400,97,480,526] focus Password status login.error.password_length
            skins [432,197,296,36] [738,197,110,36] [744,251,104,34] [432,317,416,38] [432,405,416,38] [432,478,22,22]
              [432,533,202,40] [646,533,202,40]
            shapes [432,242,416,1] [437.1,260.2,13.9,15.6] [432,289,416,1] [427,312,426,48] [432,361.2,12,11.7]
              [822.4,416.2,19.1,15.5] [442,416.8,12,15.2] [435.8,483.1,14.3,11.9]
            texts 'login.server.custom'@570,169 'login.back'@493,543 'login.continue_as magpie'@484,205
              'server_join.clear_saved'@701,205 'server_join.register_subtitle kes..'@460,259 'server_join.change_name'@704,258
              'login.field.password'@432,294 'login.hint.password'@464,326 'login.error.password_length'@450,359
              'login.field.confirm'@432,382 'login.remember_me'@464,479 'login.remember_note'@464,500
              'server_join.register_enter'@643,543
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
                    this.Flow.Entrance.Notice.Tell("file.notice");
                }

                scene = this.Enter();
                break;
            case "register":
            case "register notice":
                this.Probe("kestrel", ProfileAvailability.Available);
                if (step.EndsWith("notice", StringComparison.Ordinal))
                {
                    this.Flow.Entrance.Notice.Tell("file.notice");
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
            .Append(" status ").Append(scene.Status.Message.Length == 0 ? "-" : scene.Status.Message).Append('\n');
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
