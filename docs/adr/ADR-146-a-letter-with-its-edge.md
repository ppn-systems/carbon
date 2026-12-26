# ADR-146: A letter with its edge

- **Date**: 2026-12-26
- **Status**: Accepted (by delegation of the owner, prompt 305)
- **Scope**: `graphics/Carbon.Graphics.Fonts`, `graphics/Carbon.Graphics.OpenGL/Textures`, `desktop/`
- **Amends**: [ADR-023](ADR-023-client-localization-and-vietnamese-font.md) D5 (the form of the atlas)

## Context

Almost every word of the game has a dark edge, and the edge was made again in every frame: the whole text drawn 8 times around its face, 9 quads a letter and 25 where a second ring was needed. A larger window left holes between the copies, the edge changed in steps while a text changed size, and a fading text turned into a blot because translucent copies lay on each other.

## Decision

- **D1: a glyph has two cells.** Its face and its edge are baked together. The coverage of the edge in a texel is `1 - Π(1 - c)` over the face's coverage `c` at all whole offsets inside the square of the edge's width, the texel itself left out. A cell has one empty texel around it, so a scaled edge is not cut.
- **D2: one layout unit at text scale 1.** The width in texels is `max(1, texels per unit)`; a width between two whole numbers lies between their edges by the same fraction. The edge scales with the letter. It is placed from the face's place after that was rounded, never rounded by itself.
- **D3: two quads a letter, no shader.** First the edges of the whole text in the edge's colour, then the faces in theirs, from one texture. No draw call is added, any two colours work, and no edge lies on the face of its neighbour. A glyph without an edge draws its face only.
- **D4: one byte a texel.** The atlas keeps the coverage only and reads as white with that alpha by the texture's swizzle, so `SpriteBatch` and its shader stay as they are. It is 1,024 texels wide when 256 would take more than 1,024 rows, else 256.
- **D5: one way into an atlas.** The TrueType loader and the embedded pixel font hand their bitmaps to the same baker and packer. What an edge is, how cells are packed and how text is laid out are three classes.
- **D6: an edge is as strong as its colour says.** It fades as the face fades.

## Alternatives considered

- **A black edge baked under a white face.** One quad a letter, but the tint of the quad colours face and edge together, so the edge can only be black, and the edge of a letter lies on the face of the one before it.
- **Signed distance fields.** Need a shader of their own in `SpriteBatch`, round the corners of small text and change how every face looks.
- **Fewer copies.** Keeps the cost in every frame and widens the holes.

## Consequences

- An outlined letter costs two quads at every UI scale and text scale.
- The bake does more work and the atlases hold more texels, in fewer bytes than the four-byte atlases they replace.
- Where two translucent edges of neighbouring letters overlap, the overlap is darker than either.
- An edge is at least one texel, so a text drawn smaller than it was baked has an edge thinner than one layout unit.
