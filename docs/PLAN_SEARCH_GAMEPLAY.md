# Search gameplay plan (night of 2026-12-19)

## The user's words (2026-12-19)
- "cargo search should be meaningful, with hidden items, be creative"
- "torch and UV light freely movable; UV finds hidden items in car doors and under seats"
- "contraband hidden under things such as the air filter, not plain boxes"
- "inspect the vehicle interior"

## What already exists (mapped to code)
| Need | State | Where |
|---|---|---|
| Lids that open (bonnet, boot, cargo box) | Built | `ContrabandStash.cs`, lids made in `VehiclePrefabs.BuildLid` |
| Covers inside a bay: battery case or air box under the bonnet, sack, tarp or box in the boot; the package sits under one | Built | `SearchCovers.cs` (made at runtime by the shift) |
| Smuggler's chalk mark on the cover over a package, visible only under UV | Built | `SearchCovers` + `InspectionTorch.UvOn` / `ModeChanged` |
| Torch and UV, switched from the HUD | Built, fixed aim | `InspectionTorch.cs` (spot light on the camera) |
| Torch aimed by dragging in a close-up | Built 2026-12-19 | `OfficerActions.ReadTap` → `InspectionTorch.AimBy` |
| Which stash holds a package | Built | `NPCDataGenerator` (`ContrabandEntry.stashId` from the car's `stashIds`) |
| Interior close-up (back seat, from the rear door) | Built 2026-12-19 (`2aa8240`) | `VehiclePrefabs.BuildCabin`, `InspectionCameraPreset.Cabin`; Ukrainer, both Fairheavens and the Riverside |
| Door-panel and under-seat hiding spots | Partly | Built as a coat, a blanket and a string bag on the back seat (stash `Cabin`, from day 4). Door cards are not built |
| Spare wheel and battery tray as hiding spots | Partly (battery case cover exists) | add the spare wheel as a cover in the boot |
| Varied cargo for each car, some of it hiding goods | Partly (cargo box on the truck) | cargo sets per model |
| Contraband never in plain view | Holds (checked 2026-12-19) | only the bonnet and boot ever get packages (`ShiftController.Assign`), and `HideAndCover` puts every one under a cover; the cargo box never carries one |

## Decisions
1. Free-aim torch: in any close-up, a drag that does not start on the UI swings the torch beam (yaw within 32 degrees, pitch within 24 degrees of the view). A tap still checks or seizes. The aim resets when the close-up changes. On foot the torch stays fixed to the view, which the drag already turns.
2. Interior close-up (next lane). None of the six models has a separate side-door mesh; checked 2026-12-19, door parts exist only for the boot. So no door opens: a "Look inside" action at the driver's window spot leans in through the open window and frames the back of the cabin. Covers there are the far door card (pried open), the rear seat cushion (lifted) and the floor mat. The UV chalk mark works as in the bays.
3. New stash ids `Cabin` for the interior; `NPCDataGenerator` may pick it from day 4 (easy spots first, door cards and UV-only spots later, as already decided).
4. Every package sits under a cover, in every bay, the cabin included. A Lidless bay gets covers like any other.

## Lanes and files (for whoever builds the rest)
- Lane A, interior close-up: `InspectionCameraRig.cs` (preset and anchor), `CameraModeDirector.cs`, `OfficerActions.cs` (action), `VehiclePrefabs.cs` (cabin anchor and door hinge per model).
- Lane B, cabin covers: `SearchCovers.cs` (a cabin layout), `ShiftController.cs` (spawn for the `Cabin` stash), `NPCDataGenerator.cs` (stash choice by day).
- Contract between them: the car prefab carries `StashSpot_Cabin` (a transform on the cabin floor) and an anchor `CloseUp_Cabin`. Lane B codes against those names.
- Tests to update when stash ids change: `Assets/_Project/Editor/ShiftSmokeTest.cs` (its `stashIds` per model).

## Not now
- Body-search booth.
- Sniffer dog (queued earlier).
