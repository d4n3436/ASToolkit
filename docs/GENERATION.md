# Level generation

This document describes how `LevelPipeline` builds a level, stage by stage, with the types that do each step. Use it to find where a level property comes from and which code to change when a level comes out wrong.

The tests under `tests/ASToolkit.Tests/Generation` check the guarantees every level must meet. The engine facts and the measures of the original levels the generator follows are in [NOTES.md](NOTES.md), and the file layouts it writes are in [FORMATS.md](FORMATS.md). All code is under `src/ASToolkit.Generation/` unless a path says otherwise.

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

Each generated level is one level of the campaign a seed produces. `LevelPipeline.PlanCampaign` plans the brief of every level of the campaign, `Generate` builds one level from its brief, and `Build` builds a level from a brief the caller supplies. Level 1 is an outdoor level built from a template ([Level 1](#level-1)). Every other level is an underground lab or a warehouse built on one mutable level model.

```
 ascli generate or ascli preview
        |
 load the object table and the style    ObjectTable.Load, StyleModel.Create
        |
 plan the campaign, pick the brief      LevelPipeline.PlanCampaign, CampaignPlanner
        |
 level 1                                CampaignBuilder or CityBuilder
 later levels
   1  rooms and joins                   LabLayout or WarehouseLayout on GrammarBuilder
   2  doors, gate locks, breaker wall   DoorStage
   3  walls, floors, roof, player       StructureBuilder
   4  sites, charges, fights,           ContentStage, FightPlanner, Flow
      furniture, bosses, pickups,       RoomFurnisher
      checkpoint
   5  map and script                    StructureBuilder.ToMap, LevelScript
        |
 write the files or install the add-on  PipelineLevel.Write, RandomAddOnInstaller.InstallLevels
```

`PipelineLevel` has the written map and script, the briefing, the level model, the walls, the budget and the planned fights.

Each stage meets its guarantees by construction. When a stage can't, it records why on the level and stops, and the pipeline builds the level again with a new sub-seed, up to 12 attempts, before it throws `InvalidOperationException` with the level number and the last reason. The first attempt uses the level's original seed, and a level that never failed comes out unchanged. Exterior levels retry the same way when their yard, exit pocket or breach approach doesn't fit.

### Terms

- **Phase.** The part of the building the player can reach between two state changes, such as a gate opening.
- **Gate.** Locked doors that open when the breaker (418) is pulled, a blackout that turns off the lights and locks the doors at a trigger until then, or electric fences that drop when a generator is destroyed. Ungated levels don't have one.
- **Key.** The breaker or generator that opens the next phase. The room it's in is the key room.
- **Join.** Two rooms the layout puts next to each other with a way through, marked as a door, a lock, a neck or a jammed door. Rooms that only touch are contacts.
- **Dynamite sites.** Targets the player blows up with a dynamite charge. Basement sites are in front of a monster hole. Concrete sites can have endless generators stacked next to them, spawners that make monsters until a blast kills them.
- **Closets.** Small rooms behind a wall of their host room. Secret closets are behind a breakable wall and have a stash. Spawn closets are behind a spawn wall that blows open to let their monsters out.

### Randomness

Each level uses separate `Random` streams seeded from the campaign seed and the level number. The layout, the doors, the structure and the content each have their own stream. Changes in one stage leave the output of the earlier stages unchanged. The same seed and level always give the same files (`Generate_SameSeedTwice_WritesTheSameFiles`), and `GeneratedFingerprintTests` records a hash of the map and script of every level of seeds 1 to 10 in both styles.

## Style model

`StyleModel.Create` builds the model of a style from values measured on the originals. Campaign style gets them from campaign levels 1 to 10. Add-on style uses the campaign model with the add-on originals' level 1s and their outdoor wall clearance. The values are data in `Style/StyleModel.Campaign.Data.cs` and `Style/StyleModel.AddOn.Data.cs`, written by the fitters in the tools repository.

| part | type | read by |
|---|---|---|
| campaign model | `CampaignModel` | `CampaignPlanner` |
| wall clearance, directions | `WallClearanceTable`, `DirectionTable` | furniture, gore, structure |
| encounter model | `EncounterModel` | `FightPlanner`, `ContentStage` |
| economy model | `EconomyModel` | `ContentStage` pickups, sites, charges and checkpoint |
| furniture grammar | `FurnitureGrammar`, tables in `Furnishing/*.Data.cs` | `RoomFurnisher` |
| object relations | `ObjectRelationTable` | `Occupancy` |
| armies | `ArmyTable`, data in `Output/ArmyTable.Data.cs` | `MapBuilder`, `MapWriter` |

The encounter model has the spacing of stationary monsters, how many monsters a spawner has, spawn closets per room, endless generators per dynamite site, fence generators per generator room, fights per screen of floor, how far a fight's spawners are from their trigger and from each other, and how big each phase's largest fight is. Fights are everything the player meets in one phase within 1,000 px of walk from their first encounter, and groups with under 2% of the level's hit points don't count.

The economy model has the share of each category's pickups in crates, the sizes of piles, how much denser pickups are in rooms off the walks to the objectives, what secret closets contain, where dynamite sites and their charges are along the walk, and the share of levels with a checkpoint.

## Campaign plan

The campaign model has a fitted line over the level number for hit points, the spawned share, floor area, rooms per floor area, end money, weapon levels by price order, affordability, pickups per floor area, ammunition by weapon age, secret closets and dynamite sites per floor area, the shares of buildings and gate styles, each monster kind's first level, the mean hit points of a level's monsters, and the bosses with their share of levels.

`CampaignPlanner.PlanCampaign` plans one `LevelBrief` per level of a 10-level campaign.

- **Buildings.** Level 1 is outdoor, labs follow on levels 2 to 5 and warehouses on 6 to 10. Labs use the basement wall set and warehouses the concrete one.
- **Gates.** The campaign opens with locked, locked and blackout labs on levels 2 to 4. Other levels pick a gate per wall set, in the order the campaigns introduce them.
- **Second wings.** Each lab level picks a second wing its gate can build that the campaign hasn't used yet.
- **Hit points, money, size.** Hit points and end money stay level or rise from one level to the next.
- **Weapons and pickups.** Weapons come in price order, and each weapon appears once the money earned reaches its affordability share.
- **Sites and cannons.** The number of dynamite sites on an indoor level comes from its gate style's rate per floor area. Warehouse levels 7 and 8 have a mounted cannon.
- **Monsters and bosses.** Each level picks from the monster kinds unlocked by then, weighted so that their mean hit points match the level's target. Some levels get the newest boss kind at the fitted share.

## Level model and grid

`Level` is the one model every stage reads and changes. It has the rooms (`Room` with an ID, cells, kind, type, phase, group and roles), the joins and contacts between rooms, the phases with their gates, the doors the doors stage chooses, and the breaker wall.

`Grid` turns cells into map pixels. Basement units are one cell on the (40, 28) lattice, concrete units are 2 by 2 cells of the (45, 32) lattice, and `Grid.PlaceOrigin` sets the origin once the cells exist, on the basement floor tiles' parity. The cell (U, V) spans [U, U+1) by [V, V+1). U runs along `/` and V along `\` on screen.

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

`GridEdge` names the border between two cells by its axis and its first vertex. The two upper edges of a cell are its far walls and face the camera, and the two lower ones are its near walls. The breaker and the monster holes of basement sites go on far walls.

## Layout

`GrammarBuilder` lays out rooms from rows of `Rule`. Each rule applies one `Operation` to the rooms its picks select.

| operation | effect |
|---|---|
| `Frame` | starts the next phase's rooms |
| `Box`, `Edge` | places a room at a size and position |
| `Split` | cuts a room into rooms along an axis |
| `Walk` | chains rooms into a run joined through doorways |
| `Join` | joins two rooms with a mark |
| `Attach` | places rooms beside a host room, joined through a door or a neck |
| `Notch` | cuts corners out of a room's outline |
| `Bite` | cuts a group corner out of several rooms |
| `Slit` | leaves a narrow void between rooms along a shared wall |
| `Island` | places a small inner room inside a hall |
| `Jam` | marks a join as a jammed door |
| `Trim` | drops the parts of a room no join reaches |

Rooms either share a wall or are at least two units apart, never one unit.

### Underground lab

`LabLayout.Build` lays out a lab as two wings, the hub with its office pods and one second wing behind the gate. The wing rows are data in `Grammar/GrammarBuilder.Data.cs`.

- **Hub and pods.** Rings (rooms round a small court) and clumps (rooms packed off one hall room) line the hub. On levels with a key, the breaker room is at the end of a clump.
- **Locked doors.** The start opens onto the hub, the breaker is in a pod, and a locked joint at the hub's far end leads to the second wing.
- **Blackout.** The second wing is a depot wing, either two sections of depots across a court or a loading dock with a row of bays. The dark run goes through open doorways from depot to depot, jammed doors join the touching depots off the run, and the breaker room is at the run's far end.
- **Ungated.** The second wing is halls of big rooms walked in order.
- **Closets.** Secret and spawn closets go behind host walls, and large labs get side arms.

| second wing | used on |
|---|---|
| suite | the first gated level |
| research wing, gallery, echelon, airlock, halls of big rooms | other locked-door levels |
| depot sections, loading dock | blackout levels |
| halls of big rooms | ungated levels |

When the program has no end room, the end is the room of the last phase farthest from the key.

### Warehouse

`WarehouseLayout.Build` lays out either a large warehouse (a forward chain of stock depots joined by corridors, with machine pockets off them and the arena last) or a compact one, from the brief's floor area, on the same grammar.

## Doors

`DoorStage.Choose` turns joins into doors. It lists a doorway for every join, sizes each one, centers it on its shared wall, places doorways at least 146 px apart, adds the jammed doorways and reserves the breaker wall, a far-wall run of 4 steps in the key room with 3 steps clear in front and at its open end and 2 to the side, about 400 px from the gate. Doors into a later phase are locks, or fences in a fenced level. `Verify` checks that every room can be reached in every state that opens it and that no room past the gate can be reached before the key.

| `DoorStyle` | written as |
|---|---|
| `Door` | a door, or a double door on wide doorways |
| `Arch` | an open doorway frame |
| `Lock` | a door locked until the gate opens |
| `Fence` | an electric fence |
| `Jammed` | a door that stays shut |
| `SecretWall` | a breakable wall in front of a secret closet |
| `SpawnWall` | a wall that blows open with its ambush |

## Structure

`StructureBuilder.BuildStructure` writes the level's cells and doors as objects. Basement levels get floor tiles, doors with keypads, doorway frames, walls, beams, breakable and spawn walls and monster holes. Concrete levels get concrete walls, frames, posts and floor. Fenced joins get fence emitters and fences, every cell the player doesn't see gets roof tiles, and the player's legs go on the start cell. `MapWriter` collects the objects, gives them handles and armies and fills in their payloads, and `ToMap` returns the written map.

## Content

`ContentStage.Build` places the content after the structure, in this order.

```
 breaker -> cannons -> sites -> charges (basement) -> fights planned and released
   -> furniture -> endless generators -> charges (concrete) -> bosses
   -> stationary fights -> pickups -> checkpoint
```

- **Breaker.** Locked-door and blackout levels get the breaker on the reserved wall, with its set piece.
- **Mounted cannon.** It goes at the entry end of a large hall reached after 3,600 px of walk, by 0.75 of the level, with a kill zone at the far end.
- **Sites.** Basement sites are in front of a monster hole, with a spawner behind the hole that builds endless generators once the site's phase opens. Concrete sites go in rooms of 96 cells or more, in a corner or the middle of a side, with 2 to 4 endless generators stacked on a pad beside each. Everything the blast has to destroy is within its 100 px radius.
- **Charges.** Each phase's charges are placed together, at least 588 px from any site, before the site in play order. Basement charges are placed before the furniture.
- **Fights.** `FightPlanner.PlanFights` plans the fights ([Fights](#fights)). Ambushes get their trigger on a doorway every walk crosses (`Flow`), with measured trigger radii, and their spawners off the 1280 by 720 screen around the trigger. Stationary groups are placed in clusters on visible floor.
- **Bosses.** The brief's bosses go in a late dead-end room, from 0.65 of the level.
- **Pickups.** New weapons go off the walks to the objectives or in a secret closet, with some of their ammunition in an on-tour room that comes earlier in the generator's flow order. Secret closets and some spawn closets get their stashes, crates get each category's share, and the rest go in small piles in rooms picked by floor area.
- **Checkpoint.** On the fitted share of levels that aren't blackouts, the checkpoint goes beside a door every walk from the start to the biggest fight crosses, close enough to every edge of that door that the walk enters its 120 px radius before the fight's room. Levels without such a door get no checkpoint.

### Fights

- **How many.** The number of fights comes from the level's floor area. Each phase gets fights in proportion to its floor area and spreads them along its walk. In labs, only the second wing gets fights, triggers and dynamite sites.
- **Phases.** Each phase gets hit points in proportion to its floor area. One fight in each phase is its climax, with the fitted share of the phase's hit points.
- **Monsters.** Each fight uses one monster family, a single variant on the fitted share of fights and a mix of variants under the style's cap on the others.
- **Ambushes.** Fights in a room every walk enters through one door can be ambushes, climaxes first, until the brief's spawned share is used up.
- **New kinds.** Each new monster kind first appears in the fight nearest a rank picked from the style's fitted opening ranks. The campaign's first monster level only has placed fights.

## Furniture

`RoomFurnisher.FurnishRooms` furnishes each room from the furniture grammar. For each room type the grammar lists its arrangements with their shares, the pieces per area, the modules per run and the type's signature family. Set pieces (the breaker, the cannon, generators, site pads) go first, then the signature with its full module, then the arrangements as wall runs, grids on open floor, heaps of stock or single pieces, until the room has its piece count. Pieces get the measured direction for the wall beside them. Each room then gets its wall fixtures, victims and gore, and rubble levels get scattered rock piles.

## Placement and occupancy

Every piece goes through `Occupancy`, and `Placer` commits it. The occupancy places blocking pieces at the measured clearance from doorways, outside each other's boxes at the spacing of `ObjectRelationTable`, outside the kept-clear circles and the reserved cells, and away from walls. The floor stays joined to the start, both on the cell graph and on a fine raster around the piece. The raster uses the ground raised by each piece in the engine (`RaisedFootprints`, measured per facing) and keeps every passage 12 px wider than the player, the margin needed by the bot's 8 px walk grid. Every placed pickup keeps a reachable spot within 32 px, and jammed doors count as walls.

## Script

`LevelScriptWriter.Format` writes the `.lgc` with the music tracks, `InitGame` and `DoorsIsOpen`, a blackout trigger (respawn there, doors locked, lights off, keypads swapped), a checkpoint trigger, and an exit trigger that wins the level. Locked-door levels start dark, and every other indoor level starts lit.

## Level 1

`ExteriorBuilder` is the base of every level 1. The brief's kind of outdoor level (`OutdoorKind`) is picked from the style's level 1s, and each kind is built from an `ExteriorTemplate`.

- **Campaign.** `CampaignBuilder` lays out a fenced yard with a shut gate by the start, two or three small buildings, the exit behind a breakable wall, storage clusters, lamps and money, without monsters.
- **Compound (add-on 1).** The same builder lays out a bigger yard with more buildings in rows, a dynamite site at the exit, a charge outside, a shotgun in a crate, packs of monsters and spawners.
- **City (add-on 2).** `CityBuilder` lays out avenues and streets around blocks. Each block lines up its buildings along the side facing the map's center, with a fenced yard behind them used for parking, junk, storage or a playground. Spawners are on the streets.

## Add-on style and installation

Add-on style has five levels. Level 1 is a compound or a city, and levels 2 to 5 play the campaign plan's levels 3, 5, 7 and 9 for the same seed (`CampaignPlanner.PlanAddOn`). Levels 2 to 5 also get the new weapons of the campaign level skipped before each, and every level but the last pays the end money and cash of the campaign level skipped after it. `RandomAddOnInstaller.InstallLevels` writes the levels to `Maps/RANDOM` with their briefings, money table, script branches and menu button ([README](../README.md#the-random-add-on)).

## Guarantees

The generation tests generate seeds 1 to 10 of both styles and check, among others, that:

- every room is reachable, every lock comes before its key and every objective is reachable in its phase, as the route analysis walks the written map;
- the floor stays joined after the furniture, doorway fronts stay empty and pickups have their spacing;
- charges equal sites and come before them in play order, and the breaker is present on locked and blackout levels;
- every spawn trigger is crossed by every walk through the key to the end, and the checkpoint is passed before the biggest fight;
- placed hit points match each phase's plan, and furniture follows the measured spacing and wall distances;
- the files of every level match the recorded fingerprints.

## Debugging

- `ascli preview --game <folder> --seed <s> --level <n> --out <file.map>` builds one level the way `generate` does.
- `ascli analyze --levels <folder>` draws the route with objectives, gates and triggers.
- When a step places nothing, its cells are usually taken or reserved in the occupancy.
- Output that changes for a seed after an unrelated edit comes from the random streams ([Randomness](#randomness)); `GeneratedFingerprintTests` lists the levels that changed.
