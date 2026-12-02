# Tutorial System Plan — Junk Cyclone Crisis (`TheLastEmpire`)

Master design plan and implementation blueprint for the interactive new-player Tutorial system backed by [tutorial_steps.json](../Assets/Resources/Tutorial/tutorial_steps.json).

---

## 1. Design Goals & Principles

- **First-Launch Prompt via `NotificationHUD`:**
  - When the game boots into `MainMenu` and finishes `AddressableManager` asset preloading (or immediately in Editor), the game checks `PlayerPrefs` (`TLE_Tutorial_Completed` / `TLE_Tutorial_Skipped`).
  - If the player has **not** completed or skipped the tutorial yet, `NotificationHUD.ShowConfirm` asks whether to **PLAY** the tutorial or **SKIP** it:
    - **PLAY** -> Launches `Gameplay_3D` with the interactive Tutorial active (`PendingAutoStartTutorial = true`).
    - **SKIP** -> Saves `TLE_Tutorial_Skipped = 1` in `PlayerPrefs`, closes the modal, and lets the player stay in `MainMenu` immediately.
- **Learn by Doing (Non-Blocking):** Players complete real in-world actions (move, dash, shoot, reload, interact, travel) instead of reading walls of modal text.
- **Safe-Zone First:** Phases 1–2 (`tut_01` – `tut_06`) execute inside the starting Safe Zone node (where Merchant Zack stands ready) so players learn core controls without getting attacked mid-prompt.
- **Data-Driven via JSON:** All step copy, keybindings, triggers, targets, and semantic UI highlight keys live in `Assets/Resources/Tutorial/tutorial_steps.json` (loadable with `Resources.Load<TextAsset>("Tutorial/tutorial_steps")` and Unity's built-in `JsonUtility.FromJson`).
- **Out-of-Order Friendly:** If a player already performed a menu/travel action before reaching its step (e.g., opened Inventory, Crafting, Weapon Upgrade, or crossed a portal early), `TutorialManager` remembers those completed actions and auto-advances without soft-locking.
- **Separate Optional Tip Card:** Contextual optional steps (`tut_09_building_interiors`, `tut_12_weather_daynight`, `tut_13_coop_revive`) display on a separate compact Tip Toast with a `[GOT IT]` button (and 12s auto-dismiss for acknowledgement tips) so they never overwrite or block the active main step.
- **Co-op Safe (Zero Desync / Zero Pause):**
  - Tutorial tracking and UI are strictly **local-player-only** (`!player.IsRemotePlayer`).
  - Never sets `Time.timeScale = 0f`.
  - Step `tut_13_coop_revive` is flagged `"coopOnly": true` and only triggers in Multiplayer sessions (`EmpireNetworkManager.IsMultiplayer`).
- **TMP Font Safety:** All in-game tutorial UI strings use clean ASCII Latin characters (no emojis or unsupported symbols) so `Teko` and `Bungee` TMP SDF fonts render cleanly.
- **Skip & Replay Support:** Players can skip from the first-launch `NotificationHUD` prompt or via the `[SKIP]` button on `TutorialHUD` (confirmed via `NotificationHUD`), and can replay/reset from Settings (`SettingManager`).

---

## 2. Tutorial Curriculum (4 Phases / 13 Steps)

### Phase 1: Core Controls in Safe Zone (`tut_01` – `tut_04`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | `tut_01_move_aim` | MOVE AND AIM | `W`, `A`, `S`, `D`, `Mouse` | `OnGameplayStart` | `PlayerMovedDistance` | `6` units |
| 2 | `tut_02_dash_roll` | DODGE ROLL (I-FRAMES) | `Space` | `OnPreviousStepCompleted` | `PlayerDashed` | `1` |
| 3 | `tut_03_shift_ability` | OPERATIVE SKILL | `Shift` | `OnPreviousStepCompleted` | `PlayerUsedShiftAbility` | `1` |
| 4 | `tut_04_weapons_combat` | SHOOT AND RELOAD | `LMB`, `R`, `1-5`, `Scroll`, `X` | `OnPreviousStepCompleted` | `PlayerFiredAndReloaded` | `1` |

*(Note on `tut_04_weapons_combat`: `TutorialManager` tracks `PlayerFiredWeapon` + `PlayerReloadedWeapon` independently, and also accepts 2 melee swings if the player is holding a melee weapon, preventing any soft-lock.)*

### Phase 2: Safe Zone NPC & Survival Basics (`tut_05` – `tut_06`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 5 | `tut_05_npc_shop_talk` | NPC SHOP AND DIALOGUE | `E`, `Q` | `OnPreviousStepCompleted` | `PlayerInteractedWithNPC` | `1` |
| 6 | `tut_06_inventory_survival` | INVENTORY AND SURVIVAL | `I` | `OnPreviousStepCompleted` | `PlayerOpenedInventory` | `1` |

### Phase 3: Exploration, Combat, Loot & Interiors (`tut_07` – `tut_09`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 7 | `tut_07_map_travel` | EXPLORE WORLD NODES | `W`, `A`, `S`, `D`, `E` | `OnPreviousStepCompleted` | `PlayerChangedStage` | `1` |
| 8 | `tut_08_defeat_enemies` | CLEAR HOSTILES AND LOOT | `LMB`, `E` | `OnPreviousStepCompleted` | `PlayerDefeatedEnemy` | `3` |
| 9 | `tut_09_building_interiors` | ENTER BUILDINGS AND SHELTER *(Optional)* | `E` | `OnNearEnterableBuilding` | `PlayerEnteredInterior` | `1` |

### Phase 4: Crafting, Artifacts, Weather & Co-op (`tut_10` – `tut_13`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 10 | `tut_10_craft_and_build` | CRAFTING AND BASE BUILDING | `C` | `OnPreviousStepCompleted` | `PlayerOpenedCrafting` | `1` |
| 11 | `tut_11_weapon_artifacts` | WEAPON ARTIFACTS AND RMB SKILL | `U`, `RMB` | `OnPreviousStepCompleted` | `PlayerOpenedWeaponUpgrade` | `1` |
| 12 | `tut_12_weather_daynight` | WEATHER AND NIGHT HAZARDS *(Optional)* | `E`, `C` | `OnWeatherOrNightStarted` | `TutorialAcknowledged` | `1` |
| 13 | `tut_13_coop_revive` | CO-OP DOWNED AND REVIVE *(Co-op Only)* | `Hold E` | `OnCoopMatchStarted` | `TutorialAcknowledged` | `1` |

---

## 3. JSON Data Contract (`Assets/Resources/Tutorial/tutorial_steps.json`)

Deserialized directly via `UnityEngine.JsonUtility`:

```csharp
[System.Serializable]
public class TutorialConfig
{
    public string version;
    public string gameTitle;
    public string defaultLanguage;
    public bool allowSkip;
    public bool autoStartOnNewGame;
    public TutorialStepData[] steps;
}

[System.Serializable]
public class TutorialStepData
{
    public string id;
    public int order;
    public string category;          // movement | combat | npc | survival | exploration | crafting | progression | coop
    public string title;
    public string description;
    public string hintText;
    public string[] keyBindings;
    public string triggerCondition;  // OnGameplayStart | OnPreviousStepCompleted | OnNearEnterableBuilding | OnWeatherOrNightStarted | OnCoopMatchStarted
    public string completionEvent;
    public int targetCount;
    public string highlightUiTarget; // Semantic key: shift_ability | ammo | shop_hud | inventory_btn | minimap | craft_btn | upgrade_btn | weather | party_hud
    public bool showInSafeZone;
    public bool isOptional;
    public bool coopOnly;
}
```

---

## 4. Runtime Architecture & Event Hooks

1. **`TutorialManager` (`Assets/Scripts/Runtime/Managers/TutorialManager.cs`, local-only):**
   - Persists completion/skip flags in `PlayerPrefs` (`TLE_Tutorial_Completed`, `TLE_Tutorial_Skipped`, `TLE_Tutorial_Step_<id>`).
   - Provides `ShouldPromptFirstLaunchTutorial`, `StartTutorialSession()`, `MarkSkipped()`, `ResetTutorialProgress()`, and `NotifyEvent(string eventName, int amount = 1)`.
   - Loads `Resources.Load<TextAsset>("Tutorial/tutorial_steps")` on `Gameplay_3D` entry and tracks sequential required steps + independent contextual optional tips + retroactive action memory.
   - Polls local player movement distance, nearby enterable building door (`OnNearEnterableBuilding`), and active storm/nightfall (`OnWeatherOrNightStarted`) cleanly without per-frame allocations.
2. **`TutorialHUD` (`Assets/Scripts/Runtime/UI/TutorialHUD.cs`):**
   - Non-blocking top-center/left tracker card displaying step index (`STEP 1 / 10`), `title`, `description`/`hintText`, progress (`0 / 3`), keycap badges, and `[SKIP]` button (with `NotificationHUD.ShowConfirm`).
   - Separate compact Optional Tip card with `[GOT IT]` button + 12s auto-dismiss for contextual tips (`tut_09`, `tut_12`, `tut_13`).
   - Pulsing golden highlight frame resolved via semantic `highlightUiTarget` keys (`HUDNavigationManager`, `MinimapUI`, `PlayerHUD`).
3. **`MainMenuManager` First-Launch Prompt:**
   - Right after `AddressableManager` preloading finishes (and immediately on `MainMenu.Start` in Editor), checks `TutorialManager.ShouldPromptFirstLaunchTutorial`.
   - Prompts via `NotificationHUD.ShowConfirm("TUTORIAL", ..., yesLabel: "PLAY", noLabel: "SKIP")`.
4. **Gameplay System Hooks:**
   - `PlayerController`: `PlayerDashed`, `PlayerUsedShiftAbility`, `PlayerFiredWeapon`, `PlayerReloadedWeapon`, `PlayerMeleeAttacked` (strictly `!IsRemotePlayer`).
   - `NPCController`: `PlayerInteractedWithNPC` on `Interact()` (Shop) and `Talk()` (Dialogue).
   - `HUDNavigationManager`: `PlayerOpenedInventory` (`I`), `PlayerOpenedCrafting` (`C`), `PlayerOpenedWeaponUpgrade` (`U`).
   - `WorldMapManager`: `OnStageChanged` (after first stage entry) -> `PlayerChangedStage`.
   - `GameManager`: `RegisterEnemyKilled()` -> `PlayerDefeatedEnemy`.
   - `BuildingInteriorManager`: `EnterBuilding(...)` -> `PlayerEnteredInterior`.
   - `WeatherManager` / `DayNightManager`: storm or nightfall -> `OnWeatherOrNightStarted`.
   - `EmpireNetworkManager`: `IsMultiplayer` on gameplay load -> `OnCoopMatchStarted`.

---

## 5. Verification Checklist

- [x] First-launch prompt in `MainMenu` after `LoadAssets` finishes: checks `PlayerPrefs`; `SKIP` saves skip and stays in `MainMenu`; `PLAY` launches `Gameplay_3D` tutorial.
- [x] Solo mode: All required steps (`tut_01` – `tut_08`, `tut_10`, `tut_11`) complete cleanly (including out-of-order memory) and persist in `PlayerPrefs`.
- [x] Optional contextual tips (`tut_09`, `tut_12`, `tut_13`) render on a separate Tip Toast with `[GOT IT]` without blocking the main step.
- [x] Co-op mode: Remote player actions never advance local player's tutorial; `tut_13_coop_revive` shows only in Multiplayer; never modifies `Time.timeScale`.
- [x] Win64 Roslyn compile check with 0 errors.
