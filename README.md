# Squad Runner

A 3D squad-based runner and boss-battle game built in **Unity 6.3 LTS (`6000.3.9f1`)** with **URP**, targeting **Android (ARM64, IL2CPP)**.

---

## Overview

In **Squad Runner**, you lead a growing squad of runners down obstacle tracks, choose optimal math gates to multiply or grow your numbers, dodge explosive hazards and patrolling barriers, collect coins, upgrade squad attributes in the shop, and fight multi-stage enemy waves, elites, mini-bosses, and level-ending bosses across **8 playable levels**.

---

## Gameplay Description

- Tap anywhere on the track HUD to start a run from the idle **Waiting** state.
- Drag horizontally across the screen to steer your squad smoothly within the track lanes (`[-4, +4]`).
- Pass through paired **math gates** (`+5`, `−3`, `−5`, `×2`, `×5`) — activating one gate automatically disables its sibling gate in the pair.
- Avoid direct collisions with **TNT explosive barrels** and **moving barriers**; direct leader impact triggers an immediate **Game Over**, while living followers protect the leader during enemy and boss combat.
- Collect coin clusters along the track, spend saved coins in the **Upgrade Shop**, and defeat each level's **Final Boss** in front of the castle to unlock subsequent levels and earn 1–3 star ratings.

---

## Main Features

- **8 Progressive Levels:**
  - **Level 1:** Hand-crafted introductory track (`Assets/Scenes/level one.unity`).
  - **Levels 2–8:** Data-driven procedural track generation (`LevelGenerator` + `LevelData` ScriptableObjects in `Assets/Scenes/ProceduralGameplay.unity`).
- **Squad Formation & Object Pooling:** Dynamic multi-row/column formation (`SquadManager`, `SquadMemberFollower`) with pooled follower reuse and combat damage redirection protecting the leader until followers are eliminated.
- **Enemy Waves & Boss Encounters:** Normal enemy squads, Elite enemies, Mini-Bosses, and Final Bosses (`BossCombat`, `EnemySpawner`, `BossSpawner`) with live HUD and overhead health bars (`BossHealthUI`, `PlayerHealthUI`).
- **Coins, Rewards & Persistent Progression:** Collectible spinning/floating coins (`CoinPickup`, `CoinCluster`) with pooled pickup VFX/SFX, live `CoinHUD` popups, star evaluation (`RewardManager`), and JSON + `PlayerPrefs` save persistence (`SaveManager`).
- **Upgrade Shop UI:** Four persistent upgrades managed by `UpgradeManager` and `UpgradeShopController`:
  - `StartingSquadCount`
  - `MemberHealth`
  - `SquadDamage`
  - `AttackSpeed`
- **Mobile UI & Android Performance Optimization:** Portrait UI fitted inside display cutouts via `SafeAreaFitter`, screen-width-normalized drag controls (`MobileDragController`), `60` FPS Android target initialization (`FrameRateInitializer`), URP Mobile shadows (`Mobile_RPAsset`), GPU instancing on repeated static mesh materials, and zero-allocation squad overlap checks.

---

## Controls

- **Android Touchscreen:** Touch and drag left/right anywhere on the screen during a run to steer the squad horizontally; release to hold lane position.
- **Unity Editor:** Click to start (`Tap to Play`), then click and drag left/right with the mouse to steer.

---

## Technologies Used

- **Engine:** Unity `6.3 LTS (6000.3.9f1)`
- **Language:** C# (`.NET Standard 2.0`)
- **Render Pipeline:** Universal Render Pipeline (`URP 17.3.0`)
- **UI & Input:** Unity UI (`uGUI`), TextMeshPro, Unity Input System (`1.18.0`)
- **Target Platform:** Android (`ARM64` only, `IL2CPP`, Minimum API `25` / Target API `36`, Portrait, `ASTC`)

---

## Screenshots

| Main Menu | Gameplay (Level 5) | Gameplay (Level 8) | Victory Screen |
| :---: | :---: | :---: | :---: |
| ![Main Menu](docs/screenshots/main_menu.png) | ![Level 5 Gameplay](docs/screenshots/gameplay_level5.png) | ![Level 8 Gameplay](docs/screenshots/gameplay_level8.png) | ![Victory Screen](docs/screenshots/victory_screen.png) |

---

## Gameplay Video

*Gameplay video coming soon — placeholder section (`v0.1.0`).*

---

## Installation Instructions

### Android APK (`v0.1.0`, ARM64)
1. Download `SquadRunner_v0.1.0_ARM64.apk` (from the [itch.io release page](https://bhanuprasad620.itch.io/squad-runner)).
2. On your Android device (Android `7.1` / API `25` or newer, ARM64), open the downloaded `.apk` file.
3. If prompted, allow **Install unknown apps** for your browser or file manager.
4. Complete installation and launch **Squad Runner** in portrait mode.

### Opening the Source Project in Unity
1. Install **Unity `6000.3.9f1` (Unity 6.3 LTS)** with **Android Build Support (SDK, NDK & OpenJDK)**.
2. Clone this repository and open the root folder in Unity Hub.
3. Open `Assets/Scenes/MainMenu.unity` and press **Play** (Editor mouse drag works out of the box), or build an APK via **File → Build Profiles**.

---

## Project Structure

```text
Squad-Runner/
├── Assets/
│   ├── Low Poly Casual Action - Starter kit/  # Base character/prop meshes & materials
│   ├── Materials/                             # URP materials (characters, coins, track)
│   ├── Scenes/                                # MainMenu, level one, ProceduralGameplay
│   ├── Settings/                              # URP assets (Mobile_RPAsset, PC_RPAsset) & LevelData assets
│   ├── UI/                                    # UI icons, sprites, and theme configuration
│   ├── prefabs/                               # Squad, enemies, bosses, gates, coins, hazards, UI modals
│   ├── script/                                # 37 C# gameplay, UI, progression, and optimization scripts
│   └── vfx/                                   # Particle effects and materials
├── Packages/                                  # Unity package manifest & lockfile
├── ProjectSettings/                           # Build, player, input, quality, and graphics configuration
├── docs/screenshots/                          # In-game UI and level screenshots
├── .gitignore
└── README.md
```

---

## Developer Credits

- **Developer:** Bhanu Prasad Golla (`com.bhanuprasadgolla.squadrunner`)
- **Version:** `0.1.0`
