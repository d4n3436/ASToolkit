# Level generation

This document describes how `LevelGenerator` builds a level, stage by stage, with the types and methods that do each step. Use it to find where a level property comes from and which code to change when a level comes out wrong.

`LevelGeneratorIntegrationTests` checks the guarantees every level must meet. The engine facts and the original levels' measures the generator follows are in [NOTES.md](NOTES.md), and the file layouts it writes are in [FORMATS.md](FORMATS.md). All code lives under `src/ASToolkit.Generation/` unless a path says otherwise.

## Contents

1. [Overview](#overview)
2. [Style model](#style-model)
3. [Coordinates](#coordinates)
4. [Target and budget](#target-and-budget)
5. [Building](#building)
6. [Doors and progression](#doors-and-progression)
7. [Layout plan](#layout-plan)
8. [Fine layout and structure](#fine-layout-and-structure)
9. [Breaker spot](#breaker-spot)
10. [Dressing](#dressing)
11. [Content](#content)
12. [Designer values](#designer-values)
13. [Script](#script)
14. [Read back](#read-back)
15. [Level 1](#level-1)
16. [Add-on style and installation](#add-on-style-and-installation)
17. [Debugging](#debugging)

## Overview

Each generated level is one level of a campaign drawn from the style's campaign model ([Campaign plan](#campaign-plan)). The style is either campaign style or add-on style ([Add-on style and installation](#add-on-style-and-installation)), and a brief is the set of targets the campaign planner picks for one level. Levels 2 and later get their building, gate, hit points, pickups and weapons from their brief. Level 1 is an outdoor level built from a template ([Level 1](#level-1)). Each layout is read back with the route analysis, and when its tour misses an objective, the generator tries the next layout ([Read back](#read-back)).

```
 ascli generate or ascli preview
        |
 load the object table and the style    ObjectTable.Load, StyleModel.Create
        |
 plan the campaign, pick the brief      CampaignPlanner.Plan
        |
 +-- for each layout k, until the tour reaches every objective, at most 8 ----+
 |  1  budget                          BudgetPlanner                          |
 |  2  building, doors, layout plan    BuildingBuilder, DoorStage, PlanWriter |
 |     fights                          FightPlanner                           |
 |  3  cells, walls, floors, roof      FineLayout, LevelBuilder               |
 |  4  breaker spot                    ContentPlacer.ChooseBreakerSpot        |
 |  5  furniture, set pieces and gore  SceneFurnisher                         |
 |  6  player start, content, script   PlacementContext, ContentPlacer        |
 |  7  read back the written files     RouteAnalyzer                          |
 +----------------------------------------------------------------------------+
        |
 write the files or install the add-on  GeneratedLevel.Write, RandomAddOnInstaller.Install
```

`GeneratedLevel` has the output of each stage in `Plan` (regions, links, stations, gate), `Layout` (cells, wall edges, lattice), `Budget`, `Map`, `Script` and `Analysis`.

### Terms

- **Phase.** The part of the building the player can reach between two state changes, such as a gate opening.
- **Gate.** Locked doors that open when the breaker (418) is pulled, a blackout that turns off the lights and locks the doors at a trigger until then, or electric fences that drop when a generator is destroyed. Ungated levels don't have one.
- **Key.** The breaker or generator that opens the next phase. The room it's in is a key room.
- **Tour.** The route analysis's walk from the start through every objective ([NOTES.md](NOTES.md#route-model)). Content placement uses the walking distance from the start (`PlacementContext.GetProgress`) instead.
- **Program.** The rooms and wings a building grammar lays out for the level's gate, with their phases.
- **Dynamite sites.** Targets the player blows up with a dynamite charge. Basement sites are in front of a monster hole. Concrete sites can have endless generators stacked next to them, spawners that keep making monsters until a blast kills them.
- **Closets.** Small rooms behind a wall of their host room. Secret closets are behind a breakable (secret) wall and have a stash. Spawn closets are behind a spawn wall that blows open to let their monsters out.
- **Jammed doors.** Doors that stay shut. The building marks the walls that can have one as jammed walls.

### Randomness

Each level draws from five `Random` streams. The layout seed drives the building, doors, plan, structure and breaker spot; streams seeded from it drive the budget, the fights, the roof and the content. The same seed and level always give the same files (`LevelGeneratorIntegrationTests`).

## Style model

`StyleModel.Create` builds the model of a style from values measured on the originals. Campaign style takes them from campaign levels 1 to 10. Add-on style uses the campaign model with the add-on originals' level 1s and their outdoor wall clearance. The values are data in `Style/StyleModel.Campaign.cs` and `Style/StyleModel.AddOn.cs`.

| source | type | read by |
|---|---|---|
| campaign model | `CampaignModel` | `CampaignPlanner` |
| wall clearance, directions | `WallClearanceTable`, `DirectionTable` | dressing |
| encounter model | `EncounterModel` | `FightPlanner`, `EncounterPlacer`, spawn closets, `PlaceGate` |
| economy model | `EconomyModel` | `PickupPlacer`, `PlaceSites`, `PlaceCharges`, the checkpoint |
| furniture grammar | `FurnitureGrammar.Default`, tables in `Dressing/FurnitureGrammar.Data.cs` | `SceneFurnisher` |
| object relations | `ObjectRelationTable` | occupancy |
| set pieces | `FurnitureGrammar.Scenes.cs`, `SceneGrammar.Default` | `SceneFurnisher`, `ScenePlanner` |
| armies | `ArmyTable`, data in `Output/ArmyTable.Data.cs` | `MapBuilder.Add` |

The encounter model has:

- the spacing of standing monsters;
- how many monsters a spawner has;
- spawn closets per room;
- endless generators per dynamite site, and fence generators per generator room;
- how many fights a level has for its floor area;
- how far apart a fight's spawners are, and how far from their trigger;
- how big each phase's largest fight is, and where in its phase it happens.

Fights are everything the player meets in one phase within 1,000 px of walk from their first encounter. Groups with under 2% of the level's hit points don't count.

The economy model has:

- the share of each category's pickups in crates;
- the sizes of piles and the walls each category's piles go against;
- how much denser pickups are in rooms off the walks from the start to the objectives than on them;
- what secret closets contain and how many pickups, and how many spawn closets have any;
- how far along the walk from the start dynamite sites are, how far before a site its charges go when no gate comes before it, and how many levels have charges in the start room;
- the share of levels with a checkpoint.

Values with fewer than 8 samples use a default.

## Coordinates

```
 unit         BuildingBuilder        one grid unit, one wall step
   |  x UnitCells (basement 1, concrete 2)
 cell         FineLayout             floor cells and the edges between them
   |  Lattice.ToWorld
 map pixel    MapBuilder             object positions
```

`WallSetSettings` gives the sizes per wall set. Basement units are one cell on the (40, 28) lattice, concrete units 2 by 2 cells of the (45, 32) lattice. The cell (U, V) spans [U, U+1) by [V, V+1); U runs along `/` and V along `\`. `EdgeKey` identifies the border between two cells.

```
                       vertex (U+1, V)
                        /          \
  'v' edge (U, V)      /            \     'u' edge (U+1, V)
  a '/' wall          /              \    a '\' wall
   vertex (U, V)    <    cell (U, V)   >   vertex (U+1, V+1)
  'u' edge (U, V)     \              /    'v' edge (U, V+1)
  a '\' wall           \            /     a '/' wall
                       vertex (U, V+1)

   +U goes up and right on screen, +V goes down and right.
```

The two upper edges of a cell are its far walls and face the camera. The two lower ones are its near walls. Fake doors, the breaker and the monster holes of basement sites go on far walls.

### Edge kinds

| `EdgeKind` | generation (`FineLayout.Edges`) | route analysis (`RouteGrid.Edges`) |
|---|---|---|
| `Wall` | wall | wall |
| `Door` | single door | door |
| `Doorway` | open doorway frame | open doorway |
| `DoubleDoor`, `DoubleDoorEnd` | the halves of a double door | |
| `SecretWall` | breakable wall | secret or spawn wall, monster hole |
| `SpawnWall` | spawn wall | |
| `ShutDoor` | | closed or jammed door |
| `BrokenWall` | | broken wall |
| `FenceFrame` | | concrete fence frame |

`EdgeKind.BlocksWalking` blocks only walls and shut doors. Generation treats every door and breakable wall as open; the route analysis sees the level as the player does (see [NOTES.md](NOTES.md#route-model)).

## Target and budget

### Campaign plan

The campaign model has a fitted line over the level number for hit points (by the log of the level), the spawned share (hit points in spawned monsters), floor area, regular rooms per floor area, end money, weapon levels by price order, affordability (the share of a weapon's price earned before it appears), repeated weapons, pickups per floor area and their IDs, ammunition by weapon age, secret closets and dynamite sites per floor area (sites by gate style), the shares of buildings and gate styles, each monster kind's first level, the mean hit points of a level's monsters, and the bosses with their share of levels. Lines with fewer than 8 samples stay flat at the mean.

`CampaignPlanner.Plan` draws one `LevelBrief` per level of a 10-level campaign:

- **Buildings.** Level 1 is outdoor, labs follow on levels 2 to 5 and warehouses on 6 to 10. Labs use the basement wall set and warehouses the concrete one.
- **Gates.** The campaign opens with locked, locked and blackout labs on levels 2 to 4. Other levels pick a gate per wall set, in the order the campaigns introduce them.
- **Second wings.** Each lab level picks a second wing its gate can build (`BuildingGrammar.GetSecondWings`) that the campaign hasn't used yet.
- **Hit points, money, size.** Hit points and end money stay level or rise from one level to the next. Lab room counts fit their two wings.
- **Weapons and pickups.** Weapons come in price order, and each weapon appears once the end money and cash earned from level 2 on reach its affordability share.
- **Sites and cannons.** The number of dynamite sites on an indoor level comes from its gate style's rate per floor area. Warehouse levels 7 and 8 have a mounted cannon.
- **Monsters and bosses.** Each level picks from the monster kinds unlocked by then, weighted by log hit points so that their mean matches the level's target. Kinds that first appear on a level are its new kinds, except on the style's first level with monsters. Some levels get a boss, the newest boss kind unlocked, at the fitted share.

### Budget

`BudgetPlanner` sets the level's budget. It uses the brief's hit points (within 10%), its pickups and weapons, one charge per site, endless generators at the rate per dynamite site for its wall set, and the brief's cannons.

## Building

`BuildingBuilder.Build` lays out the building phase by phase with the building's grammar. The doors stage then gets the rooms and their phases, the start, keys, gate room, trigger, locks, shortcuts, closed and jammed walls, and the end when the program has one. One grid unit is one wall step. Rooms either share a wall or are two units apart. After the program's rooms are placed, closets go behind host walls, and one lab in four gets a secret room.

Layouts come from `LayoutSolver`, a seeded backtracking search. Each room gets a position, one of its shapes and a rotation, and rooms don't overlap. Rooms are placed one at a time against a joined room already placed, with a door segment lined up on both, and the next room is the one with the fewest placements that fit. Touch lengths, door sides, rooms kept past an anchor and rooms kept off an anchor's obstacles are optional constraints. The search gives up after 400,000 placement checks.

### Underground lab

Labs are two wings, the hub with its office pods and one second wing behind the gate.

- **Office pods.** Rings (two hall rooms bridged across a small court) and clumps (rooms packed against each other off one hall room) line both sides of the hub. On levels with a key, the breaker room is at the end of a clump. Dark levels lock every pod after the first two, and lit levels jam a ring's second hall door.
- **Locked doors.** The start opens onto the hub, the breaker is in a pod, and a locked passage at the hub's far end leads to the second wing.
- **Blackout.** The hub is quiet, and a depot wing past its far end contains the dark run and, nested inside it, the last phase.
- **Ungated.** The hub has rings, followed by halls of big rooms walked in order.
- **Room outlines.** Shaped rooms are rectangles with corner notches cut out, more of them on bigger rooms. Rooms up to 30 units get one notch, rooms up to 48 mostly one (sometimes two on one side), rooms up to 64 mostly two on one side, and larger rooms one to four. Each notch cuts 10% to 64% of each side it touches and at least 2 units each way.

| second wing | rooms | built by |
|---|---|---|
| suite (first gated level) | 3 to 4 | template |
| research wing | 7 to 12 | generated (`ResearchWing`): a hall with one block of rooms on its far side, a ring of passages round a court, a ladder, an office block |
| depot wing | 9 to 14 | generated and composed (`DepotWing`): two sections of depots across a court, a loading dock or a two-row service corridor |
| halls of big rooms | 8 to 10 | template: halls chained through cross passages, lined with big rooms |
| gallery, echelon, airlock | 6 to 12 | templates |

Templates are records read by `BuildingGrammar.LayWing`. Generated wings are built on a separate grid and placed past the joint.

#### Grammar values

| value | setting |
|---|---|
| secret room | one lab in four |
| first wing | 12 to 14 regular rooms, 6 to 10 on the first gated level |
| office pods | rings at most 3 rooms, clumps at most 6 |
| lab room counts | 19 to 28; 19 to 24 locked, 19 to 22 ungated, 9 to 14 on the first gated level |
| depot sections | 3 to 5 depots |
| depot wing's last phase | a third of its rooms |
| loading dock | one room up to 704 units |

### Warehouse

Campaign warehouses are built from their level's template (levels 6 to 9; level 10 uses 9's). Each area (hall, strip, leg, pocket, block, depot) is generated with its rooms, then the layout solver places the areas as single rooms. Doors join each area's rooms along its walk and its entry room to its host, and doors into a later phase are fences.

## Doors and progression

`DoorStage.Choose` places the building's locks and shortcuts as given, and adds a door to every other wall the building leaves open between two rooms, locked when it leads into another phase. `MissionWriter` turns the result into the `MissionGraph`. Without a named end, the building ends in its last phase's room farthest from the last key.

Every building's doors leave every room reachable and show each gate lock before its key. The key is reachable inside its phase, no unlocked door joins two phases, and the goal stays reachable after every state change. Buildings that can't fit their gate are built ungated.

## Layout plan

`PlanWriter.Write` turns the building and its mission into a `LayoutPlan` of `PlanRegion`s joined by `PlanLink`s on the unit grid.

- **Stations.** The rooms on the main path from the start to the end, in the order the player reaches them. Locked links set the gate, and the rooms with the keys are the key rooms.
- **Closets.** Each closet becomes a region behind its host's wall, linked by a `SecretWall` or `SpawnWall`.
- **Openings.** Locked links become doors and open links become arches. Jammed doors only go on the building's jammed walls.
- **Walk.** Each region has its order on the critical walk, and the links that every walk from the start to the end crosses are chokes (`MissionWriter`).
- **Doorways.** `AlignLinks` moves each doorway off wall junctions and `SpaceDoors` keeps basement doors 160 px apart.

## Fights

`FightPlanner` plans the level's fights on the layout plan as `PlannedFight`s. In labs, only the rooms of the second wing get fights, triggers and dynamite sites, and the hub stays empty.

- **How many.** The number of fights comes from the level's floor area. Each phase gets fights in proportion to its floor area and spreads them evenly along its walk. Rooms without a fight stay empty.
- **Phases.** Each phase gets hit points in proportion to its rooms' floor area, weighted down by the brief's spawned share when none of its rooms can have an ambush. One fight in each phase is its climax. It gets the fitted share of the phase's hit points and is placed at a point of the phase picked from the fitted climax positions. Its room is the one nearest that point that can have an ambush, if the phase has any. The other fights split the rest by floor area.
- **Monsters.** Each fight uses one monster family. Some fights (the style's fitted share) use a single variant of it, and the others mix variants, each under the style's cap. Families too strong for a fight are saved for the next one.
- **Ambushes.** Fights in a room that every walk to the end enters through one door can be ambushes. Climaxes come first, and ambushes stop once the brief's spawned share is used up. The trigger covers that door. Rooms entered through the door into the dark phase get no ambush, and when two neighboring fights have doors close together, only one of them becomes an ambush. Spawners go in the room's spawn closet if it has one, and otherwise in the fight's room or a later room, off the 1280 by 720 screen around the trigger, spread apart and within reach of it.
- **New kinds.** Each new monster kind first appears in the fight nearest a rank picked from the style's fitted opening ranks (the level's smallest fight 0, its biggest 1). That fight is an ambush at the style's fitted share when the room allows one. The campaign's first monster level only has placed fights.

## Fine layout and structure

`FineLayout.Build` turns each unit into `UnitCells`² cells and each link into edges:

| link | cell edges |
|---|---|
| `Door`, two edges | `DoubleDoor` and `DoubleDoorEnd` |
| `Door`, one edge | `Door` |
| `SecretWall`, `SpawnWall` | the same |
| `Arch` | `Doorway` |
| `Open`, `Fence` | open |
| jammed door | `ShutDoor` |

Every other border of a region is a `Wall`.

- **Placement.** `LevelBuilder.PlaceLattice` puts every cell at least 500 px inside the map, on the basement floor tiles' parity. `AddFakeDoors` turns 2 to 5 far walls of hall stations into doors that lead nowhere.
- **Basement.** `BuildBasement` places floor 500, doors 605 to 608, breakable walls 609, spawn walls 618 and 619, doorway frames 611 and 617, walls 601 and 602 and beams 604. Closets get sunk outer walls. Basement site walls become monster holes (616 or 612). Working doors get keypads, off on locked-door levels, and jammed frames mostly get broken ones.
- **Concrete.** `BuildConcrete` places walls 650 and 651, frames 653, posts 652 and floor 503. `BuildFence` places fence emitters and fences on fence links.
- **Roof.** `BuildRoof` covers every cell not shown with tile 501.

`MapBuilder` collects the objects, gives them handles and armies, and fills in their payloads.

## Breaker spot

`ContentPlacer.ChooseBreakerSpot` picks one of the key room's `\` far walls at random, among those with a run of 4 or more pieces ending in corners and open floor in front and to the side. When no wall qualifies, `Build` starts over, up to 20 times, then builds the level without a breaker.

## Dressing

Every piece goes through the level's occupancy ([Keeping the way clear](#keeping-the-way-clear)).

1. `LevelBuilder` hangs an electric panel beside some small doors and wall objects beside some double doors, scatters shadows over the closet side of breakable and spawn walls and piles rubble at some monster holes.
2. `SceneFurnisher.Furnish` furnishes each room from the furniture grammar, a set of C# tables. For each room type they list its arrangements with their shares, the counts per area and the modules per run, the type's signature family and whether its far walls stay covered. For the families they list the pieces, wall distances and steps, each piece's companions by room type and direction, and how close two families can be. Rooms with a set piece are furnished first, and each room is furnished in this order:
   - Set pieces go first with their whole module ([Set pieces](#set-pieces)).
   - The signature follows with its full module (a desk with its computer and chair, a lab bench with its labware).
   - Each arrangement is used at its share and placed as a wall run on far or near walls, a grid on open floor in rooms large enough, a heap of stock, or a single piece on open floor. Heap pieces are placed at the measured offset for their pair of families, and the heap goes against a wall at its family's measured wall share for the room size.
   - The far, grid and heap arrangements grow until the room has the piece count picked for its type or none of them can fit another piece.
   - Far wall stretches left bare are then filled.

   Pieces get the measured direction for the wall of their cell. Walked-over pieces (shadows, blood, stripes, pads) don't count toward spacing in the occupancy.
3. After the furniture, each room gets its wall fixtures and victims by room type. Corpses lie in their blood beside the furniture they belong with, or seated against a far wall or a container, away from near walls and from behind pieces. Gibs go where the blood of victims runs together, and rubble levels (a quarter of basement levels) get scattered rock piles. Chairs and tables get papers on them.
4. `PlacementContext` puts shadows under pickups, a set count per kind.

### Set pieces

- The breaker comes with 2 to 4 transformers, a pointer and a corpse in blood, and the cannon with a stripe box, crates and a pointer. Generators are 0.7 cells off a far wall with transformers, a shoot-here marker and a corpse. Missile racks have three missiles next to a stripe box.
- Concrete sites have pads between them and the walls, either one pad by a wall, one in a corner, a line of three from a far corner or two on either side of the site. Each concrete site goes in a corner or the middle of an outer side, shifted 0.6 cells toward the side's far end to look centered. In a long room, sites only go at the ends.
- Several sites in a room pair up symmetrically, on both corners of one side or the middles of facing sides. Sites with no spot move to the planner's next room.

### Keeping the way clear

`LevelGenerator.GetKeepClear` reserves both sides of every doorway, the front of each fake door and the start. `LevelOccupancy` keeps blocking pieces the fitted clearance away from doorways and out of each other's boxes, and keeps the open floor connected to the start. `FitsAll` checks a group of pieces all at once.

## Content

`PlacementContext` tracks the taken cells, the occupancy, and the walking distance and progress from the start. The player start goes on the start room's free middle cell. Content placement then runs these steps:

```
 before the walls:  ScenePlanner.PlanSites
 before the decor:  ScenePlanner.PlaceCannon -> StandBasementSites -> GetRequests (handed to the furnisher)
 after the decor:   StackEndlessGenerators -> PlaceGate -> PlaceBosses -> PlaceCharges -> EncounterPlacer.Place -> PickupPlacer.Place -> PlaceCheckpoint
```

`ScenePlanner` decides where the set pieces go, and the furnisher places them ([Dressing](#dressing)).

- **Sites.** Before the walls are built, `PlanSites` assigns the sites to rooms near random points along the walk, putting concrete sites only in rooms of 96 cells or more. `StandBasementSites` places each basement site in front of a monster hole, keeping the site's fitted clearance to the wall below it on screen, and puts a spawner behind the hole that builds endless generators once the site's phase opens. Sites without such a hole take the cell nearest their room's middle that has that clearance, or else move to the next room planned for them. `StackEndlessGenerators` stacks 2 to 4 endless generators on a pad by each concrete site. Everything the blast has to destroy is within its 100 px radius.
- **Mounted cannon.** `PlaceCannon` puts it at the entry end of a large late station, with a kill zone at the far end.
- **Gate.** Locked-door and blackout levels get the breaker (418). The blackout trigger is a single point in the trigger room, well inside its door.
- **Bosses.** The brief's bosses go in the largest late dead-end room, or in the last station if there isn't one.
- **Charges.** Each phase's charges are placed together, at least 588 px from any site. They go beside the last key room of the phase before. When no key comes before the phase, they go in the start room on the fitted share of levels for the first phase. Otherwise they go on the walk to the phase's first site, the fitted distance ahead of it, then in the start room, then on the free cells nearest the start before that site.
- **Fights.** `EncounterPlacer` places the planned fights. Standing groups are placed in clusters on visible floor and overflow into the nearest rooms of their phase. Spawn closets blow their wall open, and only they may be seen spawning. Ambushes with nowhere out of sight to go become standing groups.
- **Pickups.** `PickupPlacer` places the budget's pickups. New weapons go off the walks to the objectives or in a secret closet, with one of their ammunition pickups earlier on their walk. Secret closets and some spawn closets then get their stashes, crates get each category's share, and the rest go in small piles in rooms picked by floor area, with rooms off the walks weighted by the fitted density.
- **Checkpoint.** It goes on the walk to the biggest fight, just before its room, on the fitted share of levels that aren't blackouts.

## Designer values

The generator's other thresholds are game facts, search budgets or measured values. The building grammars' values are listed under each building.

| value | setting |
|---|---|
| campaign shape | first indoor level 2, first warehouse level 6, mounted cannons on levels 7 and 8 |
| campaign draws | drawn values kept within 1.5 spreads of their fitted line |
| mounted cannon | in a hall reached after 3,600 px of walk, by 0.75 of the level, near 0.6 along its hall; furniture 100 px off its lane, monsters 600 px off it |
| breaker | a far-wall run of 4 steps, 3 steps clear in front and at its open end, 2 to the side, about 400 px from the gate |
| blackout trigger | 94 px past its door |
| bosses | the fitted share of levels, the newest kind, in a dead end from 0.65 of the level; gore 1 lattice unit off walls |
| divers | left out |
| endless generators | the 9 ranks below the level's top rank |
| site holes | 3 edges apart |
| site spots | doorways 3 cells away, sides at most 1.25 times the room's depth, middles 1.5 cells of slack |
| seats | 0.3 cells of slack, 60 px clear in front |
| furniture | a far wall bare for 6 cells gets a run, heaps reach 3 cells |
| gore and rubble | gibs where 48 small pools run together, rubble on a quarter of basement levels and a quarter of monster holes |
| first monster level | placed fights only, in campaign style |
| screen | 1280 by 720, spawners a cell past it |

## Script

`LevelScriptWriter.Format` writes the `.lgc` with the music tracks, `InitGame` and `DoorsIsOpen`, a blackout trigger (respawn there, doors locked, lights off, keypads swapped), a checkpoint trigger, and an exit trigger that wins the level. Locked-door levels start dark (ambient `C0C0C0`), and every other indoor level starts lit.

## Read back

`LevelGenerator.Generate` builds each layout in one pass, writes it, parses it back and runs `RouteAnalyzer.Analyze` on it as the random add-on level it's played as (`GeneratedLevel.GameLevel`). Steps that can't meet their guarantee retry with a new draw. When the tour still misses an objective, forces a gate (opens a locked door or a fence without its key) or needs a secret wall (goes through a breakable wall, a spawn wall or a monster hole) outside level 1, `Generate` tries the next layout, up to 8. Otherwise it keeps the one with the fewest unreached objectives, then forced gates, then secret walls. Layout `k`'s seed is `seed × 100000 + level × 100 + k`.

`LevelGeneratorIntegrationTests` checks the guarantees over seeds 1 to 10 of the campaign and the add-ons.

## Level 1

Every level 1 derives from `OutdoorBuilder` and shares the walls, fences, doors and roofs of `LevelBuilder` with the indoor levels. Its scenes, monster packs and spawners get their footprints and spacing from the same `LevelOccupancy` the indoor placers use. The brief's kind of outdoor level (`OutdoorKind`) is drawn from the style's level 1s, and each kind is built from a template (`OutdoorTemplate`):

- **Campaign.** `OutdoorTemplateBuilder` lays out a fenced yard with a shut gate by the start, two or three small buildings, the exit behind a breakable wall, storage clusters, lamps and money. It doesn't have monsters.
- **Compound (add-on 1).** The same builder lays out a bigger yard with six to nine buildings in two or three rows, a dynamite site at the exit, a charge outside, a shotgun in a crate, three or four packs of monsters and one or two spawners.
- **City (add-on 2).** `CityBuilder` lays out avenues and streets around blocks. Each block lines up its buildings along the side facing the map's center, with a yard behind them. The yard is fenced from building corner to building corner and used for parking, junk, storage or a playground. Spawners are on the streets.

## Add-on style and installation

Add-on style has five levels. Level 1 is a compound or a city, and levels 2 to 5 play the campaign plan's levels 3, 5, 7 and 9 for the same seed (`CampaignPlanner.PlanAddOn`). Levels 2 to 5 also get the new weapons of the campaign level skipped before each, and every level but the last pays the end money and cash of the campaign level skipped after it. The skipped levels' new monster kinds appear without a debut. `RandomAddOnInstaller.Install` writes the levels to `Maps/RANDOM` with their briefings, money table, script branches and menu button ([README](../README.md#the-random-add-on)).

## Debugging

- `ascli preview --game <folder> --seed <s> --level <n> --out <file.map>` builds one level the way `generate` does.
- `ascli analyze --levels <folder>` draws the tour with objectives, gates and triggers.
- Steps that place nothing usually find their cells taken (`Taken`) or reserved by the keep-clear cells.
- Output that changes for a seed after an unrelated edit comes from the random streams ([Randomness](#randomness)).
