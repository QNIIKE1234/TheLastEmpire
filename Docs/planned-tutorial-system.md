# Tutorial System Plan — Junk Cyclone Crisis (`TheLastEmpire`)

Master design plan and implementation blueprint for the interactive new-player Tutorial system backed by [tutorial_steps.json](../Assets/Resources/Tutorial/tutorial_steps.json).

---

## 1. Design Goals & Principles

- **Learn by Doing (Non-Blocking):** Players complete real in-world actions (move, dash, shoot, reload, interact, travel) instead of reading walls of modal text.
- **Safe-Zone First:** Phases 1–2 (`tut_01` – `tut_06`) execute inside the starting **3x3 Survivor Camp** safe zone so players learn controls without getting killed mid-prompt.
- **Data-Driven via JSON:** All step copy, keybindings, triggers, targets, and UI highlight paths live in `Assets/Resources/Tutorial/tutorial_steps.json` (loadable with `Resources.Load<TextAsset>("Tutorial/tutorial_steps")` and Unity's built-in `JsonUtility.FromJson`).
- **Co-op Safe (Zero Desync / Zero Pause):**
  - Tutorial UI is strictly **local-player-only** (`!player.IsRemotePlayer`).
  - Never sets `Time.timeScale = 0f` in Online Co-op.
  - Step `tut_13_coop_revive` is flagged `"coopOnly": true` and only triggers in Multiplayer sessions (`EmpireNetworkManager.IsMultiplayer`).
- **TMP Font Safety:** All in-game tutorial UI strings in `tutorial_steps.json` use clean ASCII / UTF-8 Latin characters (no emojis or special Unicode symbols) so `Teko` and `Bungee` TMP SDF fonts render cleanly with zero missing-glyph boxes.
- **Skip & Replay Support:** Players can skip the tutorial at any time (`allowSkip: true`) and replay/reset it from Settings (`ESC`).

---

## 2. Tutorial Curriculum (4 Phases / 13 Steps)

### Phase 1: Core Controls in Safe Zone (`tut_01` – `tut_04`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | `tut_01_move_aim` | MOVE AND AIM | `W`, `A`, `S`, `D`, `Mouse` | `OnGameplayStart` | `PlayerMovedDistance` | `6` units |
| 2 | `tut_02_dash_roll` | DODGE ROLL | `Space` | `OnPreviousStepCompleted` | `PlayerDashed` | `1` |
| 3 | `tut_03_shift_ability` | OPERATIVE SKILL | `Shift` | `OnPreviousStepCompleted` | `PlayerUsedShiftAbility` | `1` |
| 4 | `tut_04_weapons_combat` | SHOOT AND RELOAD | `LMB`, `R`, `1-5`, `Scroll`, `X` | `OnPreviousStepCompleted` | `PlayerFiredAndReloaded` | `1` |

### Phase 2: Survivor Camp NPCs & Survival Basics (`tut_05` – `tut_06`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 5 | `tut_05_npc_shop_talk` | NPC SHOP AND DIALOGUE | `E` (Shop), `Q` (Talk) | `OnPreviousStepCompleted` | `PlayerInteractedWithNPC` | `1` |
| 6 | `tut_06_inventory_survival` | INVENTORY AND SURVIVAL | `I` | `OnPreviousStepCompleted` | `PlayerOpenedInventory` | `1` |

### Phase 3: Exploration, Combat, Loot & Interiors (`tut_07` – `tut_09`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 7 | `tut_07_map_travel` | EXPLORE WORLD NODES | `W`, `A`, `S`, `D` | `OnPreviousStepCompleted` | `PlayerChangedStage` | `1` |
| 8 | `tut_08_defeat_enemies` | CLEAR HOSTILES AND LOOT | `LMB`, `E` | `OnPreviousStepCompleted` | `PlayerDefeatedEnemy` | `3` |
| 9 | `tut_09_building_interiors` | ENTER BUILDINGS AND SHELTER *(Optional)* | `E` | `OnNearEnterableBuilding` | `PlayerEnteredInterior` | `1` |

### Phase 4: Crafting, Artifacts, Weather & Co-op (`tut_10` – `tut_13`)
| Order | Step ID | Title | Keybindings | Trigger | Completion Event | Target |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 10 | `tut_10_craft_and_build` | CRAFTING AND BASE BUILDING | `C` | `OnPreviousStepCompleted` | `PlayerOpenedCrafting` | `1` |
| 11 | `tut_11_weapon_artifacts` | WEAPON ARTIFACTS AND RMB SKILL | `U`, `RMB` | `OnPreviousStepCompleted` | `PlayerOpenedWeaponUpgrade` | `1` |
| 12 | `tut_12_weather_daynight` | WEATHER AND NIGHT HAZARDS *(Optional)* | `E`, `C` | `OnWeatherOrNightStarted` | `TutorialAcknowledged` | `1` |
| 13 | `tut_13_coop_revive` | CO-OP DOWNED AND REVIVE *(Co-op Only)* | Hold `E` (3s) | `OnCoopMatchStarted` | `TutorialAcknowledged` | `1` |

---

## 3. JSON Data Contract (`Assets/Resources/Tutorial/tutorial_steps.json`)

The JSON is structured for direct deserialization via `UnityEngine.JsonUtility`:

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
    public string highlightUiTarget; // GameUI_Canvas child path for optional UI highlight ring
    public bool showInSafeZone;
    public bool isOptional;
    public bool coopOnly;
}
```

---

## 4. Planned Runtime Architecture & Event Hooks

1. **`TutorialManager` (Singleton MonoBehaviour, local-only):**
   - Loads `Resources.Load<TextAsset>("Tutorial/tutorial_steps")` on `Gameplay_3D` start.
   - Tracks current sequential step index + independent contextual optional steps (`tut_09_building_interiors`, `tut_12_weather_daynight`, `tut_13_coop_revive`).
   - Persists completion flags per step in `PlayerPrefs` (e.g., `TLE_Tutorial_Completed`, `TLE_Tutorial_Step_<id>`).
2. **`TutorialHUD` (Top-Center / Left Non-Blocking Tracker Card):**
   - Displays active step `title`, concise `hintText`, progress counter (`0 / 3`), keycap badges (`keyBindings`), and a `Skip Tutorial` button.
   - Optionally pulses a highlight frame over `highlightUiTarget` inside `GameUI_Canvas`.
3. **Gameplay System Hooks (Zero coupling via static events / `TutorialManager.NotifyEvent(string eventName, int amount = 1)`):**
   - `PlayerController`: distance moved, `DashRoll`, `ShiftAbility`, weapon fire + reload.
   - `NPCController`: `Interact()` (Shop) and `Talk()` (Dialogue).
   - `HUDNavigationManager`: Inventory (`I`), Crafting/Building (`C`), Weapon Upgrade (`U`).
   - `WorldMapManager`: `OnStageChanged` -> `PlayerChangedStage`.
   - `GameManager`: `RegisterEnemyKilled()` -> `PlayerDefeatedEnemy`.
   - `BuildingInteriorManager`: `EnterInterior()` -> `PlayerEnteredInterior`.
   - `WeatherManager` / `DayNightManager`: first storm or nightfall -> triggers `tut_12_weather_daynight`.
   - `EmpireNetworkManager`: `IsMultiplayer` on gameplay load -> triggers `tut_13_coop_revive`.

---

## 5. Verification Checklist (When Implementing Runtime Scripts)

- [ ] Solo mode: All required steps (`tut_01` – `tut_08`, `tut_10`, `tut_11`) complete in order and persist across scene reloads.
- [ ] Optional contextual steps (`tut_09`, `tut_12`) trigger once when approaching a building door or experiencing first storm/nightfall.
- [ ] Co-op mode: Remote player actions never advance local player's tutorial; `tut_13_coop_revive` shows only in Multiplayer; game never pauses `Time.timeScale`.
- [ ] Skip & Reset: Skipping hides the tracker cleanly; resetting from Settings replays from `tut_01_move_aim`.
- [ ] Dual-target compile check (Win64 + WebGL) with 0 errors.
