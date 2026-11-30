# Toy Factory - blockout

The factory builder, now starting to get its Alice in Wonderland look: conveyors are playing cards that bend out of
the floor and float at 1 m, bobbing gently, then dip back in; the teapot lifts and tips to pour top hats out of its spout, and teacups are the boxes (the hat stays visible
inside). The floor is a chessboard (one square per grid cell), the walls are moss, and every building stands on a
patch of grass that looks painted on (solid in the middle, fading out at the edge). A strip of the same painted grass
runs under every card conveyor. The other machines are still grey boxes.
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
- **Click a machine or belt** to select it: it turns blue and a small menu opens (Upgrades / Turn left / Turn right /
  Move / Sell). The turn buttons keep the menu open, so you can keep turning; click anywhere else to close it.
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
| Grass strip under a conveyor line | `CardRibbon` (texture: `Textures/Grass Strip.png`) |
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

**Speed upgrades** go from the starting value to an extremely fast last level, by the same factor every level
(`Upgrade.Curve`): belts 1 to 6 m/s (8 levels), teapot a hat every 6 s to every 0.4 s (10), automatic boxer a new
cup after 3 s to 0.1 s (6), shredder 1.5 s to 0.1 s per item (5). A maxed teapot makes hats faster than a basic belt
can take the cups away, so it waits (its boxer has no cup ready). The pour and the hat's and cup's flights speed up
with the upgrades. The scanner has no upgrade: every cup spends 1.5 s on its spiral whatever the belt speed, so a
busy line needs a splitter and several scanners. Measured with a maxed teapot and boxer: 0.67 cups/s on a basic belt,
2.17 on a maxed belt, 0.53 through one scanner.

## Adding a toy type

1. Make a toy prefab tagged **Toy** with a `Toy` component.
2. Create a **Toy Factory > Toy Definition** asset: value, weight, prefab, golden material, and its body parts
   (bone names, whether they can go missing, and where their box sits on the toy check screen).
3. Add it to the teapot's (`Toy Chute` prefab) **Toys** list (and set its spawn weight).

## Wonderland models

The FBX models (teapot, teacup, top hat, playing card, splitter, merger, mirror) are in `Models/Wonderland`. The builder
places them with its `Model()` helper (turned, scaled to a size, stood on the floor), so a re-exported model with the
same name is picked up by running the builder again.

- **Splitter and merger** share a little house with a door on every side (`MachineHouse`). The house floats on the
  cards (2.7 m wide, so the doorways are as wide as the cards; it starts just under them and bobs with them), so cups
  ride through it. A door opens when a cup comes in through it or is sent out of it, or a cup on the belt just outside
  is near, and closes when no cup is near. The doors show the card back; the exported door UVs were squashed, so the
  builder saves copies with flat UVs in `Models/Wonderland/Generated`. Each door turns on its hinge (the mesh's pivot).
  - The **splitter** is the Cheshire Cat in pink and purple stripes (`Textures/Cheshire Cat.png`, painted by the
    builder onto the model's own UVs from each spot's position).
  - The **merger** is a wooden clock (`Textures/Clock.png`, painted the same way: wood grain, and an ivory face with a
    gold rim and hour marks on the round flat patch facing +Z). The face looks out of the front, where the cups leave.
    Its real hands start at six o'clock (tea time) and the minute hand ticks on one minute for every cup.
- **Scanner**: a hypnotising purple spiral (a low domed disc, `Hypno Spiral`) floating just above the cards and always
  turning. Each cup hops onto it (starting on the belt before it), spins round once while it's stamped, and hops down
  onto the cards on the far side (driven by how far along the belt the cup is, so queues and stopped belts still work).
  A cup whose toy is stamped reduced or damaged gets a flat turning spiral under it (`Spiral Mark`: orange for reduced,
  red for damaged). Teacups show no other stamp or damage tags (`Box.showTags` off).
- **Shipping point**: the looking-glass, a gold mirror 3 m tall. It turns to face the next cup coming in, and over the last
  1.5 m of belt each cup glides into the glass, shrinks and is gone with a sparkle (the glass lights up). The exported glass faced backwards
  without UVs; the builder saves a turned-round copy with flat UVs and gives it the misty `Looking Glass` texture.

The grass and moss textures (Grass001, Moss004) are in `Textures/Grass` and `Textures/Moss`.

## Sounds

The sounds are in `Assets/Factory/Audio` (copied from `Game Frameworks/Audio`). `FactoryAudio` on the Factory object
plays them; the builder fills in its clips.

| Sound | When |
| --- | --- |
| `ambientSounds` | Loops quietly in the background |
| `playingcard` | One sound for all belts (not one per card), once each time a whole card has come up: a card length plus the gap (2.5 m) at the belt speed, so every 2.5 s at 1 m/s and every 0.42 s at 6 m/s, a little higher when faster; silent when every belt is stopped |
| `doorOpen` / `doorClose` | A splitter or merger door starts to open or close |
| `cupBreak` | A cup gets damaged on the belt (`Box.MarkDamaged`) |
| `mirrorGood` / `mirrorBad` | A cup goes into the looking-glass: good, golden and reduced toys sound good; damaged toys, damaged cups and empty cups sound bad |
| `hatSpawn` | A hat comes out of the teapot's spout (with the pour) |
| `Footsteps/Footstep 01-11` | The 11 steps cut from `walking.mp3`, one per footfall |

`FootstepAudio` on the player plays a random step each time a foot comes down. It watches the humanoid's foot bones,
so the steps keep in time with the walk and sprint animations. The audio listener sits at the player (facing the way
the camera looks), not on the camera high above, so nearby sounds are loudest.

## Unlocks (hidden from the player)

Once at least half of the items in the store have been bought, the earnings per second are snapshotted; after earning
snapshot x 300 more, the next stage of items appears in the store. Right-click the Shop component in Play mode for test
shortcuts (unlock next stage / unlock all / add money).
