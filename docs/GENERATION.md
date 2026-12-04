# Level generation

This doc walks through how `LevelPipeline` builds a level, step by step, and which types do each step.

The tests under `tests/ASToolkit.Tests/Generation` check the guarantees listed at the end ([Guarantees](#guarantees)). "Originals" means the levels that ship with the game, from the campaign and both add-ons. Engine facts and the numbers measured on the originals are in [NOTES.md](NOTES.md), and the file layouts are in [FORMATS.md](FORMATS.md). All code is under `src/ASToolkit.Generation/` unless a path says otherwise.

## Contents

1. [Overview](#overview)
2. [Style model](#style-model)
3. [Campaign plan](#campaign-plan)
4. [Level model and grid](#level-model-and-grid)
5. [Layout](#layout)
6. [Doors](#doors)
7. [Structure](#structure)
8. [Content](#content)
9. [Furniture](#furniture)
10. [Placement and occupancy](#placement-and-occupancy)
11. [Script](#script)
12. [Level 1](#level-1)
13. [Add-on style and installation](#add-on-style-and-installation)
14. [Guarantees](#guarantees)
15. [Debugging](#debugging)

## Overview

Each seed gives a whole 10-level campaign. `LevelPipeline.PlanCampaign` plans a brief for every level, `Generate` builds one level from its brief, and `Build` builds a level from any brief you pass in. The brief (`LevelBrief`) is the level's plan, with its building, gate, size, hit points, monsters, weapons and so on ([Campaign plan](#campaign-plan)).

Level 1 is an outdoor level built from a template ([Level 1](#level-1)). Levels 2 to 10 are underground labs (basement walls) or warehouses (concrete walls), and every step reads and writes the same level model ([Level model and grid](#level-model-and-grid)). The numbers 1 to 5 below are the steps for levels 2 to 10.

```
 ascli generate or ascli preview
        |
 load the object table and the style    ObjectTable.Load, StyleModel.Create
        |
 plan the campaign, get the brief       LevelPipeline.PlanCampaign, CampaignPlanner
        |
 level 1                                CampaignBuilder or CityBuilder
 levels 2 to 10
   1  rooms and joins                   LabLayout or WarehouseLayout on GrammarBuilder
   2  doors, gate locks, breaker wall   DoorStage
   3  walls, floors, roof, player       StructureBuilder
   4  sites, charges, fights,           ContentStage, FightPlanner, Flow
      furniture, bosses, pickups,       LevelFurnisher
      checkpoint
   5  map and script                    StructureBuilder.ToMap, LevelScript
        |
 write the files or install the add-on  PipelineLevel.Write, RandomAddOnInstaller.InstallLevels
```

`PipelineLevel` has the written map and script, the briefing, the level model, the wall grid, the budget and the planned fights.

Each level is built in one pass. The layout runs its grammar rows in order, each one placing its rooms only where they fit. Rooms that don't fit anywhere are left out, and the later rows work with the rooms already placed.

### Terms

- **Hit points.** The level's monster budget, counted as the total hit points of every monster placed or spawned.
- **Phase.** The part of the building the player can get to between two state changes, like a gate opening.
- **Gate.** What splits a level into phases. Locked levels have doors locked until the breaker (object 418) is pulled. On blackout levels the lights go off and the doors lock when the player hits a trigger, until the breaker is pulled. On fenced levels, electric fences drop when their generator is destroyed. Ungated levels are a single phase.
- **Key.** The breaker or fence generator that opens the next phase. The room it's in is the key room.
- **Hub, wings and pods.** The first wing of a lab is a long hall (the hub) lined with small groups of offices (pods). The second wing is behind the gate.
- **Join.** Two rooms that the layout puts next to each other with a way through, as a door, a lock, a neck (a short passage through a gap between the rooms) or a jammed door. Rooms that just touch, with a solid wall between them, are contacts.
- **Dynamite site.** The player blows up each site with a dynamite charge. Everything within the blast's 100 px radius is destroyed. Basement sites are in front of a monster hole, a hole in the wall that monsters keep coming out of. Concrete sites can have endless generators stacked next to them, spawner objects that keep making monsters until the blast kills them.
- **Closets.** Small rooms behind a wall of their host room. Secret closets are behind a breakable wall and have a stash. Spawn closets are behind a spawn wall that blows open to let their monsters out.
- **Fights.** Ambushes are fights that spawn when the player walks into a trigger. Standing fights are monsters already placed on the map. Each phase's biggest fight is its climax.
- **Walk.** The player's path from the start through each objective, measured on the floor cells. Progress is how far along that walk something is, from 0 at the start to 1 at the end.

### Randomness

Each level gets separate `Random` streams seeded from the campaign seed and the level number. The layout, the doors, the structure and the content each have their own stream. Changing one step doesn't change what the steps before it produce. The same seed and level always give the same files (`Generate_SameSeedTwice_WritesTheSameFiles`).

## Style model

`StyleModel.Create` builds a style's model from numbers measured on the originals. Campaign style uses campaign levels 1 to 10. Add-on style uses the campaign model too, but takes its level 1 templates and their outdoor wall clearance from the add-ons. The numbers live in `Style/StyleModel.Campaign.Data.cs` and `Style/StyleModel.AddOn.Data.cs`. "Fitted" below means a number fit to the originals.

| part | type | used by |
|---|---|---|
| campaign model | `CampaignModel` | `CampaignPlanner` |
| wall clearance, directions | `WallClearanceTable`, `DirectionTable` | furniture, gore, structure |
| encounter model | `EncounterModel` | `FightPlanner`, `ContentStage` |
| economy model | `EconomyModel` | `ContentStage` pickups, sites, charges and checkpoint |
| furniture grammar | `FurnitureGrammar`, tables in `Furnishing/*.Data.cs` | `LevelFurnisher`, `RoomFurnisher` |
| object relations | `ObjectRelationTable` | `Occupancy` |
| armies | `ArmyTable`, data in `Output/ArmyTable.Data.cs` | `MapBuilder`, `MapWriter` |

The encounter model has how far apart standing monsters are, monsters per spawner, spawn closets per room, endless generators per site, fence generators per generator room, fights per screen of floor, how far spawners are from their trigger and from each other, and how big each phase's climax is.

To the model, a fight is all the monsters the player meets in one phase within 1,000 px of walking from the first one. Groups with under 2% of the level's hit points don't count.

The economy model has the share of each pickup category that goes in crates, pile sizes, how many more pickups go in rooms off the main walk, what secret closets hold, where sites and charges go along the walk, and how many levels get a checkpoint.

## Campaign plan

The campaign model fits a line over the level number for hit points, the share of monsters that spawn, floor area, rooms per floor area, end money, weapon prices, pickups per floor area, ammo by the age of the player's weapons, the share of ammo for the next level's weapon in levels that don't bring a new weapon, secret closets and sites per floor area, and the boss share. It also has the share of each gate style, the level where each monster kind first shows up, and the average hit points of a level's monsters.

`CampaignPlanner.PlanCampaign` plans one `LevelBrief` for each of the 10 levels.

- **Buildings.** Level 1 is outdoor, levels 2 to 5 are labs and 6 to 10 are warehouses. Labs use the basement walls and warehouses the concrete walls.
- **Gates.** Levels 2 to 4 are locked, locked and blackout labs. The other levels pick a gate style for their wall set, in the order the original campaigns bring them in.
- **Second wings.** Each lab picks a second wing that fits its gate and hasn't been used earlier in the campaign.
- **Hit points and money.** Hit points and end money go up from level to level, or stay the same.
- **Weapons and pickups.** Weapons show up cheapest first, each one once the player has earned enough money to afford it at the fitted rate.
- **Sites and cannons.** The site count of an indoor level comes from its gate style's rate per floor area. Warehouse levels 7 and 8 get a mounted cannon.
- **Monsters and bosses.** Each level picks from the monster kinds unlocked so far, weighted so their average hit points match the level's target. Some levels get the newest boss kind, at the fitted share.

## Level model and grid

`Level` is the model every step reads and changes. It has the rooms (`Room`, with its ID, cells, kind, type, phase, group and roles), the joins and contacts between rooms, the phases and their gates, the doors picked by the door step, and the breaker wall. The type of a room is what it's used for, like office, lab, storage or depot, and its kind is whether it's a room, a hall or a joint.

`Grid` converts cells to map pixels. Basement levels use a grid of 40 by 28 px diamonds with one cell per layout unit. Concrete levels use 45 by 32 px diamonds with 2 by 2 cells per unit. `Grid.PlaceOrigin` sets the origin once the cells exist, lined up with the basement floor tiles. Cell (U, V) covers [U, U+1) by [V, V+1). U runs along `/` and V along `\` on screen.

```
                       vertex (U+1, V)
                        /          \
  edge on the V axis   /            \     edge on the U axis
  a '/' wall          /              \    a '\' wall
   vertex (U, V)    <    cell (U, V)   >   vertex (U+1, V+1)
                      \              /
                       \            /
                       vertex (U, V+1)

   +U goes up and right on screen, +V goes down and right.
```

`GridEdge` is the border between two cells, stored as its axis and its first vertex. The two upper edges of a cell are its far walls, the walls at the back of a room that you see from the front. Its two lower edges are its near walls. The breaker and the monster holes go on far walls. Once the edges are final, `WallGrid` tells whether an edge blocks, how far a point is from the nearest wall and how far an object can drop before it hits one.

## Layout

`GrammarBuilder` lays out rooms from rows of `Rule`. Each rule runs one `Operation` on the rooms its picks select. Picks select rooms by label, like the hub or any pod office. Each frame row starts a block of rows, and the rooms placed by that block go next to the frame's host room.

| operation | what it does |
|---|---|
| `Frame` | starts the next block of rows, next to a host room if the frame has one |
| `Box`, `Edge` | places a room at a size and position |
| `Split` | cuts a room into rooms along an axis |
| `Walk` | chains rooms into a run joined through doorways |
| `Join` | joins two rooms with a mark |
| `Attach` | puts a room next to a host room, joined through a door or a neck |
| `Grow` | adds lab rooms to the second wing until it can hold its hit points |
| `Notch` | cuts corners out of a room's outline |
| `Bite` | cuts one corner out of a group of rooms at once |
| `Slit` | leaves a narrow strip of void between rooms along a shared wall |
| `Island` | puts a small room inside a hall |
| `Pillar` | puts a row of pillar blocks down the middle of a hub |
| `Jam` | marks a join as a jammed door |
| `Trim` | removes the parts of a room that aren't reached by any join |
| `HoleWall` | reserves a stretch of wall in a second-wing room for a monster hole |

Rooms either share a wall or have at least two units between them. Attached rooms, except closets, share at least 3 units of wall with their host. Units are one cell on the basement grid and two cells on the concrete grid. Every edge added to a room's own outline by a grown arm, a notch or a bite lines up with the nearby edges or is at least two units away from them, and an attached room's edges are at least two cells from its neighbors' edges. Sizes and spots are picked to follow that rule. Notches and bites keep each room at least as big as the smallest original room of its type.

### Underground lab

`LabLayout.Build` lays out a lab as two wings, the hub with its pods and a second wing behind the gate, with the gate in a joint room between them. The joint is at the middle of the hub's far end and runs along the hub's axis, 4 units across and 6 to 7 long, and the second wing's first room is centered on it. In blackout labs the entry depot is the joint, and the first depot of the run has a whole side against it. Doorways into the joint and from the first wing into the second are 2 units wide. Notches, tabs and grown arms leave the walls facing a joint whole. The wing rows are in `Grammar/GrammarBuilder.Data.cs`.

- **Hub and pods.** The hub is a long hall that widens by 2 units on each side over its middle third, and pod blocks are placed against whichever part of the hall is next to them. The hub is lined with rings (rooms around a small court) and clumps (rooms packed around one office). On locked levels, the key clump goes on the hub right after the start room and the joint, while both long sides of the hub are still empty. Its block has the front office, an office behind it and the key room behind that, three doors from the hub.
- **Breaker wall.** The breaker room is always a box with a stretch of at least 4 cells on its east wall and at least 3 cells of floor in front. Its east wall is on the outer edge of its block, and the strip of void outside the wall's middle is reserved when the box is placed.
- **Bumps.** Rooms get bumps, small extensions of the outline. Their widths along the wall follow the bump widths in the originals, 2 to 6 cells and mostly 3 or 4.
- **Locked doors.** The start opens onto the hub, the breaker is in a pod, and the locked joint at the hub's far end leads to the second wing.
- **Blackout.** The second wing is a depot wing, either two sections of depots on opposite sides of a court or a loading dock with a row of bays. The player crosses it in the dark from depot to depot through open doorways, and touching depots off that path are joined by jammed doors. The breaker room is a box on the wing's south edge, joined to the depot above it. The dark run always ends in that depot.
- **Ungated.** The second wing is a series of halls with big rooms, walked in order.
- **Closets.** Secret and spawn closets go behind host walls, and big labs get side arms off their passages.
- **Wing size.** The second wing grows by lab rooms on its open side until it's big enough for the level's hit points with monsters packed as densely as in the most crowded rooms of the originals.
- **Hole walls.** Second-wing rooms get stretches of wall reserved for monster holes, with open floor in front and void behind. If the level has more sites than reserved walls, storage rooms are added to the wing's open side until every site has one.

| second wing | used on |
|---|---|
| suite | the first gated level |
| research wing, gallery, echelon, airlock, halls of big rooms | other locked levels |
| depot sections, loading dock | blackout levels |
| halls of big rooms | ungated levels |

If the wing rows don't mark an end room, the end is the room in the last phase that's farthest from the key.

### Warehouse

`WarehouseLayout.Build` uses the same grammar to lay out a large or a compact warehouse, picked from the brief's floor area. The large warehouse is a chain of stock depots joined by corridors, with machine rooms off them and the arena last. The compact one is a long hall with chains of depots along both sides. Each room can grow one wide wing (4 to 8 by 4 to 7 units) off its outer side. The key is in a chain of machine rooms, and a chain of offices in the next phase leads to the end, or to the arena on cannon levels.

## Doors

`DoorStage.Choose` turns joins into doors. First it lists a doorway for every join and reserves the breaker wall in the middle of the stretch the layout kept for it. Then it sizes each doorway, centers it on its shared wall, keeps doorways at least 146 px apart and adds the jammed doorways. Every doorway stays away from the breaker's floor cell. Doors into a later phase become locks, or fences on fenced levels.

| `DoorStyle` | written as |
|---|---|
| `Door` | a door, or a double door on wide doorways |
| `Arch` | an open doorway frame |
| `Lock` | a door locked until the gate opens |
| `Fence` | an electric fence |
| `Jammed` | a door that stays shut |
| `SecretWall` | a breakable wall in front of a secret closet |
| `SpawnWall` | a wall that blows open when its ambush starts |

## Structure

`StructureBuilder.BuildStructure` turns the level's cells and doors into map objects. Basement levels get floor tiles, doors with keypads, doorway frames, walls, beams, breakable and spawn walls, and monster holes. Concrete levels get concrete walls, frames, posts and floor. Fenced joins get fence emitters and fences, every cell outside the walkable floor gets roof tiles, and the player's legs go on the start cell. `MapWriter` collects the objects and gives each one its handle (its ID in the map), its army (player, monsters or neutral) and its payload bytes. `ToMap` returns the written map.

## Content

`ContentStage.Build` adds the content once the structure is done, in this order.

```
 breaker -> cannons -> sites -> charges -> fights planned and released
   -> furniture -> endless generators -> bosses -> standing fights
   -> pickups -> checkpoint
```

- **Breaker.** Locked and blackout levels get the breaker on the reserved wall, with its set piece.
- **Mounted cannon.** The cannon goes at the entry end of a big hall the player reaches after at least 3,600 px of walking and before 75% of the walk. Its kill zone is the far end of the hall.
- **Sites.** Basement sites go in front of a monster hole, in the middle of the stretch of wall reserved for it. The spawner behind the hole starts making endless generators once the site's phase opens. Concrete sites go in rooms of 96 cells or more, in a corner or the middle of a side, with 2 to 4 endless generators stacked on a pad next to each.
- **Charges.** Each phase's charges go down together, at least 588 px from any site when the room allows, and earlier on the walk than the site they're for.
- **Fights.** `FightPlanner.PlanFights` plans the fights ([Fights](#fights)). Each ambush gets its trigger on a doorway that every walk goes through (`Flow`), with trigger radii measured on the originals, and its spawners go just off the game's 1280 by 720 screen around the trigger. Ambushes use a spawn closet when the closet's floor has room for its monsters. Standing groups go in clusters on open floor the player can see.
- **Bosses.** The brief's bosses go in a dead-end room past 65% of the walk.
- **Pickups.** New weapons go in rooms off the main walk or in a secret closet, and their ammo goes in with the other pickups. Secret closets and some spawn closets get their stashes, crates get each category's share, and the rest go in small piles in rooms picked by floor area.
- **Checkpoint.** On the fitted share of levels that aren't blackouts, the checkpoint goes next to a door that every walk from the start to the biggest fight goes through. It's close enough to that door that the player enters its 120 px radius before reaching the fight's room. If none of the doors work, the level doesn't get one.

### Fights

- **How many.** The fight count comes from the level's floor area. Each phase gets fights by its share of the floor, spread along its walk. In labs, fights, triggers and dynamite sites all go in the second wing.
- **Phases.** Each phase gets hit points by its share of the floor, and its climax gets the fitted share of them.
- **Monsters.** Each fight uses one monster family. On the fitted share of fights it uses one variant, and on the rest a mix of variants up to the style's cap.
- **Standing slots.** Each phase has a limited number of spots for standing monsters. Each standing fight takes at most its share of the spots left, and picks monster kinds tough enough that the phase's remaining hit points still fit in the spots left.
- **Ambushes.** Fights in a room that every walk enters through the same door can become ambushes. Climaxes go first, until the brief's spawned share is used up. Each ambush uses the same trigger radius that was used to check its spawn spots.
- **New kinds.** Each new monster kind shows up first in the fight closest to a rank picked from the style's fitted opening ranks. On the campaign's first level with monsters, all fights are standing fights.

## Furniture

`LevelFurnisher.FurnishRooms` goes through the rooms and runs a `RoomFurnisher` on each one. For each room type, the furniture grammar lists arrangements with their shares, pieces per area, modules per run, and the type's signature family, the furniture that marks the room's type. Set pieces go first (the breaker, the cannon, generators, site pads), then the signature with its full module, then the arrangements as runs along walls, grids on open floor, heaps of stock or single pieces, until the room has its piece count. Each piece faces the direction measured for the wall beside it. Then each room gets wall fixtures, bodies and gore, and levels with rubble get scattered rock piles.

## Placement and occupancy

`Occupancy` tracks what's on the floor and checks every piece before `Placer` puts it on the map. Each blocking piece has to keep the clearance from doorways measured on the originals, stay out of other pieces' boxes at the spacing from `ObjectRelationTable`, stay out of the circles and cells kept free around spawners, the breaker and sites, and stay off walls. The floor has to stay connected to the start, both on the cell graph and on a 4 px grid around the piece (`WalkRaster`). In the engine, furniture blocks the ground around it, often more than its own box. The grid uses those blocked areas, measured per direction in `Placement/Occupancy.RaisedFootprints.Data.cs`, and keeps every passage 12 px wider than the player. Jammed doors count as walls. Every pickup also gets a reachable spot within 32 px.

## Script

`LevelScriptWriter.Format` writes the level's `.lgc` script. It has the music tracks, the startup call (`InitGame`), whether doors start open (`DoorsIsOpen`), a blackout trigger (sets the respawn point, locks the doors, turns off the lights and swaps the keypads), a checkpoint trigger, and an exit trigger that wins the level. Locked levels start with the lights off, and the other indoor levels start with them on.

## Level 1

`ExteriorBuilder` is the base class for every level 1. The brief's kind of outdoor level (`OutdoorKind`) is picked from the style's level 1s, and each kind is built from an `ExteriorTemplate`.

- **Campaign.** `CampaignBuilder` lays out a fenced yard with a shut gate by the start, two or three small buildings, the exit behind a breakable wall, storage piles, lamps and money. It doesn't have any monsters.
- **Compound (first add-on).** The same builder lays out a bigger yard with rows of buildings, a dynamite site at the exit, a charge outside, a shotgun in a crate, packs of monsters and spawners.
- **City (second add-on).** `CityBuilder` lays out avenues and streets around blocks. Each block lines up its buildings along the side facing the map's center, with a fenced yard behind them used for parking, junk, storage or a playground. Spawners are on the streets.

## Add-on style and installation

Add-on style has five levels. Level 1 is a compound or a city, and levels 2 to 5 are the campaign plan's levels 3, 5, 7 and 9 for the same seed (`CampaignPlanner.PlanAddOn`). Since the add-on skips every other campaign level, each of levels 2 to 5 also gets the new weapons from the skipped level before it, and every level but the last gets the end money and cash pickups from the skipped level after it. `RandomAddOnInstaller.InstallLevels` writes the levels to `Maps/RANDOM` with their briefings, money table, script branches and menu button ([README](../README.md#the-random-add-on)).

## Guarantees

The generation tests build seeds 1 to 10 of both styles and check these properties, among others.

- Every room is reachable, every lock comes before its key, and every objective is reachable in its phase, checked by walking the written map with the route analysis.
- The floor stays connected after furniture, doorway fronts stay clear, and pickups keep their spacing.
- There are as many charges as sites and each charge comes before its site on the walk. Locked and blackout levels have a breaker.
- Every walk from the key to the end goes through every spawn trigger, and the player passes the checkpoint before the biggest fight.
- Placed hit points match each phase's plan, and furniture follows the measured spacing and wall distances.

## Debugging

- `ascli preview --game <folder> --seed <s> --level <n> --out <file.map>` builds one level the same way `generate` does.
- `ascli analyze --levels <folder>` draws the route with objectives, gates and triggers.
- If nothing gets placed by a step, its cells are usually taken or reserved in the occupancy.
- If a seed's output changes after an unrelated edit, look at the random streams ([Randomness](#randomness)).
