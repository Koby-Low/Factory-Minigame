# Wonderland Toy Factory

A top-down factory game in an Alice in Wonderland style. A teapot pours top hats; you (or an automatic boxer) put
them in teacups; belts of playing cards carry the cups through the Cheshire Cat splitter, the clock merger and the
hypnotising sorter to the looking-glass, where they're sold. Grow the factory with the money, and keep the customers
happy: discounted hats must go through a sorter (it stamps them), damaged hats and empty cups make them unhappy.

Scenes (in Build Settings order): `Assets/Scenes/MainMenu.unity`, `Credits.unity`, `Game.unity`.
The game starts in **MainMenu** (Start, Credits, Quit). Pressing Play in the editor also starts there, whichever scene
is open (`Scripts/Editor/StartFromMainMenu.cs`). A game begins with a short How to play screen (the goal and the
controls) and waits until you click Start. The game is endless: Pause > **End game** shows the score and stats, then
**Back to main menu**; quitting the game is done from the main menu.

## Controls

| Input | Does |
|---|---|
| WASD / arrows | walk (relative to the camera) |
| Shift | run |
| Space | jump (over a belt, for example) |
| Left click | pick up / use / place (the hint at the bottom says what a click does) |
| Right click | put down what you hold, or stop building |
| R | turn what you're building or moving |
| Esc / P | pause |

- Empty hands: click a hat or teacup to pick it up, the teacup pile for a new cup, or a machine or belt to select it
  (it turns blue and its menu opens: Upgrades, Move, Turn left/right, Sell). Press and drag a selected thing to move it.
- Holding a hat: click an empty teacup (or drop the hat into it). Holding a teacup: click a belt to put it on.
- Holding anything: click (or drop it onto) the shredder to shred it.
- **Store** (bottom left): buy machines and belts, then click in the factory to place them (belts: click and drag).
  Everything is in the store from the start, cheapest first; what you can't afford yet is grey.
  The **Upgrades** tab upgrades every machine of a kind at once, and the teapot's **Hat value** makes every hat
  sell for more (+25% of its 10 € per level, up to x3.5).

## Score

The score is all the money earned by selling cups (`Economy.Score` = `TotalEarned`); the best score is saved
(PlayerPrefs) and shown in the main menu and the end screen. Customer satisfaction (the meter and level at the top)
multiplies what every sale earns: good and golden hats raise it, damaged hats, discounted hats that didn't go
through a sorter, and empty cups lower it.

## Unity systems used

| System | Where |
|---|---|
| Cinemachine | `Game` scene: *Factory Camera* (CinemachineCamera with Follow + Rotation Composer + Confiner 3D on *Camera Bounds*); the Main Camera has a CinemachineBrain |
| Input System | `Factory/Input/FactoryControls.inputactions`; the Player's **Player Input** component sends Unity Events to `PlayerController` (Move, Sprint, Jump), `PlayerHands` (Point, Click, Drop) and `BuildController` (Point, Click, Drop, Turn); `PauseController` uses the Pause action (InputActionReference) |
| UI Toolkit | `Factory/UI`: `MainMenu.uxml`, `Credits.uxml`, `Game.uxml` (HUD, store, machine menu, pause menu, end screen), `StoreCard.uxml`, `UpgradeRow.uxml`, styled by `Wonderland.uss`; scripts in `Scripts/Factory/UI` |
| Animator state machines | `Factory/Animation`: `Player.controller` (Locomotion blend tree, Jump, Grab, Build), `Teapot.controller` (Idle, Pour), `Machine Door.controller` (Closed, Open) |
| Scoring | `Economy` (score, high score, stats), `EndScreen` |
| Triggers and collisions | teacup catch trigger (`Box.OnTriggerStay`), shredder drop trigger (`ShredderMachine.OnTriggerEnter`), ground check (`PlayerController.OnCollisionStay`), belts block the player (deck colliders), hats and cups fall with physics |
| Sound | `FactoryAudio` (ambient, cards, doors, mirror, hat), `FootstepAudio` (steps on each footfall) |

## Where things are

| Mechanic | Script |
|---|---|
| Grid (one hall of 16 x 12 cells) | `FactoryGrid` |
| Money, satisfaction, sale prices, score and stats | `Economy` |
| Store items and prices | `Shop` |
| Placing, moving and turning things | `BuildController` |
| Upgrades (shared by every component of the same kind) | `FactoryComponent` (`Upgrade`, `UpgradeGroups`) |
| Belts: tiles, lines, moving cups | `ConveyorTile`, `ConveyorLine`, `ConveyorItem`, `ConveyorSystem` |
| The playing cards that draw each belt (a LineRenderer with a sliding card texture) | `CardRibbon` |
| Splitter, merger, sorter (checks and stamps each hat, then sorts it) | `Splitter`, `Merger`, `Sorter`, base `ConveyorMachine`; the doors: `MachineHouse` |
| Teapot + bin, automatic boxer, looking-glass, shredder, teacup pile | `FactoryChute`, `ChuteBin`, `AutoBoxer`, `ShippingPoint`, `ShredderMachine`, `BoxPile` |
| A hat coming out of the spout | `SpoutLaunch` |
| Teacups and hats | `Box`, `Toy`, `ToyDefinition` (one asset: `Toys/Top Hat.asset`) |
| Sparkles | `MagicFx` (prefabs in `Prefabs/Sparkles`) |
| Player movement and animations, mouse actions | `PlayerController`, `PlayerHands` |
| What the factory starts with | `FactoryStart` |

Most numbers (prices, chances, speeds) are in the Inspector on these components.

**Speed upgrades** go from the starting value to an extremely fast last level by the same factor every level
(`Upgrade.Curve`): belts 1 to 6 m/s, teapot a hat every 6 s to every 0.4 s, automatic boxer 3 s to 0.1 s, shredder
1.5 s to 0.1 s. A maxed teapot makes hats faster than a basic belt can carry them, so it waits. The sorter can't be
upgraded: every cup spends 1.5 s on it, so a busy line needs a splitter and several sorters.

## Assets

- Models in `Models/Wonderland` (teapot, teacup, top hat, playing card, splitter, merger, mirror, the tree shredder)
  are our own. The shredder uses two plain materials (`Shredder Wood`, `Shredder Inside`). The sorter is the spiral
  built in Unity; the teapot's bin is still a grey placeholder.
- `Textures/Playing Cards` (card faces; `Textures/Card Strip.png`, the belts' eight cards in a row, is made from them), `Textures/Moss` (walls), `Audio` (sounds), `UI/Icons` (from the Figma design).
  Every external asset is listed in the Credits screen (`UI/Credits.uxml`); fill in the sources marked [ ].
- `Kevin Iglesias` (animations) is an Asset Store pack. The player is the lumberjack in `Assets/Lumberjack` (imported as a
  Humanoid so the animations fit; the hatchet in that folder isn't used).

The game used to be generated by an editor script (FactoryBlockoutBuilder). That script is gone: the prefabs and
scenes are normal assets now, edited in the editor.
