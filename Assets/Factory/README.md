# Toy Factory - blockout

The factory builder, now starting to get its Alice in Wonderland look: conveyors are playing cards that bend out of
and back into the floor, the teapot pours top hats out of its spout, and teacups are the boxes (the hat stays visible
inside). The floor is a chessboard (one square per grid cell), the walls are moss, and every building stands on a
ragged little patch of grass. The other machines are still grey boxes.
Scene: `Assets/Scenes/FactoryBlockout.unity` (first in Build Settings).
Rebuild prefabs + scene: **Tools > Toy Factory > Build Blockout (Prefabs + Scene)** (overwrites `Assets/Factory` and the scene).

## Controls

- **WASD** walk (relative to the camera), **Shift** run. Teacups and hats don't collide with the player, but the card
  conveyors do: walk round them.
- **Left click** in the factory (the hint at the bottom says what a click will do):
  - empty hands: pick up a hat or teacup, take a teacup from the pile, or pull a lever
  - holding a hat: click an empty teacup to put it in (a "toy check" screen shows its parts while you carry it)
  - holding a teacup: click the cards of a conveyor to put it on there (shipping an empty cup costs 20 satisfaction)
  - holding anything: click the shredder to shred it, or the floor to put it down
- **Click a machine or belt** to select it: it turns blue and a small menu opens (Upgrades / Rotate / Move / Sell).
  Once it's selected, **press and drag** it to move it. Connected belts are selected and moved together.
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
| Grass patch under a building (random shape, turn and size) | `GrassPatch` (shapes: `Textures/Grass Patch 1-3.png`, made by the builder from the grass texture) |
| The playing cards that draw each conveyor line | `CardRibbon` (card pictures: `Textures/Playing Cards`, packed into `Textures/Card Atlas.png` by the builder) |
| Splitter, merger, scanner, sorter (on a straight belt) | `Splitter`, `Merger`, `Scanner`, `Sorter` |
| Teapot + bin, automatic boxer (teacup on a saucer), shipping point, shredder, teacup pile | `FactoryChute`, `ChuteBin`, `AutoBoxer`, `ShippingPoint`, `ShredderMachine`, `BoxPile` |
| A hat sliding out of the spout and growing | `SpoutLaunch` |
| Teacup = box (shows the toy inside) | `Box` (Contents Anchor) |
| Magic sparkles | `MagicFx` |
| Toy types (value, weight, damaged parts) and qualities | `ToyDefinition` (asset per toy type), `Toy` |
| Camera (top-down, stops at the walls, tilts/turns with the player) | `FactoryCamera` |
| Sidebar UI (stats, satisfaction, Store, Upgrades, sorter settings) | `FactoryUI` |
| What the factory starts with | `FactoryStart` |

Most numbers (prices, chances, speeds, satisfaction amounts) are in the Inspector on these components.

## Adding a toy type

1. Make a toy prefab tagged **Toy** with a `Toy` component.
2. Create a **Toy Factory > Toy Definition** asset: value, weight, prefab, golden material, and its body parts
   (bone names, whether they can go missing, and where their box sits on the toy check screen).
3. Add it to the teapot's (`Toy Chute` prefab) **Toys** list (and set its spawn weight).

## Wonderland models

The FBX models (teapot, teacup, top hat, playing card) are in `Models/Wonderland`. The builder places them with its
`Model()` helper (turned, scaled to a size, stood on the floor), so a re-exported model with the same name is picked up
by running the builder again. The grass and moss textures (Grass001, Moss004) are in `Textures/Grass` and
`Textures/Moss`.

## Unlocks (hidden from the player)

Once at least half of the items in the store have been bought, the earnings per second are snapshotted; after earning
snapshot x 300 more, the next stage of items appears in the store. Right-click the Shop component in Play mode for test
shortcuts (unlock next stage / unlock all / add money).
