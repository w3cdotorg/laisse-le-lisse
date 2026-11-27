# Laisse-le lisse

A beach, some pebbles, a hand. You pick one up, rub it, polish it, lick it to bring out its
colours, then put it back or keep it in a leather satchel. Five minutes here and there, on a
quiet evening. No score, no timer.

![The evening shore: the sun going down on the sea, pebbles and a leather satchel on the sand](docs/images/the-evening-shore.jpg)

| | |
|---|---|
| ![A hand holding a pebble over the beach](docs/images/a-pebble-in-hand.jpg) | ![The Milky Way seen lying on the night beach](docs/images/the-night-sky-lying-down.jpg) |
| A pebble in hand, here with a controller: the hints name its own buttons. | Lying down on the night beach: the real sky of 47.7° north, turning in real time. |

Four Breton beaches (one where the sun sets in real time, one at night under the Milky Way), a
sea that surges in and out, pebbles that are generated and never twice the same, a few of which
hide a quartz ring, garnets, a fossil or a hole that only polishing shows, shells, driftwood and
sea glass along the wrack. Stones can be carried, stacked into cairns and skimmed. The game
speaks French or English, and is played with a mouse and a keyboard or with a controller alone.

## Download

Both versions are on the [Releases](../../releases/latest) page:

- **macOS** (Apple Silicon Mac, macOS 13 or later): `LaisseLeLisse-…-macOS-AppleSilicon.zip`
- **Windows** (64-bit, a Direct3D 11 graphics card): `LaisseLeLisse-…-Windows-x64.zip`
- **Linux**: no native version yet. The Windows version runs under Wine with DXVK (that is how it
  was tried, on an Android handheld), so Proton or Wine on a PC with a Vulkan graphics card
  should run it. It has not been tried on a Linux PC: an issue saying how it went is welcome.

### First launch on macOS

The app is not notarised by Apple, so macOS refuses to open it the first time:

1. Unzip the archive and move `LaisseLeLisse.app` to Applications.
2. Double-click it: macOS shows a refusal. Click "Done" (not "Move to Trash").
3. Within the hour, open System Settings, Privacy & Security, scroll to the line that names the
   app and click "Open Anyway" (it asks for your password).

Or, in Terminal: `xattr -dr com.apple.quarantine /Applications/LaisseLeLisse.app`

### First launch on Windows

Unzip the archive anywhere and run `LaisseLeLisse.exe`. If Windows says it "protected your PC",
click "More info", then "Run anyway". This version has only been tried under Wine, on an Android
handheld: if it does not start on your PC, please open an issue.

## Playing

| | Mouse and keyboard | Controller (Xbox names; the game shows your pad's own) |
|---|---|---|
| Pick something up | Left click | A on the thing (the left stick moves the pointer) |
| Turn it | Move the mouse | Left stick |
| Polish it | Left button, back and forth | Right stick, back and forth |
| Lick it | Left button, pull down | Right stick, pull down |
| Skim it | Left button, sweep and let go | Y, held to throw hard |
| Keep it | K | X |
| Put back; carry it | R; hold R | A; hold A |
| A thing taken out of the bag: back in the bag; onto the sand | K; R | A; X |
| The bag; empty it | B; hold B with the bag open | B; hold B with the bag open |
| Lie down, sit up | L | LB |
| A postcard | P | RB |
| Change beach | 1 to 4 | D-pad |
| Menu (beaches, language, hand, picture, controls) | Escape | Start (Menu); then stick or d-pad, A, B |

The menu also sets the picture's fineness (540, 720, 800 or 1080 lines): lower it if the game
stutters, raise it if your machine can take it.

## The source

Unity 6000.6.8f1 and HDRP 17.6. The project is in `unity/`, the tools in `tools/`. The scene is
built entirely by code (`unity/Assets/LaisseLeLisse/Scripts/Editor/BeachSceneBuilder.cs`), and
the pebbles, shells, sea glass and driftwood are generated.

**The project does not build as it is**: the hand and the arm come from a commercial pack whose
licence forbids publishing its files. See
[`unity/Assets/FPCivilianArms/README.md`](unity/Assets/FPCivilianArms/README.md).

## Licences

- Code: [MIT](LICENSE).
- What was made for the game and is not code: [CC BY 4.0](LICENSE-ASSETS.md).
- What comes from other authors (pebble shapes, textures, sounds, typeface, sky): their own
  licences, listed in [CREDITS.md](CREDITS.md).
