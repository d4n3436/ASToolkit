# ASToolkit

This repo provides a toolkit for Sigma Team's Alien Shooter (GOG version 1.2) with a level generator, a bot player, a widescreen patch and level analysis tools, all in one command-line program called `ascli`.

It is written in C# on .NET 11 and works on an installed copy of the game.

> [!NOTE]
> While AI was used in sections of code that were hard to get right, like level generation, I made sure everything is working as intended.

## Features

- **Level generation:** Builds new levels in the style of the originals and installs them as a new add-on called RANDOM, with a button on the play menu
- **Map viewer:** Displays Alien Shooter levels using a faithful, direct port of Alien Shooter's engine.
- **Widescreen patch:** Adds more resolutions, a borderless window mode and a HUD that fits wide screens
- **Level analysis:** Works out the route followed by a player through a level and draws it over an image of the map

## Usage

```
dotnet run --project src/ASToolkit.Cli -- <command> --game <game folder>
```

| Command | Description |
|---|---|
| `generate` | Generates random levels and installs them as the RANDOM add-on |
| `restore` | Removes the RANDOM add-on and the changes it made |
| `widescreen apply` | Applies the widescreen patch |
| `widescreen restore` | Removes the widescreen patch |
| `preview` | Generates one level into a map file |
| `analyze` | Draws the route through original or generated levels |
| `play` | Plays the original campaigns with a bot player, in order, keeping equipment and shopping between levels |
| `inspect object`, `vid` | Prints the objects and sprite files of a game |

Run a command with `--help` to see its options.

## Random level generation

The generator draws a whole campaign at random, builds each level as a building laid out phase by phase, and fills it along the route followed by the player. Each phase is the part of the building the player can reach before the next gate opens.

1. **Campaign:** It draws the whole campaign first, giving each level its wall set (basement or concrete walls), gate, monster hit points, weapons, pickups and end-of-level money.
2. **Building:** It lays out the level's rooms with a grammar for its building type. Labs are a hub of office pods with a second wing behind the gate, and warehouses are chains of stock depots or compact halls. The doors and locks follow the building's phases.
3. **Structure:** Walls, doors and floors are built around the rooms in the look of the original basement and concrete levels, and a roof hides everything outside the walkable floor.
4. **Content:** Monsters, bosses, items, ammo and dynamite are placed along the route to the hit points and pickups the campaign gives the level, with difficulty rising as the level goes on. Fights, furniture, pickups and gore are spread and arranged the way the originals spread and arrange them.

Every level keeps its guarantees by construction, such as every objective being reachable in its phase. The generator never reads a level back.

### The RANDOM add-on

`generate` writes the levels into the game as a new add-on and adds a button for it to the play menu. Both styles install as the RANDOM add-on.

- **Campaign style** has ten levels, like the main campaign.
- **Add-on style** (`--addon-style`) has five levels, a fenced compound or a city followed by two labs and two warehouses.

`--seed` picks the campaign, with the hit points of its monsters, its weapons, pickups and end-of-level money, and the same seed always gives the same campaign. In campaign style, `--first` and `--last` choose which of the ten levels are generated, and the others are copies of the campaign's levels. `restore` returns the game to its original state.

## Widescreen patch

`widescreen apply` patches the executable and a few game scripts. It requires the stock GOG 1.2 executable and keeps backups for `widescreen restore` to put back.

## Toolkit GUI

The repo includes a GUI for the toolkit (`ASToolkit.Gui` project). It has a RES file inspector, a map viewer and bot replay.

## Project layout

```
src/ASToolkit.Core        Shared helpers without dependencies
src/ASToolkit.Formats     Readers and writers of the game's files
src/ASToolkit.Engine      Port of the Alien Shooter engine
  Objects/                Sprites and the sprite definitions that draw them
  Graphics/               Drawing a frame into the back buffer and depth buffer
  Pictures/               Picture files and their conversion into sprite files
  Scripts/                The script compiler and machine
  Sound/                  Sound effects and music
  Systems/                Movement, enemy AI, animation effects, doors and weapons
  Spatial/                Collision and spatial queries
  Resources/              The sprite catalog and the geometry read from sprite files
  State/                  Screen effect states and the 16-bit color layout
  IO/                     The game folder, resources, the registry and the log
src/ASToolkit.Audio       Sound and music playback for the engine, mixed in software and played through SDL3
src/ASToolkit.Analysis    Routes through loaded levels for the bot, the GUI and analyze
  Navigation/             The walk grid, the path search and the route planner
  Scripting/              Level scripts and the common table
src/ASToolkit.Generation  The level generator
  Campaign/               The campaign planner and the level briefs
  Model/                  The level model, the grid and the vocabulary
  Grammar/                The room grammar, the lab and warehouse layouts
  Doors/                  Doors, locks and the breaker wall
  Structure/              Walls, floors, doors and roof as map objects
  Stages/                 Content: sites, charges, fights, pickups and the checkpoint
  Furnishing/             The furniture grammar and the room furnisher
  Placement/              The occupancy and the placer
  Exterior/               Level 1 builders
  Output/                 The map builder, armies and the level script
  Pipeline/               The pipeline that builds a level
  Style/                  The style models and their data
src/ASToolkit.Patching    The RANDOM add-on installer, the play menu patch and the widescreen patch
src/ASToolkit.Bot         The bot player, campaign play, replay capture and results
  Rendering/              Map images
src/ASToolkit.Cli         The ascli program
src/ASToolkit.Gui         A GUI for the toolkit
src/ASToolkit.Game        The playable game with the window, input and graphics on SDL3
tests/                    Unit and integration tests
docs/                     Documentation
```

## Documentation

- [docs/GENERATION.md](docs/GENERATION.md) explains how the generator builds a level, stage by stage, the guarantees every level keeps, and where to look when a level goes wrong.
- [docs/FORMATS.md](docs/FORMATS.md) describes the game's file formats.
- [docs/NOTES.md](docs/NOTES.md) describes how the game's scripts behave and how the original levels are built.

## Tests

The tests run using the standard .NET test driver:
```
dotnet test
```

Tests that need the game files are skipped unless the `ALIEN_SHOOTER_TEST_GAME` environment variable points to the game folder.
