# Toy Factory - blockout

Grey-box version of the factory builder: every mechanic works, nothing is designed yet.
Scene: `Assets/Scenes/FactoryBlockout.unity` (first in Build Settings).
Rebuild prefabs + scene: **Tools > Toy Factory > Build Blockout (Prefabs + Scene)** (overwrites `Assets/Factory` and the scene).

## Controls

- **WASD** walk (relative to the camera), **Shift** run. Boxes, toys and belts don't collide with the player.
- **Left click** in the factory (the hint at the bottom says what a click will do):
  - empty hands: pick up a toy or box, take a box from the pile, or pull a lever
  - holding a toy: click an empty box to put the toy in (a "toy check" screen shows its body parts while you carry it)
  - holding a box: click a conveyor belt to put it on there (an empty box closes on the belt: shipping it costs 20 satisfaction)
  - holding anything: click the shredder to shred it, or the floor to put it down
- **Click a machine or belt**: a small menu with Upgrades / Move / Sell. **Press and drag** it to move it straight away.
- **Right click**: put down what you're holding.
- Building: pick an item in the **Store** tab (only what you can afford), then click (conveyor: click and drag) in the
  factory. **R** turns it, **right click / Esc** stops. Placing it somewhere it can't go stops building.
- The sidebar folds away with the **<** button. Money, earnings and satisfaction are at the top.

## How it fits together

| Mechanic | Where |
|---|---|
| Grid, halls (start hall + expansion) | `FactoryGrid` |
| Money, total earned, earnings/second, customer satisfaction, sale prices | `Economy` |
| Store items, prices, hidden unlock stages | `Shop` (Unlock Stage per item: 0 = at the start, same stage = unlocked together) |
| Placing and moving things | `BuildController` |
| Upgrades (shared by every component of the same type) | `FactoryComponent` / `UpgradeGroups` |
| Conveyor tiles, lines, levers (one per connected network), moving boxes, damage check every 10 s | `ConveyorTile`, `ConveyorLine`, `ConveyorLever`, `ConveyorSystem` |
| Splitter, merger, scanner, sorter (on a straight belt) | `Splitter`, `Merger`, `Scanner`, `Sorter` |
| Chute + bin, automatic boxer, shipping point, shredder, box pile | `FactoryChute`, `ChuteBin`, `AutoBoxer`, `ShippingPoint`, `ShredderMachine`, `BoxPile` |
| Toy types (value, weight, damaged parts) and qualities | `ToyDefinition` (asset per toy type), `Toy` |
| Camera (top-down, stops at the walls, tilts/turns with the player) | `FactoryCamera` |
| Sidebar UI (stats, satisfaction, Store, Upgrades, sorter settings) | `FactoryUI` |
| What the factory starts with | `FactoryStart` |

Most numbers (prices, chances, speeds, satisfaction amounts) are in the Inspector on these components.

## Adding a toy type

1. Make a toy prefab tagged **Toy** with a `Toy` component.
2. Create a **Toy Factory > Toy Definition** asset: value, weight, prefab, golden material, and its body parts
   (bone names, whether they can go missing, and where their box sits on the toy check screen).
3. Add it to the chute prefab's **Toys** list (and set its spawn weight).

## Unlocks (hidden from the player)

Once at least half of the items in the store have been bought, the earnings per second are snapshotted; after earning
snapshot x 300 more, the next stage of items appears in the store. Right-click the Shop component in Play mode for test
shortcuts (unlock next stage / unlock all / add money).
