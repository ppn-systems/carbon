# 310 — A bag worth looking into

> **Type:** feat
> **Scope:** resources (art), desktop, tools
> **Depends on:** 285, 293, 294, 297 (they edit the same art, its README and the capture tool)
> **ADR:** none (docs/art/look.md, ADR-035 and ADR-111 keep their rules)
> **Declared paths:**
> - `resources/art/items/**` (the files D1 and D3 to D7 name), `resources/art/README.md`
> - `desktop/Carbon.Desktop.Rendering/World/LootDropRenderer.cs`, new files beside it for the heap
> - `desktop/Carbon.Desktop.VectorArt/Items/{EnhancementTierStyles,ForgeSheen}.cs` (the second: its comment says a rim comes from +7)
> - `tests/desktop/Carbon.Desktop.Tests/**`
> - `tools/screenshots/**` (one new sheet, its entry, scenarios)
> - `docs/art/look.md`, `docs/art/graphics-quality.md`, `docs/enhancement.md` (section 4)
> - `docs/screenshots/310-a-bag-worth-looking-into/**`, `docs/screenshots/items_showcase*.png`, `README.md`, `README.vi.md` (the item catalogue pictures)

## Context

All 296 items have a drawing in the 20-unit box, and the box, the outline and the number of shapes are guarded. What is not guarded is that a player can tell two items apart. The silhouettes were compared by a script outside the game (each file filled in black with its outline on 44 x 44 cells, the size of an icon in the bag; common area over joined area, best of a shift by one cell):

- **146 of 296 icons share at least 95 % of their silhouette with another one**, in 42 families. `ItemArtShapeTests` sees 19 families, because it compares numbers in the files: a moved highlight makes two files "different". 285 redraws 19 of these icons and 294 the three rods.
- **Trophies that show something else.** `hydra_fang` is the round gland of the Mire Matriarch, `warchief_banner` is a heart, `pharaoh_ankh` is a feather: recoloured copies of `matriarch_gland`, `rootwarden_heart` and `tempest_plume`, all epic.
- **Gear without a form of its own.** Four swords (wood, copper, iron, ember), five pickaxes, four bows, five rings, four pendants, two war axes; the leggings of wildhide, chitin, crystal and stormscale are one drawing, and so are their boots; leather and iron share both. The same drawing lies in the hero's hand and on the ground, so an epic blade looks like the wooden one there as well.
- **Gem grades.** Grade I, II and III of each of the five gems differ by a mean of 3 to 9 of 255 per colour channel. Only the bar of the cell tells an epic ruby from an uncommon one.
- **Goods.** 15 more scrolls on one parchment, eight more ores and ingots (one is `stone_core`), five hides, two pelts, five scales and shells, fangs, tusks, embers, coal, fibres, soups, fish, meat, two flasks (`ember_tonic`, `greater_health_potion`).
- **Cords without an outline.** A `ring` shape cannot carry one (`RigShapePainter.DrawRing`), so 16 rings and pendants lose the edge of band or cord; on the pendants only about 40 % of the rim is dark. Six icons have almost no light and shade: `war_horn`, `vegetable_salad`, `moonflower`, `lucky_spin_ticket`, `marrow_cleansing_elixir`, `home_recall_scroll`. In 18 files an outline is not `#0F172A`.
- **On the ground an item is 12 art pixels wide** (`LootDropRenderer.ItemSize` 18 units); in `docs/screenshots/actors-and-loot/loot_row_day.jpg` an axe, a pickaxe and a staff are the same dark stick. A drop knows its amount (`RemoteEntityView.LootCount`), but twelve logs lie there as one.
- **A forge level that does not show.** The ramp of `ForgeSheen` colours only metal (saturation under 0.35). 27 of the 69 pieces the forge takes have less than 8 % of it: a leather or wildhide piece at +6 looks like +0 beside its number. The rim that would show it starts at +7.

What exists and stays: rarity is the bar at the foot of the cell, and ring, beam, motes and star on the ground; an enchantment is the aura; wear is the bar above the foot; an amount and `+N` are numbers. **There is no broken piece to draw**: at zero durability an item is destroyed (ADR-035), with its own shatter. `docs/enhancement.md` section 4 still speaks of corner frames in the slot; `ItemCell` draws none.

Nothing limits the size of a drawing. The median is 12 shapes, `peach_blossom` has 87. An aura of three lines on High draws the item 17 times.

The project's own README shows four catalogue pages of 166 items. Each statement comes from the files and the committed pictures; take the sheets first, on the base, and look at them.

Check each statement about existing code before you act on it. Where the code differs, keep the intent and say so in the pull request.

## The look

`docs/art/look.md` holds the ten rules of every look prompt, and `resources/art/README.md` the rules of an icon (box, bands of light, palettes per material); read both. The ones that decide here:

1. SILHOUETTE FIRST. Two items are told apart in solid black at game size. Colour alone never carries meaning.
2. LIGHT COMES FROM THE UPPER LEFT: highlight on top and left, shade on bottom and right; at most 3 values per material plus outline.
3. OUTLINE `#0F172A`, one pixel, around everything that ends in the air. Rarity, forge and element sit outside it or in the highlights.
4. A family stays a family: the set is known by its material and trim, the piece by its form.
5. ReduceMotion, ReduceFlashes and Low keep what they do today.

## Decisions

The owner's coordinator decided the following; do not ask, and do not widen it. Forms and numbers are where to start from: change one when the picture is better for it, and say so.

- **D1, the guard sees what a player sees.** A test fills every icon in black as the game draws it (`GeometryCapture`, 44 x 44 cells over the box and its outline) and refuses two items that share 95 % or more. It takes the place of the comparison of numbers in `ItemArtShapeTests`, whose list of allowed twins goes. While part 1 is on its way the test carries the pairs still open; part 2 empties and deletes that list. A pair above the line that no decision names, or that 285 or 294 left there, is redrawn here too: one of the two, never a festival icon. On master three such pairs stand open: `blood_amulet` and `matriarch_venom_locket`, `coconut` and `token_mid_autumn`, `ember_tonic` and `greater_health_potion`.
- **D2, a drawing has a limit**: at most 24 shapes in every file this prompt touches, 12 corners per polygon as today. The test names the older files above it, and that list may only get shorter.
- **D3, gear, in the hand and in the bag** (33). One of each family keeps its drawing; of the four pendants none does. Grip, rest angle, scale and `itemId` stay; the far end of a weapon stays within 1.5 units of today's distance from the grip, so blows and trail keep their reach. Armour follows the worn cut of its `armorVisual.style`.
  - Swords: `wood_sword` a blunt lath with a peg for a guard; `copper_sword` short and leaf-shaped; `ember_blade` a flame edge in three waves. Iron stays.
  - Axes: `wood_axe` a wedge tied to the shaft; `stone_axe` a chipped oval stone in a cord; `chitin_war_axe` one hooked claw. Iron and the Warden's axe stay.
  - Pickaxes: `wood_pickaxe` one pointed peg; `crystal_pickaxe` two faceted spikes of unequal length; `silverthorn_pickaxe` a thin crescent with thorns; `emberite_pickaxe` a pick on one side, a hammer face on the other. Stone stays. `iron_hammer`: a square head with a claw.
  - Bows: `bone_bow` two ribs with knobs; `crystal_bow` straight shards at an angle; `heartwood_longbow` a tall flat curve with two leaves.
  - Legs: `leather_greaves` bound with straps, `wildhide_leggings` a fringe of fur and open knees, `crystal_leggings` a split skirt with a faceted hem, `chitin_greaves` plates that flare at the hip and a spike at the knee, `stormscale_legguards` an apron of scales. Iron stays.
  - Feet: `leather_boots` a low laced shoe, `wildhide_boots` tall with a fur cuff, `crystal_treads` a pointed toe with a crystal, `chitin_sabatons` three claws, `stormscale_striders` a wing at the ankle. Iron stays.
  - Rings: `tuskbone_ring` two crossed tusks, `shadeclaw_ring` three claws around the stone, `carapace_signet` a broad shield, `titan_frost_signet` a tall ice peak.
  - Neck and light: `mothwing_pendant` two open wings, `hydra_scale_pendant` three scales, `warchief_fang_talisman` crossed fangs, `stormeye_pendant` an eye in a ring, `soul_lantern` a round cage with a hook.
  - Every ring and cord, also of the pieces that stay, gets its dark edge: a wider dark `ring` under it.
- **D4, a trophy is what it is called**: `hydra_fang` a long curved fang with its root, `warchief_banner` a torn cloth on a pole with a tusk, `pharaoh_ankh` a looped cross with a gem, `frost_heart` a heart of ice shards.
- **D5, a grade can be counted** (15). Grade I is the cut stone of its kind; II the same cut with one small stone at its lower right; III with a small stone on each side and a gold claw below. The five cuts stay five.
- **D6, goods** (49).
  - Ingots and ores: `silverthorn_ingot` a bar with a thorn at each end, `emberite_ingot` cracked in two halves, `starfall_ingot` a pointed prism; `copper_ore` round nuggets on a flat rock, `silverthorn_ore` spikes, `emberite_ore` a split rock, `starfall_ore` a fallen stone with a tail, `stone_core` a ring of stone around its core.
  - Skill scrolls (arcane nova, earthshatter, flame burst, iron aegis, shadow dash, thunderstrike, venom volley, vital surge): the sign is part of the outline, as in the seven of 285. Work scrolls leave the parchment: the three `enchant_scroll_*` are a rune tablet with one, two and three points; `forge_ward_scroll` a sealed letter, `cleansing_scroll` a hanging strip with a drop, `reroll_scroll` two crossed rolls, `home_recall_scroll` a roll tied around a small house.
  - Treasure maps: `old_treasure_map` a torn sheet, `silver_treasure_map` half unrolled, `ancient_treasure_map` a stone tablet with a corner gone.
  - Hides: boar with bristles along the back, gnoll with a mane and spots, lurker with fins, shade with a tail and ragged edge, beast (`beast_pelt`) rolled and tied; `yeti_fur` a shaggy bundle. `siren_scale` a fan, `reaver_shell` a spiral, `wyrm_scale` a long keeled plate, `salamander_scale` a flame-shaped one. `wolf_fang` one curved tooth, `hound_fang` two on a piece of jaw, `harpy_talon` a hooked claw with a joint.
  - The rest: `djinn_ember` a flame in a wisp, `coal` three lumps, `cactus_fiber` a coil, `pearl` in an open shell, `slime_core` a drop with a core, `swamp_toxin` a crooked jar, `moonflower_elixir` a tall flask with a crescent stopper, `pumpkin_soup` in a hollow pumpkin, `raw_meat` a chop with its bone, `sun_bass` a high back with a spiked fin.
- **D7, light where there is none**: the six icons of Context get their highlight and shade without a new form (`home_recall_scroll` with its new one), and all outlines are `#0F172A`.
- **D8, a drop can be read.** An item on the ground is 24 units (16 art pixels), a pile of currency 18; shadow, ring, beam foot and the height of the name grow with it. A stack of items lies as what it is: one, two from 2 pieces, three from 10, the others half behind the first and up to 6 units beside it. How many are drawn is a pure function of the amount, apart from the painter. Low draws one.
- **D9, a forged piece shows it.** The band +4 to +6 gets the rim of the higher bands at alpha 110, whatever the piece is made of. The ring around an item on the forge's stage (`StageItem.RimOf`) reads the same table and follows. No other band, colour or motion changes; +1 to +3 stay a number and the light value of the metal. An enchanted piece keeps its aura in place of the rim, Low the ramp alone.
- **D10, two pull requests**, one session, one branch each: first D1 (with the open pairs listed), D2, D3, D4, D8 and D9; then D5 to D7.

## Tasks

1. A sheet for `filmstrip.sh`: all items by family, each in colour at 44 px, in solid black, and at ground size on grass, stone and snow, painted by the game's own classes; a row of drops with 1, 2, 9, 10 and 99 pieces; +0, +4, +6 and +7 on leather, crystal and iron. Run it on the base and look at every page. Then the tests, red first where they name a fault:
   - No_two_items_share_a_silhouette
   - An_icon_has_at_most_twenty_four_shapes
   - A_redrawn_weapon_keeps_its_reach
   - Every_ring_and_cord_has_a_dark_edge
   - A_gem_shows_its_grade_in_black
   - A_stack_on_the_ground_shows_one_two_or_three
   - A_leather_boot_at_plus_five_differs_from_a_plain_one
2. The decisions, one family per commit. After each, look at the sheet at full size and in black, and go on until it is beautiful, not only correct. A form that needs its name to be understood is drawn again.
3. Captures for the pull requests, before and after side by side, Vietnamese client, 1280x720, `GRAPHICS_QUALITY=high`: the sheet, `inventory_tiers`, `gear_held_world`, `loot_row`, `loot_row_night`, `loot_row` on Low, and a hero with each new weapon in the hand. JPEG, at most 200 KB each.
4. After part 2 the catalogue pages of both READMEs from `items_showcase*`, all pages. The documents of the declared paths: the silhouette rule and the limit of shapes, the size and heap of a drop, the rim from +4 and no corner frames.

## Constraints

- Domain-driven design, SOLID and one responsibility per class (ADR-111); a rule stands once. No compatibility with older versions: old code and old drawings go in the commit that replaces them. No forwarding member, no interface with one implementation.
- 0 bytes per frame in steady state, also with 64 drops of three; at most +0.3 ms CPU p50 on `loot_row` (`CARBON_FRAME_STATS=360`, before and after).
- No wire, stored-form or server change, no new item, name or price; no new package or project; no new key in the art format.
- Zero warnings, no suppression.
- Stay strictly inside `Declared paths`. A small edit outside them that the change cannot do without (a caller, a double, an allowlist) is allowed and listed in the pull request; anything larger is a blocker issue.
- End the subject of every unfinished push, merges included, with `[skip ci]`; the last commit has none.

## Definition of done

- [ ] No two of the shipped items share 95 % of their silhouette, and no list of exceptions is left after part 2.
- [ ] `s_intendedTwins` is gone. `AllItems_GripAndScale_UnchangedFromBaseline` passes with its data unchanged.
- [ ] No file touched has more than 24 shapes.
- [ ] The tests of task 1 pass, and those that name a fault failed before.
- [ ] A drop of 1, 2 and 10 pieces shows one, two and three; on Low one.
- [ ] The pull requests show the pictures of task 3, the frame figures of base and branch, and what was not run.
- [ ] No existing assertion got weaker, except the case `(6, 0)` of `ForgeLookTests.Rim_Opacity_FollowsTheBand`, which D9 changes to 110.

## Verification

```bash
dotnet test tests/Carbon.Desktop.Tests.slnx -c Release
dotnet test tests/Carbon.Architecture.Tests.slnx -c Release
python3 -I tools/audit/art_entries.py
tools/ci/verify.sh --merge-master
```

## Out of scope

- The items 285 and 294 redraw, the festival icons and mounts of 145, the skill icons
- Armour as worn, how a weapon is held or swung, the forge window (but for the rim that follows from D9)
- Cells, cards, numbers and the rarity bar; the colours of enchantments
- Faults you find: list them in the pull request, do not repair them.
