using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TheLastEmpire.Network;

namespace TheLastEmpire
{
    /// <summary>
    /// Manages all 5 Active Night Combat Items (usable via Inventory [Use] or Quick-Slot hotbar):
    /// 1. Tactical Flashlight  (75s): Directional aim-following light cone cutting through darkness, dazzles enemies (-20% speed), reveals AlienInvisible, -50% night Sanity drain.
    /// 2. Night Vision Goggles (60s): Full-screen phosphor-green NVG clearing night darkness, 0 night Sanity drain, +15% Crit Chance.
    /// 3. Signal Flare         (30s): Fires a glowing rocket flare UP into the sky, deploys an overhead red parachute flare bathing the whole stage in crimson-red light (+15% dmg to enemies, blocks AlienInvisible cloaking, Co-op synced!).
    /// 4. Thermal Bio-Visor    (45s): Highlights all enemies through darkness & obstacles with glowing thermal trackers, reveals AlienInvisible 100%, +20% bonus damage vs ALL Aliens (including Alien Overlord!).
    /// 5. UV Flashbang         (Instant): Blinding UV flash across the screen (2.2s), stuns enemies within 8.5m for 3.5s, reveals AlienInvisible for 8s, deals 180 UV dmg (380 vs Aliens!).
    /// </summary>
    public class NightCombatItemManager : MonoBehaviour
    {
        public static NightCombatItemManager Instance { get; private set; }

        public const string ItemTacticalFlashlight = "Tactical Flashlight";
        public const string ItemNightVisionGoggles = "Night Vision Goggles";
        public const string ItemSignalFlare = "Signal Flare";
        public const string ItemThermalBioVisor = "Thermal Bio-Visor";
        public const string ItemUVFlashbang = "UV Flashbang";

        public enum NightGearType
        {
            None = 0,
            NightVisionGoggles = 1,
            ThermalBioVisor = 2,
            TacticalFlashlight = 3
        }

        public const float MaxGearEnergy = 100f;
        public const float VisorSecondsPerEnergyUnit = 4f;       // 4 seconds = -1 unit (100 units = 400s)
        public const float FlashlightSecondsPerEnergyUnit = 6f;  // 6 seconds = -1% (100% = 600s)

        public const float FlashlightDuration = MaxGearEnergy * FlashlightSecondsPerEnergyUnit;
        public const float NvgDuration = MaxGearEnergy * VisorSecondsPerEnergyUnit;
        public const float SignalFlareDuration = 120f; // 2 minutes per stage, then disappears
        public const float ThermalVisorDuration = MaxGearEnergy * VisorSecondsPerEnergyUnit;
        public const float UvFlashbangStunDuration = 3.5f;
        public const float UvFlashbangRadius = 8.5f;

        private static readonly int PropFlashlightDir = Shader.PropertyToID("_GlobalFlashlightDir");
        private static readonly int PropRemoteFlashlightPos0 = Shader.PropertyToID("_GlobalRemoteFlashlightPos0");
        private static readonly int PropRemoteFlashlightDir0 = Shader.PropertyToID("_GlobalRemoteFlashlightDir0");
        private static readonly int PropRemoteFlashlightPos1 = Shader.PropertyToID("_GlobalRemoteFlashlightPos1");
        private static readonly int PropRemoteFlashlightDir1 = Shader.PropertyToID("_GlobalRemoteFlashlightDir1");
        private static readonly int PropNvgStrength = Shader.PropertyToID("_GlobalNvgStrength");
        private static readonly int PropRedFlareStrength = Shader.PropertyToID("_GlobalRedFlareStrength");
        private static readonly int PropFlashbangStrength = Shader.PropertyToID("_GlobalFlashbangStrength");

        // Energy pools (0..100) + power toggles for NightVision_HUD devices
        public float NvgEnergy { get; private set; }
        public float ThermalVisorEnergy { get; private set; }
        public float FlashlightEnergy { get; private set; }
        public NightGearType DisplayedGearType { get; private set; } = NightGearType.None;

        private bool _nvgEquipped;
        private bool _thermalEquipped;
        private bool _flashlightEquipped;
        private bool _nvgPowerOn;
        private bool _thermalPowerOn;
        private bool _flashlightPowerOn;
        private NightVisionHUDController _nightVisionHud;

        // Active effect timers (kept synced with energy pools for backward compatibility across all systems)
        public float FlashlightTimer { get; private set; }
        public float NvgTimer { get; private set; }
        public float RedFlareTimer { get; private set; }
        public float ThermalVisorTimer { get; private set; }
        public float FlashbangTimer { get; private set; }

        public bool IsFlashlightActive => _flashlightEquipped && _flashlightPowerOn && FlashlightEnergy > 0f;
        public bool IsFlashlightLowBattery => FlashlightEnergy > 0f && FlashlightEnergy < 25f;
        public float FlashlightRangeMultiplier => IsFlashlightLowBattery ? 0.75f : 1.0f;
        public bool IsNvgActive => _nvgEquipped && _nvgPowerOn && NvgEnergy > 0f;
        public bool IsRedFlareActive => RedFlareTimer > 0f;
        public bool IsThermalVisorActive => _thermalEquipped && _thermalPowerOn && ThermalVisorEnergy > 0f;
        public bool HasScreenOverlayVisual => IsNvgActive || FlashbangTimer > 0f;

        // 3D Lights & Sky Flare VFX
        private Light _flashlightSpot;
        private GameObject _flashlightObj;
        private Material _flashlightConeMat;
        private Light _redSkyFlareLight;
        private Light _redSkyFlareSpotLight;
        private GameObject _redSkyFlareRoot;
        private GameObject _redSkyFlareGroundPool;
        private Material _redSkyFlareGroundMat;
        private Texture2D _redSkyFlareRadialTex;
        private Coroutine _redSkyFlareCoroutine;
        private float _dazzleTickTimer;

        // Thermal Bio-Visor: 3D Red Enemy Silhouette Outliner shining through Night Darkness & Walls
        private const int ThermalOutlineLayer = 31;
        private const string ThermalShellPrefix = "_ThermalOutline_";
        private Camera _thermalOutlineCam;
        private RenderTexture _thermalRenderTex;
        private GameObject _thermalOverlayCanvasObj;
        private RawImage _thermalOverlayRawImage;
        private Material _thermalDepthMaskMat;
        private Material _thermalOutlineRedMat;
        private readonly Dictionary<GameObject, List<GameObject>> _activeThermalShells = new Dictionary<GameObject, List<GameObject>>();
        private readonly List<GameObject> _thermalStaleKeys = new List<GameObject>();
        private float _thermalSyncTimer;

        // Smooth shader ramps
        private float _flashlightAlpha;
        private float _nvgAlpha;
        private float _redFlareAlpha;
        private float _flashbangAlpha;

        // Active stage flare cache on Host for Late-Join & stage-entry sync
        private struct ActiveStageFlareEntry
        {
            public Vector3 Position;
            public float ExpireUnscaledTime;
        }
        private readonly Dictionary<(int, int, int), ActiveStageFlareEntry> _hostActiveStageFlares = new Dictionary<(int, int, int), ActiveStageFlareEntry>();
        private int _lastLocalStageX = int.MinValue;
        private int _lastLocalStageY = int.MinValue;
        private int _lastLocalInteriorId = int.MinValue;

        // Status toast & cached GUI
        private string _toastText = "";
        private Color _toastColor = Color.white;
        private float _toastTimer;
        private Texture2D _whiteTex;
        private GUIStyle _pillStyle;
        private GUIStyle _toastStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            if (Instance == null)
            {
                GameObject go = new GameObject("[NightCombatItemManager]");
                DontDestroyOnLoad(go);
                go.AddComponent<NightCombatItemManager>();
            }
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            SceneManager.sceneLoaded += HandleSceneLoaded;
            ResetShaderGlobals();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ResetShaderGlobals();
            Cleanup3DLights();
            if (_whiteTex != null)
            {
                Destroy(_whiteTex);
                _whiteTex = null;
            }
        }

        private static bool IsGameplaySceneActive()
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (string.IsNullOrEmpty(sceneName)) return false;
            return sceneName.IndexOf("Gameplay", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void ResetAllNightCombatEffects()
        {
            NvgEnergy = 0f;
            ThermalVisorEnergy = 0f;
            FlashlightEnergy = 0f;
            _nvgEquipped = false;
            _thermalEquipped = false;
            _flashlightEquipped = false;
            _nvgPowerOn = false;
            _thermalPowerOn = false;
            _flashlightPowerOn = false;
            DisplayedGearType = NightGearType.None;

            FlashlightTimer = 0f;
            NvgTimer = 0f;
            RedFlareTimer = 0f;
            ThermalVisorTimer = 0f;
            FlashbangTimer = 0f;
            _toastTimer = 0f;
            _toastText = "";

            _flashlightAlpha = 0f;
            _nvgAlpha = 0f;
            _redFlareAlpha = 0f;
            _flashbangAlpha = 0f;

            _hostActiveStageFlares.Clear();
            _lastLocalStageX = int.MinValue;
            _lastLocalStageY = int.MinValue;
            _lastLocalInteriorId = 0;

            CleanupSkyFlare();
            CleanupFlashlight();
            DisableAndClearThermalOutlines();
            ResetShaderGlobals();
            _nightVisionHud?.HidePanelImmediate();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _nightVisionHud = null;

            if (!IsGameplaySceneActive())
            {
                // Returning to MainMenu or any non-gameplay scene: wipe NVG green overlay, Thermal, Flashlight, Flare & Flashbang!
                ResetAllNightCombatEffects();
                return;
            }

            // Clear stage-bound sky flare & flashbang on gameplay scene reload
            RedFlareTimer = 0f;
            FlashbangTimer = 0f;
            _redFlareAlpha = 0f;
            _flashbangAlpha = 0f;
            CleanupSkyFlare();
            CleanupFlashlight();
            DisableAndClearThermalOutlines();
            ResetShaderGlobals();
            EnsureNightVisionHudBound();
        }

        private static void ResetShaderGlobals()
        {
            Shader.SetGlobalVector(PropFlashlightDir, Vector4.zero);
            Shader.SetGlobalVector(PropRemoteFlashlightPos0, Vector4.zero);
            Shader.SetGlobalVector(PropRemoteFlashlightDir0, Vector4.zero);
            Shader.SetGlobalVector(PropRemoteFlashlightPos1, Vector4.zero);
            Shader.SetGlobalVector(PropRemoteFlashlightDir1, Vector4.zero);
            Shader.SetGlobalFloat(PropNvgStrength, 0f);
            Shader.SetGlobalFloat(PropRedFlareStrength, 0f);
            Shader.SetGlobalFloat(PropFlashbangStrength, 0f);
        }

        // =========================================================================
        //  ITEM IDENTIFICATION & ACTIVE USE ENTRY POINT
        // =========================================================================

        public static bool IsNightCombatItem(string itemName)
        {
            if (string.IsNullOrWhiteSpace(itemName)) return false;
            string n = itemName.Trim();
            return string.Equals(n, ItemTacticalFlashlight, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, ItemNightVisionGoggles, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, ItemSignalFlare, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, ItemThermalBioVisor, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, ItemUVFlashbang, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsWearableNightGear(string itemName)
        {
            return GetGearTypeForItem(itemName) != NightGearType.None;
        }

        public static bool IsOneShotNightCombatItem(string itemName)
        {
            if (string.IsNullOrWhiteSpace(itemName)) return false;
            string n = itemName.Trim();
            return string.Equals(n, ItemSignalFlare, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(n, ItemUVFlashbang, StringComparison.OrdinalIgnoreCase);
        }

        public static NightGearType GetGearTypeForItem(string itemName)
        {
            if (string.IsNullOrWhiteSpace(itemName)) return NightGearType.None;
            string n = itemName.Trim();
            if (string.Equals(n, ItemNightVisionGoggles, StringComparison.OrdinalIgnoreCase)) return NightGearType.NightVisionGoggles;
            if (string.Equals(n, ItemThermalBioVisor, StringComparison.OrdinalIgnoreCase)) return NightGearType.ThermalBioVisor;
            if (string.Equals(n, ItemTacticalFlashlight, StringComparison.OrdinalIgnoreCase)) return NightGearType.TacticalFlashlight;
            return NightGearType.None;
        }

        public bool IsGearEquipped(NightGearType gear)
        {
            switch (gear)
            {
                case NightGearType.NightVisionGoggles: return _nvgEquipped;
                case NightGearType.ThermalBioVisor:    return _thermalEquipped;
                case NightGearType.TacticalFlashlight: return _flashlightEquipped;
                default: return false;
            }
        }

        public bool IsGearEquipped(string itemName)
        {
            return IsGearEquipped(GetGearTypeForItem(itemName));
        }

        /// <summary>
        /// Toggles equipping/removing wearable night gear (NVG, Thermal Bio-Visor, Tactical Flashlight) from Inventory.
        /// Pressing once equips & opens NightVision_HUD; pressing again removes it & closes NightVision_HUD.
        /// Item stays in Inventory until battery reaches 0/100 (preserving remaining battery when taken off).
        /// </summary>
        public bool ToggleEquipWearableGear(string itemName, PlayerController user)
        {
            if (string.IsNullOrWhiteSpace(itemName) || user == null) return false;
            NightGearType gear = GetGearTypeForItem(itemName);
            if (gear == NightGearType.None) return false;

            if (IsGearEquipped(gear))
            {
                UnequipWearableGear(gear, showToast: true);
                return true;
            }

            return EquipWearableGear(gear, forceFullCharge: false);
        }

        private bool EquipWearableGear(NightGearType gear, bool forceFullCharge)
        {
            switch (gear)
            {
                case NightGearType.TacticalFlashlight:
                    if (forceFullCharge || FlashlightEnergy <= 0.001f) FlashlightEnergy = MaxGearEnergy;
                    _flashlightEquipped = true;
                    _flashlightPowerOn = true;
                    FlashlightTimer = FlashlightEnergy * FlashlightSecondsPerEnergyUnit;
                    DisplayedGearType = NightGearType.TacticalFlashlight;
                    EnsureNightVisionHudBound();
                    _nightVisionHud?.RefreshDisplay();
                    ShowToast($"TACTICAL FLASHLIGHT ON ({Mathf.CeilToInt(FlashlightEnergy)}/100)", new Color(1f, 0.94f, 0.65f));
                    return true;

                case NightGearType.NightVisionGoggles:
                    if (forceFullCharge || NvgEnergy <= 0.001f) NvgEnergy = MaxGearEnergy;
                    _nvgEquipped = true;
                    _nvgPowerOn = true;
                    _thermalEquipped = false; // Only 1 visor worn on face at a time
                    _thermalPowerOn = false;
                    NvgTimer = NvgEnergy * VisorSecondsPerEnergyUnit;
                    ThermalVisorTimer = 0f;
                    DisplayedGearType = NightGearType.NightVisionGoggles;
                    EnsureNightVisionHudBound();
                    _nightVisionHud?.RefreshDisplay();
                    ShowToast($"NIGHT VISION ACTIVE ({Mathf.CeilToInt(NvgEnergy)}/100 | +15% CRIT)", new Color(0.32f, 1f, 0.45f));
                    return true;

                case NightGearType.ThermalBioVisor:
                    if (forceFullCharge || ThermalVisorEnergy <= 0.001f) ThermalVisorEnergy = MaxGearEnergy;
                    _thermalEquipped = true;
                    _thermalPowerOn = true;
                    _nvgEquipped = false; // Switch cleanly from green NVG to Thermal Bio-Visor
                    _nvgPowerOn = false;
                    ThermalVisorTimer = ThermalVisorEnergy * VisorSecondsPerEnergyUnit;
                    NvgTimer = 0f;
                    DisplayedGearType = NightGearType.ThermalBioVisor;
                    EnsureNightVisionHudBound();
                    _nightVisionHud?.RefreshDisplay();
                    ShowToast($"THERMAL BIO-VISOR ACTIVE ({Mathf.CeilToInt(ThermalVisorEnergy)}/100 | +20% VS ALIENS)", new Color(1f, 0.56f, 0.18f));
                    return true;

                default:
                    return false;
            }
        }

        public void UnequipWearableGear(NightGearType gear, bool showToast = false, bool resetEnergy = false)
        {
            switch (gear)
            {
                case NightGearType.NightVisionGoggles:
                    _nvgEquipped = false;
                    _nvgPowerOn = false;
                    NvgTimer = 0f;
                    if (resetEnergy) NvgEnergy = 0f;
                    if (showToast) ShowToast("NIGHT VISION REMOVED", new Color(0.70f, 0.85f, 0.72f));
                    break;

                case NightGearType.ThermalBioVisor:
                    _thermalEquipped = false;
                    _thermalPowerOn = false;
                    ThermalVisorTimer = 0f;
                    if (resetEnergy) ThermalVisorEnergy = 0f;
                    if (showToast) ShowToast("THERMAL VISOR REMOVED", new Color(0.95f, 0.72f, 0.50f));
                    break;

                case NightGearType.TacticalFlashlight:
                    _flashlightEquipped = false;
                    _flashlightPowerOn = false;
                    FlashlightTimer = 0f;
                    if (resetEnergy) FlashlightEnergy = 0f;
                    if (showToast) ShowToast("FLASHLIGHT REMOVED", new Color(0.92f, 0.88f, 0.68f));
                    break;

                default:
                    return;
            }

            if (DisplayedGearType == gear)
            {
                DisplayedGearType = PickFallbackEquippedGear();
            }

            if (DisplayedGearType == NightGearType.None)
            {
                _nightVisionHud?.HidePanelImmediate();
            }
            else
            {
                _nightVisionHud?.RefreshDisplay();
            }
        }

        public bool TryActivateItem(string itemName, PlayerController user)
        {
            if (string.IsNullOrWhiteSpace(itemName) || user == null) return false;
            string n = itemName.Trim();

            NightGearType wearable = GetGearTypeForItem(n);
            if (wearable != NightGearType.None)
            {
                return EquipWearableGear(wearable, forceFullCharge: true);
            }

            if (string.Equals(n, ItemSignalFlare, StringComparison.OrdinalIgnoreCase))
            {
                Vector3 launchPos = user.transform.position + Vector3.up * 1.1f;
                int sx = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
                int sy = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
                int interiorId = BuildingInteriorManager.CurrentInteriorId;
                _lastLocalStageX = sx;
                _lastLocalStageY = sy;
                _lastLocalInteriorId = interiorId;
                ActivateRedSkyFlareLocal(launchPos, SignalFlareDuration, alreadyInSky: false);
                if (!EmpireNetworkManager.IsOnlineClient)
                {
                    RecordHostActiveStageFlare(sx, sy, interiorId, launchPos, SignalFlareDuration);
                }
                BroadcastNightCombatEffectToCoop(effectType: 1, launchPos, SignalFlareDuration);
                ShowToast("RED SIGNAL FLARE LAUNCHED! (2m | +15% DMG)", new Color(1f, 0.30f, 0.28f));
                return true;
            }

            if (string.Equals(n, ItemUVFlashbang, StringComparison.OrdinalIgnoreCase))
            {
                Vector3 aimDir = GetPlayerAimFlatDir(user);
                Vector3 blastPos = user.transform.position + aimDir * 2.4f;
                blastPos.y = 0.5f;
                // On Co-op Clients: play 0ms visual feedback locally, and let Host authoritatively apply stun/reveal/damage ONCE (prevents double damage!)
                bool applyCombatLocally = !EmpireNetworkManager.IsOnlineClient;
                TriggerUvFlashbangLocal(blastPos, applyDamageAndStun: applyCombatLocally);
                BroadcastNightCombatEffectToCoop(effectType: 2, blastPos, 0f);
                ShowToast("UV SOLAR FLASHBANG!  (STUN 3.5s + ANTI-ALIEN BURN)", new Color(0.85f, 0.55f, 1f));
                return true;
            }

            return false;
        }

        // =========================================================================
        //  NIGHTVISION_HUD ENERGY & POWER TOGGLE API
        // =========================================================================

        public static string GetItemNameForGear(NightGearType gear)
        {
            switch (gear)
            {
                case NightGearType.NightVisionGoggles: return ItemNightVisionGoggles;
                case NightGearType.ThermalBioVisor:    return ItemThermalBioVisor;
                case NightGearType.TacticalFlashlight: return ItemTacticalFlashlight;
                default: return string.Empty;
            }
        }

        public float GetGearEnergy(NightGearType gear)
        {
            switch (gear)
            {
                case NightGearType.NightVisionGoggles: return NvgEnergy;
                case NightGearType.ThermalBioVisor:    return ThermalVisorEnergy;
                case NightGearType.TacticalFlashlight: return FlashlightEnergy;
                default: return 0f;
            }
        }

        public bool IsGearPoweredOn(NightGearType gear)
        {
            switch (gear)
            {
                case NightGearType.NightVisionGoggles: return IsNvgActive;
                case NightGearType.ThermalBioVisor:    return IsThermalVisorActive;
                case NightGearType.TacticalFlashlight: return IsFlashlightActive;
                default: return false;
            }
        }

        public void ToggleDisplayedGearPower()
        {
            if (!IsGearEquipped(DisplayedGearType)) return;

            switch (DisplayedGearType)
            {
                case NightGearType.NightVisionGoggles:
                    if (NvgEnergy <= 0f) return;
                    _nvgPowerOn = !_nvgPowerOn;
                    if (_nvgPowerOn)
                    {
                        _thermalEquipped = false;
                        _thermalPowerOn = false;
                    }
                    NvgTimer = IsNvgActive ? NvgEnergy * VisorSecondsPerEnergyUnit : 0f;
                    ThermalVisorTimer = IsThermalVisorActive ? ThermalVisorEnergy * VisorSecondsPerEnergyUnit : 0f;
                    break;

                case NightGearType.ThermalBioVisor:
                    if (ThermalVisorEnergy <= 0f) return;
                    _thermalPowerOn = !_thermalPowerOn;
                    if (_thermalPowerOn)
                    {
                        _nvgEquipped = false;
                        _nvgPowerOn = false;
                    }
                    ThermalVisorTimer = IsThermalVisorActive ? ThermalVisorEnergy * VisorSecondsPerEnergyUnit : 0f;
                    NvgTimer = IsNvgActive ? NvgEnergy * VisorSecondsPerEnergyUnit : 0f;
                    break;

                case NightGearType.TacticalFlashlight:
                    if (FlashlightEnergy <= 0f) return;
                    _flashlightPowerOn = !_flashlightPowerOn;
                    FlashlightTimer = IsFlashlightActive ? FlashlightEnergy * FlashlightSecondsPerEnergyUnit : 0f;
                    break;
            }
        }

        private NightGearType PickFallbackEquippedGear()
        {
            if (IsNvgActive) return NightGearType.NightVisionGoggles;
            if (IsThermalVisorActive) return NightGearType.ThermalBioVisor;
            if (IsFlashlightActive) return NightGearType.TacticalFlashlight;
            if (_nvgEquipped && NvgEnergy > 0.001f) return NightGearType.NightVisionGoggles;
            if (_thermalEquipped && ThermalVisorEnergy > 0.001f) return NightGearType.ThermalBioVisor;
            if (_flashlightEquipped && FlashlightEnergy > 0.001f) return NightGearType.TacticalFlashlight;
            return NightGearType.None;
        }

        private void ConsumeDepletedGearFromInventory(string itemName)
        {
            PlayerController localPc = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            PlayerInventory inv = localPc != null ? localPc.GetComponent<PlayerInventory>() : PlayerInventory.Instance;
            if (inv != null)
            {
                inv.RemoveItem(itemName, 1);
                if (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen)
                {
                    InventoryUI.Instance.RefreshUI();
                }
            }
        }

        private PlayerController _cachedInvOwner;
        private PlayerInventory _cachedInvComponent;
        private float _nextInventoryVerifyTime;

        private void VerifyEquippedGearStillInInventory(PlayerController pc)
        {
            if (pc == null || (!_nvgEquipped && !_thermalEquipped && !_flashlightEquipped)) return;
            if (Time.unscaledTime < _nextInventoryVerifyTime) return;
            _nextInventoryVerifyTime = Time.unscaledTime + 0.25f;

            if (_cachedInvOwner != pc || _cachedInvComponent == null)
            {
                _cachedInvOwner = pc;
                _cachedInvComponent = pc.GetComponent<PlayerInventory>();
            }
            PlayerInventory inv = _cachedInvComponent;
            if (inv == null) return;

            if (_nvgEquipped && inv.GetItemCount(ItemNightVisionGoggles) <= 0)
            {
                UnequipWearableGear(NightGearType.NightVisionGoggles, showToast: false, resetEnergy: true);
            }
            if (_thermalEquipped && inv.GetItemCount(ItemThermalBioVisor) <= 0)
            {
                UnequipWearableGear(NightGearType.ThermalBioVisor, showToast: false, resetEnergy: true);
            }
            if (_flashlightEquipped && inv.GetItemCount(ItemTacticalFlashlight) <= 0)
            {
                UnequipWearableGear(NightGearType.TacticalFlashlight, showToast: false, resetEnergy: true);
            }
        }

        private float _nextHudSearchTime;

        private void EnsureNightVisionHudBound()
        {
            if (_nightVisionHud != null) return;

            if (NightVisionHUDController.Instance != null)
            {
                _nightVisionHud = NightVisionHUDController.Instance;
                _nightVisionHud.BindUIReferences();
                return;
            }

            if (Time.unscaledTime < _nextHudSearchTime) return;
            _nextHudSearchTime = Time.unscaledTime + 0.5f;

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int c = 0; c < canvases.Length; c++)
            {
                if (canvases[c] == null) continue;
                Transform[] all = canvases[c].GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null && all[i].name.Equals("NightVision_HUD", StringComparison.OrdinalIgnoreCase))
                    {
                        _nightVisionHud = all[i].GetComponent<NightVisionHUDController>();
                        if (_nightVisionHud == null)
                        {
                            _nightVisionHud = all[i].gameObject.AddComponent<NightVisionHUDController>();
                        }
                        _nightVisionHud.BindUIReferences();
                        return;
                    }
                }
            }
        }

        // =========================================================================
        //  COMBAT & SURVIVAL MODIFIER QUERIES
        // =========================================================================

        public float GetNightSanityDrainMultiplier()
        {
            if (IsNvgActive || IsRedFlareActive) return 0f; // Full dark-sanity immunity!
            if (IsFlashlightActive) return 0.5f;            // 50% reduced night sanity loss
            return 1f;
        }

        public float GetBonusCritChance()
        {
            return IsNvgActive ? 0.15f : 0f;
        }

        public float GetEnemyDamageTakenMultiplier(GameObject enemyObj)
        {
            if (enemyObj == null) return 1f;
            float mult = 1f;
            if (IsRedFlareActive)
            {
                mult *= 1.15f; // +15% damage while whole stage is bathed in Red Sky Flare light!
            }
            if (IsThermalVisorActive)
            {
                bool isAlien = enemyObj.GetComponent<AlienAI>() != null ||
                               enemyObj.name.IndexOf("Alien", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isAlien)
                {
                    mult *= 1.20f; // +20% bonus xenomorph weakpoint damage (works on Alien Overlord too!)
                }
            }
            return mult;
        }

        public bool IsPointIlluminatedByFlashlight(Vector3 worldPos)
        {
            if (IsFlashlightActive)
            {
                PlayerController pc = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
                float localRange = 14f * FlashlightRangeMultiplier;
                if (IsPointInPlayerFlashlightCone(pc, GetPlayerAimFlatDir(pc), worldPos, localRange))
                {
                    return true;
                }
            }

            // Also check Co-op teammates in the same stage who have their Tactical Flashlight turned on!
            var allPlayers = PlayerRegistry.AllPlayers;
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    PlayerController p = allPlayers[i];
                    if (p == null || !p.IsRemotePlayer || !p.IsRemoteFlashlightOn || !p.IsInSameStageAsLocalPlayer) continue;
                    Vector3 aim = p.AimDirection.sqrMagnitude > 0.01f ? p.AimDirection : p.transform.forward;
                    aim.y = 0f;
                    if (aim.sqrMagnitude > 0.01f && IsPointInPlayerFlashlightCone(p, aim.normalized, worldPos, 14f))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsPointInPlayerFlashlightCone(PlayerController pc, Vector3 aimDir, Vector3 worldPos, float maxRange = 14f)
        {
            if (pc == null) return false;
            Vector3 toTarget = worldPos - pc.transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist > maxRange) return false;
            if (dist < 2.2f) return true;
            float dot = Vector3.Dot(toTarget.normalized, aimDir);
            return dot >= 0.85f; // ~31 degree half-cone
        }

        public bool HasAnyActiveFlashlightInStage()
        {
            if (IsFlashlightActive) return true;
            var allPlayers = PlayerRegistry.AllPlayers;
            if (allPlayers != null)
            {
                for (int i = 0; i < allPlayers.Count; i++)
                {
                    PlayerController p = allPlayers[i];
                    if (p != null && p.IsRemotePlayer && p.IsRemoteFlashlightOn && p.IsInSameStageAsLocalPlayer)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public bool ShouldForceRevealInvisibleAlien(Vector3 alienPos)
        {
            if (IsRedFlareActive || IsThermalVisorActive) return true;
            if (IsPointIlluminatedByFlashlight(alienPos)) return true;
            return false;
        }

        // =========================================================================
        //  CO-OP MULTIPLAYER SYNC (Signal Flare & UV Flashbang + Late-Join Cache)
        // =========================================================================

        private void RecordHostActiveStageFlare(int stageX, int stageY, int interiorId, Vector3 pos, float duration)
        {
            if (duration <= 0.1f) return;
            _hostActiveStageFlares[(stageX, stageY, interiorId)] = new ActiveStageFlareEntry
            {
                Position = pos,
                ExpireUnscaledTime = Time.unscaledTime + duration
            };
        }

        public void SendActiveStageFlaresToClient(ulong targetClientId, int filterStageX = int.MinValue, int filterStageY = int.MinValue, int filterInteriorId = int.MinValue)
        {
            if (!EmpireNetworkManager.IsOnlineHost || EmpireNetworkManager.Instance == null) return;
            if (_hostActiveStageFlares.Count == 0) return;

            float now = Time.unscaledTime;
            List<(int, int, int)> expired = null;

            foreach (var kvp in _hostActiveStageFlares)
            {
                float remain = kvp.Value.ExpireUnscaledTime - now;
                if (remain <= 0.5f)
                {
                    if (expired == null) expired = new List<(int, int, int)>();
                    expired.Add(kvp.Key);
                    continue;
                }

                var key = kvp.Key;
                if (filterStageX != int.MinValue && (key.Item1 != filterStageX || key.Item2 != filterStageY || key.Item3 != filterInteriorId))
                {
                    continue;
                }

                Vector3 pos = kvp.Value.Position;
                EmpireNetworkManager.Instance.SendPacket(NetPacketType.NightCombatEffect, w =>
                {
                    w.Write(ulong.MaxValue); // Server-sync sentinel so target client always accepts
                    w.Write(key.Item1);
                    w.Write(key.Item2);
                    w.Write(key.Item3);
                    w.Write((byte)1);
                    w.Write(pos.x);
                    w.Write(pos.y);
                    w.Write(pos.z);
                    w.Write(remain);
                }, targetClientId);
            }

            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                {
                    _hostActiveStageFlares.Remove(expired[i]);
                }
            }
        }

        private void BroadcastNightCombatEffectToCoop(byte effectType, Vector3 pos, float duration)
        {
            if (!EmpireNetworkManager.IsOnline || EmpireNetworkManager.Instance == null) return;
            int sx = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
            int sy = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
            int interiorId = BuildingInteriorManager.CurrentInteriorId;
            ulong myClientId = EmpireNetworkManager.Instance.LocalClientId;

            EmpireNetworkManager.Instance.SendPacket(NetPacketType.NightCombatEffect, w =>
            {
                w.Write(myClientId);
                w.Write(sx);
                w.Write(sy);
                w.Write(interiorId);
                w.Write(effectType);
                w.Write(pos.x);
                w.Write(pos.y);
                w.Write(pos.z);
                w.Write(duration);
            });
        }

        public void HandleRemoteNightCombatEffect(ulong senderClientId, int stageX, int stageY, int interiorId, byte effectType, Vector3 pos, float duration, bool relayIfHost)
        {
            float effectiveDuration = duration > 0.1f ? duration : SignalFlareDuration;

            if (relayIfHost && EmpireNetworkManager.Instance != null)
            {
                if (effectType == 1)
                {
                    RecordHostActiveStageFlare(stageX, stageY, interiorId, pos, effectiveDuration);
                }

                // Relay preserving original senderClientId so originating client ignores the echo!
                EmpireNetworkManager.Instance.SendPacket(NetPacketType.NightCombatEffect, w =>
                {
                    w.Write(senderClientId);
                    w.Write(stageX);
                    w.Write(stageY);
                    w.Write(interiorId);
                    w.Write(effectType);
                    w.Write(pos.x);
                    w.Write(pos.y);
                    w.Write(pos.z);
                    w.Write(effectiveDuration);
                });
            }

            // Skip echo back to the player who triggered this item (prevents double VFX & toast!)
            if (EmpireNetworkManager.Instance != null && senderClientId == EmpireNetworkManager.Instance.LocalClientId)
            {
                return;
            }

            int myX = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
            int myY = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
            int myInt = BuildingInteriorManager.CurrentInteriorId;
            if (myX != stageX || myY != stageY || myInt != interiorId) return;

            if (effectType == 1)
            {
                // Sync local stage tracker before activating so Update() never mistakes a late-entry sync for a stage departure!
                _lastLocalStageX = myX;
                _lastLocalStageY = myY;
                _lastLocalInteriorId = myInt;

                bool alreadyActive = RedFlareTimer > 0.5f;
                bool alreadyInSky = senderClientId == ulong.MaxValue || effectiveDuration < SignalFlareDuration - 2f;
                ActivateRedSkyFlareLocal(pos, effectiveDuration, alreadyInSky);
                if (!alreadyActive && senderClientId != ulong.MaxValue)
                {
                    ShowToast("TEAMMATE LAUNCHED RED SIGNAL FLARE!", new Color(1f, 0.35f, 0.30f));
                }
            }
            else if (effectType == 2)
            {
                // Host applies authoritative stun/reveal/damage ONCE for client-thrown flashbang; other clients play VFX only
                bool applyCombat = EmpireNetworkManager.IsOnlineHost;
                TriggerUvFlashbangLocal(pos, applyDamageAndStun: applyCombat);
            }
        }

        // =========================================================================
        //  SIGNAL FLARE (SHOOT INTO SKY -> OVERHEAD RED PARACHUTE FLARE!)
        // =========================================================================

        private void ActivateRedSkyFlareLocal(Vector3 launchPos, float duration, bool alreadyInSky = false)
        {
            RedFlareTimer = Mathf.Clamp(duration, 0f, SignalFlareDuration);
            CleanupSkyFlare();
            _redSkyFlareCoroutine = StartCoroutine(LaunchRedSkyFlareRoutine(launchPos, RedFlareTimer, alreadyInSky));
        }

        private IEnumerator LaunchRedSkyFlareRoutine(Vector3 launchPos, float duration, bool alreadyInSky)
        {
            _redSkyFlareRoot = new GameObject("RedSkySignalFlare");
            Vector3 apexPos = new Vector3(launchPos.x, 10.5f, launchPos.z);
            Vector3 endPos = new Vector3(launchPos.x, 5.8f, launchPos.z);
            float initialProgress = alreadyInSky ? Mathf.Clamp01(1f - (duration / SignalFlareDuration)) : 0f;
            _redSkyFlareRoot.transform.position = alreadyInSky ? Vector3.Lerp(apexPos, endPos, initialProgress) : launchPos;

            // Glowing red flare core sphere + overhead downward light rig
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "FlareCore";
            Collider c = core.GetComponent<Collider>();
            if (c != null) Destroy(c);
            core.transform.SetParent(_redSkyFlareRoot.transform, false);
            core.transform.localScale = Vector3.one * 0.48f;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material coreMat = unlit != null ? new Material(unlit) : null;
            if (coreMat != null)
            {
                Color brightRed = new Color(1f, 0.28f, 0.18f, 1f);
                coreMat.color = brightRed;
                if (coreMat.HasProperty("_BaseColor")) coreMat.SetColor("_BaseColor", brightRed);
                Renderer r = core.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = coreMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // 1. Primary downward-aimed Overhead Crimson SpotLight casting real 3D red light straight onto the ground
            GameObject spotObj = new GameObject("RedSkyFlareSpotLight");
            spotObj.transform.SetParent(_redSkyFlareRoot.transform, false);
            spotObj.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // Shine straight down onto the ground
            _redSkyFlareSpotLight = spotObj.AddComponent<Light>();
            _redSkyFlareSpotLight.type = LightType.Spot;
            _redSkyFlareSpotLight.color = new Color(1f, 0.18f, 0.14f);
            _redSkyFlareSpotLight.spotAngle = 122f;
            _redSkyFlareSpotLight.innerSpotAngle = 68f;
            _redSkyFlareSpotLight.range = 34f;
            _redSkyFlareSpotLight.intensity = 42f;
            _redSkyFlareSpotLight.shadows = LightShadows.None;

            // 2. Wide overhead PointLight fill so walls, vehicles, and enemies catch crimson rim-light
            GameObject lightObj = new GameObject("RedSkyFlarePointLight");
            lightObj.transform.SetParent(_redSkyFlareRoot.transform, false);
            _redSkyFlareLight = lightObj.AddComponent<Light>();
            _redSkyFlareLight.type = LightType.Point;
            _redSkyFlareLight.color = new Color(1f, 0.20f, 0.14f);
            _redSkyFlareLight.range = 42f;
            _redSkyFlareLight.intensity = 18f;
            _redSkyFlareLight.shadows = LightShadows.None;

            // 3. Soft radial crimson light pool projected onto the ground beneath the sky flare
            CreateFlareGroundPool(new Vector3(launchPos.x, 0.055f, launchPos.z));

            // Phase 1: Shoot straight UP into the night sky (0.65s) with bright red spark trail (skipped on late-entry/re-entry)
            float launchDuration = alreadyInSky ? 0f : 0.65f;
            float elapsed = 0f;
            float sparkTimer = 0f;

            while (elapsed < launchDuration && _redSkyFlareRoot != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / launchDuration);
                float easeOut = 1f - Mathf.Pow(1f - t, 2.5f);
                Vector3 curPos = Vector3.Lerp(launchPos, apexPos, easeOut);
                _redSkyFlareRoot.transform.position = curPos;
                if (_redSkyFlareSpotLight != null) _redSkyFlareSpotLight.intensity = Mathf.Lerp(12f, 48f, easeOut);
                if (_redSkyFlareLight != null) _redSkyFlareLight.intensity = Mathf.Lerp(6f, 20f, easeOut);
                UpdateFlareGroundPool(curPos, Mathf.Lerp(6f, 22f, easeOut), Mathf.Lerp(0.18f, 0.42f, easeOut));

                sparkTimer -= Time.deltaTime;
                if (sparkTimer <= 0f)
                {
                    sparkTimer = 0.04f;
                    SpawnFlareSpark(curPos, new Color(1f, 0.25f, 0.15f, 0.9f), 0.22f, 0.45f);
                }
                yield return null;
            }

            // Phase 2: Burst flare canopy & slowly drift downward while shining crimson-red light down onto the ground!
            if (_redSkyFlareRoot != null)
            {
                if (!alreadyInSky)
                {
                    for (int b = 0; b < 8; b++)
                    {
                        SpawnFlareSpark(apexPos + UnityEngine.Random.insideUnitSphere * 0.6f, new Color(1f, 0.35f, 0.18f, 0.95f), 0.34f, 0.75f);
                    }
                }

                float burnElapsed = 0f;
                float burnDuration = Mathf.Max(0.5f, duration - launchDuration);
                Vector3 startHoverPos = alreadyInSky ? Vector3.Lerp(apexPos, endPos, initialProgress) : apexPos;

                while (burnElapsed < burnDuration && _redSkyFlareRoot != null && RedFlareTimer > 0f)
                {
                    burnElapsed += Time.deltaTime;
                    float bt = Mathf.Clamp01(burnElapsed / burnDuration);
                    Vector3 curP = Vector3.Lerp(startHoverPos, endPos, bt);
                    curP.x += Mathf.Sin(burnElapsed * 1.3f) * 0.45f;
                    _redSkyFlareRoot.transform.position = curP;

                    float wave = 1f + Mathf.Sin(burnElapsed * 14f) * 0.14f + Mathf.Cos(burnElapsed * 23f) * 0.08f;
                    float totalRemaining = burnDuration - burnElapsed;
                    float fadeOut = totalRemaining < 3.0f ? Mathf.Clamp01(totalRemaining / 3.0f) : 1f;
                    if (_redSkyFlareSpotLight != null) _redSkyFlareSpotLight.intensity = 46f * wave * fadeOut;
                    if (_redSkyFlareLight != null) _redSkyFlareLight.intensity = 19f * wave * fadeOut;
                    float poolScale = Mathf.Lerp(23f, 17f, Mathf.Lerp(initialProgress, 1f, bt)) * (0.96f + 0.04f * wave);
                    UpdateFlareGroundPool(curP, poolScale, 0.36f * wave * fadeOut);

                    sparkTimer -= Time.deltaTime;
                    if (sparkTimer <= 0f)
                    {
                        sparkTimer = 0.16f;
                        SpawnFlareSpark(curP, new Color(1f, 0.22f, 0.15f, 0.85f), 0.18f, 0.75f);
                    }
                    yield return null;
                }
            }

            if (coreMat != null) Destroy(coreMat);
            _redSkyFlareCoroutine = null;
            CleanupSkyFlare();
        }

        private void CreateFlareGroundPool(Vector3 floorPos)
        {
            if (_redSkyFlareRadialTex == null)
            {
                const int texSize = 128;
                _redSkyFlareRadialTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
                _redSkyFlareRadialTex.wrapMode = TextureWrapMode.Clamp;
                Color[] pixels = new Color[texSize * texSize];
                float half = (texSize - 1) * 0.5f;
                for (int y = 0; y < texSize; y++)
                {
                    for (int x = 0; x < texSize; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float dist = Mathf.Sqrt(nx * nx + ny * ny);
                        float a = Mathf.Clamp01(1f - dist);
                        a = a * a * (0.65f + 0.35f * a);
                        pixels[y * texSize + x] = new Color(1f, 0.24f, 0.16f, a);
                    }
                }
                _redSkyFlareRadialTex.SetPixels(pixels);
                _redSkyFlareRadialTex.Apply(false, true);
            }

            _redSkyFlareGroundPool = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _redSkyFlareGroundPool.name = "RedSkyFlareGroundPool";
            Collider col = _redSkyFlareGroundPool.GetComponent<Collider>();
            if (col != null) Destroy(col);
            _redSkyFlareGroundPool.transform.position = floorPos;
            _redSkyFlareGroundPool.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _redSkyFlareGroundPool.transform.localScale = Vector3.one * 18f;

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Particles/Standard Unlit")
                     ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                _redSkyFlareGroundMat = new Material(sh);
                if (_redSkyFlareGroundMat.HasProperty("_BaseMap")) _redSkyFlareGroundMat.SetTexture("_BaseMap", _redSkyFlareRadialTex);
                if (_redSkyFlareGroundMat.HasProperty("_MainTex")) _redSkyFlareGroundMat.SetTexture("_MainTex", _redSkyFlareRadialTex);
                if (_redSkyFlareGroundMat.HasProperty("_Surface")) _redSkyFlareGroundMat.SetFloat("_Surface", 1f);
                if (_redSkyFlareGroundMat.HasProperty("_Blend")) _redSkyFlareGroundMat.SetFloat("_Blend", 2f); // Additive
                if (_redSkyFlareGroundMat.HasProperty("_SrcBlend")) _redSkyFlareGroundMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_redSkyFlareGroundMat.HasProperty("_DstBlend")) _redSkyFlareGroundMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (_redSkyFlareGroundMat.HasProperty("_ZWrite")) _redSkyFlareGroundMat.SetFloat("_ZWrite", 0f);
                _redSkyFlareGroundMat.renderQueue = 3020;

                Renderer rend = _redSkyFlareGroundPool.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = _redSkyFlareGroundMat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
            }
        }

        private void UpdateFlareGroundPool(Vector3 skyPos, float diameter, float alpha)
        {
            if (_redSkyFlareGroundPool == null) return;
            _redSkyFlareGroundPool.transform.position = new Vector3(skyPos.x, 0.055f, skyPos.z);
            _redSkyFlareGroundPool.transform.localScale = new Vector3(diameter, diameter, 1f);
            if (_redSkyFlareGroundMat != null)
            {
                Color c = new Color(1f, 0.22f, 0.14f, Mathf.Clamp01(alpha));
                if (_redSkyFlareGroundMat.HasProperty("_BaseColor")) _redSkyFlareGroundMat.SetColor("_BaseColor", c);
                if (_redSkyFlareGroundMat.HasProperty("_Color")) _redSkyFlareGroundMat.SetColor("_Color", c);
            }
        }

        private void SpawnFlareSpark(Vector3 pos, Color color, float size, float lifetime)
        {
            StartCoroutine(FlareSparkRoutine(pos, color, size, lifetime));
        }

        private static IEnumerator FlareSparkRoutine(Vector3 pos, Color color, float size, float lifetime)
        {
            GameObject sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider c = sp.GetComponent<Collider>();
            if (c != null) Destroy(c);
            sp.transform.position = pos;
            sp.transform.localScale = Vector3.one * size;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material m = unlit != null ? new Material(unlit) : null;
            if (m != null)
            {
                m.color = color;
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                Renderer r = sp.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = m;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            Vector3 vel = new Vector3(UnityEngine.Random.Range(-0.9f, 0.9f), UnityEngine.Random.Range(-2.6f, -0.8f), UnityEngine.Random.Range(-0.9f, 0.9f));
            float t = 0f;
            while (t < lifetime)
            {
                t += Time.deltaTime;
                sp.transform.position += vel * Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / lifetime);
                sp.transform.localScale = Vector3.one * (size * k);
                yield return null;
            }

            if (m != null) Destroy(m);
            Destroy(sp);
        }

        // =========================================================================
        //  UV SOLAR FLASHBANG (BLINDING FLASH + 3.5s STUN + ANTI-ALIEN BURN!)
        // =========================================================================

        private void TriggerUvFlashbangLocal(Vector3 blastPos, bool applyDamageAndStun)
        {
            FlashbangTimer = 2.2f;
            _flashbangAlpha = 1.0f;
            StartCoroutine(UvFlashbangWaveVfx(blastPos));

            if (!applyDamageAndStun) return;

            if (GameManager.Instance != null && GameManager.Instance.ActiveEnemies != null)
            {
                var enemies = new List<GameObject>(GameManager.Instance.ActiveEnemies);
                for (int i = 0; i < enemies.Count; i++)
                {
                    GameObject e = enemies[i];
                    if (e == null || !e.activeInHierarchy) continue;

                    float dist = Vector3.Distance(
                        new Vector3(e.transform.position.x, 0f, e.transform.position.z),
                        new Vector3(blastPos.x, 0f, blastPos.z));
                    if (dist > UvFlashbangRadius) continue;

                    BaseEnemyAI ai = e.GetComponent<BaseEnemyAI>();
                    AlienAI alien = e.GetComponent<AlienAI>();
                    bool isAlien = alien != null || e.name.IndexOf("Alien", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (ai != null)
                    {
                        // Stun enemy for 3.5 seconds (knocks them into Stagger state cleanly!)
                        Vector3 pushDir = (e.transform.position - blastPos);
                        pushDir.y = 0f;
                        if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.forward;
                        ai.ApplyMeleeKnockback(pushDir.normalized, 2.5f, UvFlashbangStunDuration);
                    }

                    if (alien != null)
                    {
                        alien.ForceRevealFromStealth(8.0f);
                    }

                    Health h = e.GetComponent<Health>();
                    if (h != null && !h.IsDead)
                    {
                        float uvDamage = isAlien ? 380f : 180f;
                        h.TakeDamage(uvDamage, e.transform.position + Vector3.up * 1.2f, isCrit: isAlien);
                    }
                }
            }
        }

        private static IEnumerator UvFlashbangWaveVfx(Vector3 center)
        {
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "UVFlashbangDome";
            Collider c = dome.GetComponent<Collider>();
            if (c != null) Destroy(c);
            dome.transform.position = center;

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = unlit != null ? new Material(unlit) : null;
            Color uvCol = new Color(0.84f, 0.45f, 1f, 0.72f);
            if (mat != null)
            {
                if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.color = uvCol;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", uvCol);
                Renderer r = dome.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            GameObject lightObj = new GameObject("UVFlashLight");
            lightObj.transform.position = center + Vector3.up * 2.5f;
            Light l = lightObj.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.85f, 0.52f, 1f);
            l.range = 28f;
            l.intensity = 16f;
            l.shadows = LightShadows.None;

            float elapsed = 0f;
            const float dur = 0.65f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float scale = Mathf.Lerp(0.8f, UvFlashbangRadius * 2f, ease);
                dome.transform.localScale = Vector3.one * scale;
                l.intensity = 16f * (1f - t);

                if (mat != null)
                {
                    Color cc = uvCol;
                    cc.a = uvCol.a * (1f - t);
                    mat.color = cc;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cc);
                }
                yield return null;
            }

            if (mat != null) Destroy(mat);
            Destroy(dome);
            Destroy(lightObj);
        }

        // =========================================================================
        //  UPDATE LOOP: TIMERS, SHADER UNIFORMS, 3D SPOTLIGHT & FLASHLIGHT DAZZLE
        // =========================================================================

        private void Update()
        {
            if (!IsGameplaySceneActive())
            {
                if (IsFlashlightActive || IsNvgActive || IsRedFlareActive || IsThermalVisorActive || FlashbangTimer > 0f || _nvgAlpha > 0f || _redFlareAlpha > 0f || _flashbangAlpha > 0f || _flashlightAlpha > 0f)
                {
                    ResetAllNightCombatEffects();
                }
                else
                {
                    ResetShaderGlobals();
                    if (_flashlightObj != null && _flashlightObj.activeSelf) _flashlightObj.SetActive(false);
                }
                return;
            }

            float dt = Time.deltaTime;

            EnsureNightVisionHudBound();

            PlayerController pc = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            VerifyEquippedGearStillInInventory(pc);

            // Drain active wearable optics & flashlight energy at exact rates:
            // - Night Vision Goggles & Thermal Bio-Visor: 4 seconds = -1 unit (100/100 -> 400s)
            // - Tactical Flashlight:                      6 seconds = -1%    (100/100 -> 600s)
            if (_nvgEquipped && _nvgPowerOn && NvgEnergy > 0f)
            {
                NvgEnergy = Mathf.Max(0f, NvgEnergy - dt / VisorSecondsPerEnergyUnit);
                if (NvgEnergy <= 0f)
                {
                    _nvgEquipped = false;
                    _nvgPowerOn = false;
                    ConsumeDepletedGearFromInventory(ItemNightVisionGoggles);
                    ShowToast("NIGHT VISION BATTERY DEPLETED", new Color(0.95f, 0.35f, 0.30f));
                }
            }

            if (_thermalEquipped && _thermalPowerOn && ThermalVisorEnergy > 0f)
            {
                ThermalVisorEnergy = Mathf.Max(0f, ThermalVisorEnergy - dt / VisorSecondsPerEnergyUnit);
                if (ThermalVisorEnergy <= 0f)
                {
                    _thermalEquipped = false;
                    _thermalPowerOn = false;
                    ConsumeDepletedGearFromInventory(ItemThermalBioVisor);
                    ShowToast("THERMAL VISOR BATTERY DEPLETED", new Color(0.95f, 0.35f, 0.30f));
                }
            }

            if (_flashlightEquipped && _flashlightPowerOn && FlashlightEnergy > 0f)
            {
                FlashlightEnergy = Mathf.Max(0f, FlashlightEnergy - dt / FlashlightSecondsPerEnergyUnit);
                if (FlashlightEnergy <= 0f)
                {
                    _flashlightEquipped = false;
                    _flashlightPowerOn = false;
                    ConsumeDepletedGearFromInventory(ItemTacticalFlashlight);
                    ShowToast("FLASHLIGHT BATTERY DEPLETED", new Color(0.95f, 0.35f, 0.30f));
                }
            }

            // Keep legacy timer properties in sync with live energy
            NvgTimer = IsNvgActive ? NvgEnergy * VisorSecondsPerEnergyUnit : 0f;
            ThermalVisorTimer = IsThermalVisorActive ? ThermalVisorEnergy * VisorSecondsPerEnergyUnit : 0f;
            FlashlightTimer = IsFlashlightActive ? FlashlightEnergy * FlashlightSecondsPerEnergyUnit : 0f;

            // If currently displayed gear was removed or ran out of battery, switch to another equipped gear or hide panel
            if (DisplayedGearType != NightGearType.None && (!IsGearEquipped(DisplayedGearType) || GetGearEnergy(DisplayedGearType) <= 0.001f))
            {
                DisplayedGearType = PickFallbackEquippedGear();
            }

            if (RedFlareTimer > 0f) RedFlareTimer = Mathf.Max(0f, RedFlareTimer - dt);
            if (FlashbangTimer > 0f) FlashbangTimer = Mathf.Max(0f, FlashbangTimer - dt);
            if (_toastTimer > 0f) _toastTimer = Mathf.Max(0f, _toastTimer - Time.unscaledDeltaTime);

            // Stage-bound Red Sky Flare check FIRST (before pushing shader uniforms!)
            // Leaving a flared stage or entering/exiting a building immediately clears the flare with 0 fade carry-over.
            int curStageX = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
            int curStageY = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
            int curInteriorId = BuildingInteriorManager.CurrentInteriorId;
            if (_lastLocalStageX != int.MinValue &&
                (_lastLocalStageX != curStageX || _lastLocalStageY != curStageY || _lastLocalInteriorId != curInteriorId))
            {
                RedFlareTimer = 0f;
                _redFlareAlpha = 0f;
                CleanupSkyFlare();

                // Restore flare only if this exact stage still has remaining time within its 2-minute window (Solo & Host)
                if (!EmpireNetworkManager.IsOnlineClient &&
                    _hostActiveStageFlares.TryGetValue((curStageX, curStageY, curInteriorId), out ActiveStageFlareEntry cachedFlare))
                {
                    float rem = cachedFlare.ExpireUnscaledTime - Time.unscaledTime;
                    if (rem > 0.5f)
                    {
                        ActivateRedSkyFlareLocal(cachedFlare.Position, rem, alreadyInSky: true);
                    }
                    else
                    {
                        _hostActiveStageFlares.Remove((curStageX, curStageY, curInteriorId));
                    }
                }
            }
            _lastLocalStageX = curStageX;
            _lastLocalStageY = curStageY;
            _lastLocalInteriorId = curInteriorId;

            // Smooth fade curves
            _flashlightAlpha = Mathf.MoveTowards(_flashlightAlpha, IsFlashlightActive ? 1f : 0f, dt * 4.5f);
            _nvgAlpha = Mathf.MoveTowards(_nvgAlpha, IsNvgActive ? 1f : 0f, dt * 3.5f);
            _redFlareAlpha = Mathf.MoveTowards(_redFlareAlpha, IsRedFlareActive ? 1f : 0f, dt * 2.2f);
            _flashbangAlpha = FlashbangTimer > 0f ? Mathf.Pow(Mathf.Clamp01(FlashbangTimer / 2.2f), 1.6f) : 0f;

            UpdateFlashlightBeamAndSpot(pc);

            Shader.SetGlobalFloat(PropNvgStrength, _nvgAlpha);
            Shader.SetGlobalFloat(PropRedFlareStrength, _redFlareAlpha);
            Shader.SetGlobalFloat(PropFlashbangStrength, _flashbangAlpha);

            // Apply Tactical Flashlight dazzle slow & AlienInvisible reveal every 0.25s
            // (Authoritative on Host/Offline for both local & remote teammates' flashlights; Client runs stealth reveal locally)
            if (HasAnyActiveFlashlightInStage())
            {
                _dazzleTickTimer -= dt;
                if (_dazzleTickTimer <= 0f)
                {
                    _dazzleTickTimer = 0.25f;
                    ApplyFlashlightConeEffects();
                }
            }
        }

        private void UpdateFlashlightBeamAndSpot(PlayerController pc)
        {
            Camera cam = Camera.main;
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);

            if (_flashlightAlpha <= 0.01f || pc == null)
            {
                Shader.SetGlobalVector(PropFlashlightDir, Vector4.zero);
                if (_flashlightObj != null && _flashlightObj.activeSelf) _flashlightObj.SetActive(false);
            }
            else
            {
                Vector3 aimDir = GetPlayerAimFlatDir(pc);
                Vector2 screenDir = new Vector2(0f, 1f);
                if (cam != null)
                {
                    Vector3 p0 = cam.WorldToViewportPoint(pc.transform.position);
                    Vector3 p1 = cam.WorldToViewportPoint(pc.transform.position + aimDir * 4f);
                    Vector2 delta = new Vector2((p1.x - p0.x) * aspect, p1.y - p0.y);
                    if (delta.sqrMagnitude > 0.0001f) screenDir = delta.normalized;
                }

                float rangeMult = FlashlightRangeMultiplier;
                Shader.SetGlobalVector(PropFlashlightDir, new Vector4(screenDir.x, screenDir.y, 0.72f * rangeMult, _flashlightAlpha));

                // 3D Tactical Cone Flashlight Rig (Volumetric Forward Cone Mesh + Downward-Angled SpotLight)
                if (_flashlightObj == null)
                {
                    _flashlightObj = CreateFlashlightConeRig(null, "TacticalFlashlightRig", out _flashlightSpot, out _flashlightConeMat);
                    DontDestroyOnLoad(_flashlightObj);
                }

                if (!_flashlightObj.activeSelf) _flashlightObj.SetActive(true);
                _flashlightObj.transform.position = pc.transform.position;
                _flashlightObj.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
                UpdateFlashlightRigIntensity(_flashlightSpot, _flashlightConeMat, _flashlightAlpha, rangeMult);
            }

            // Sync up to 2 Co-op teammates' active forward flashlight cones into NightDarknessOverlay shader!
            UpdateRemoteFlashlightShaderCones(cam, aspect);
        }

        private void UpdateRemoteFlashlightShaderCones(Camera cam, float aspect)
        {
            Vector4 pos0 = Vector4.zero, dir0 = Vector4.zero;
            Vector4 pos1 = Vector4.zero, dir1 = Vector4.zero;

            var allPlayers = PlayerRegistry.AllPlayers;
            if (cam != null && allPlayers != null)
            {
                int slot = 0;
                for (int i = 0; i < allPlayers.Count && slot < 2; i++)
                {
                    PlayerController p = allPlayers[i];
                    if (p == null || !p.IsRemotePlayer || !p.IsRemoteFlashlightOn || !p.IsInSameStageAsLocalPlayer || p.IsDowned || !p.gameObject.activeInHierarchy)
                        continue;

                    Vector3 aim = p.AimDirection.sqrMagnitude > 0.01f ? p.AimDirection : p.transform.forward;
                    aim.y = 0f;
                    if (aim.sqrMagnitude < 0.01f) aim = Vector3.forward;
                    aim.Normalize();

                    Vector3 vp0 = cam.WorldToViewportPoint(p.transform.position);
                    if (vp0.z <= 0f) continue;
                    Vector3 vp1 = cam.WorldToViewportPoint(p.transform.position + aim * 4f);
                    Vector2 delta = new Vector2((vp1.x - vp0.x) * aspect, vp1.y - vp0.y);
                    if (delta.sqrMagnitude <= 0.0001f) continue;
                    Vector2 sDir = delta.normalized;

                    if (slot == 0)
                    {
                        pos0 = new Vector4(vp0.x, vp0.y, 0.65f, 1f);
                        dir0 = new Vector4(sDir.x, sDir.y, 0f, 0f);
                    }
                    else
                    {
                        pos1 = new Vector4(vp0.x, vp0.y, 0.65f, 1f);
                        dir1 = new Vector4(sDir.x, sDir.y, 0f, 0f);
                    }
                    slot++;
                }
            }

            Shader.SetGlobalVector(PropRemoteFlashlightPos0, pos0);
            Shader.SetGlobalVector(PropRemoteFlashlightDir0, dir0);
            Shader.SetGlobalVector(PropRemoteFlashlightPos1, pos1);
            Shader.SetGlobalVector(PropRemoteFlashlightDir1, dir1);
        }

        /// <summary>
        /// Builds a clean 3D Tactical Flashlight SpotLight rig (zero hazy cone mesh; crisp cone visibility is opened
        /// directly through the night darkness overlay) shared by both Local & Co-op teammates.
        /// </summary>
        public static GameObject CreateFlashlightConeRig(Transform parent, string name, out Light spotLight, out Material coneMat)
        {
            GameObject root = new GameObject(name);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }

            // Clean 3D SpotLight clearly in front of the player to illuminate 3D ground, props & enemies inside the darkness cone cutout
            GameObject spotObj = new GameObject("SpotLight");
            spotObj.transform.SetParent(root.transform, false);
            spotObj.transform.localPosition = new Vector3(0f, 1.45f, 0.75f);
            spotObj.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            spotLight = spotObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = new Color(0.96f, 0.98f, 1.0f);
            spotLight.spotAngle = 56f;
            spotLight.innerSpotAngle = 24f;
            spotLight.range = 15f;
            spotLight.intensity = 16f;
            spotLight.shadows = LightShadows.None;

            coneMat = null;
            return root;
        }

        public static void UpdateFlashlightRigIntensity(Light spotLight, Material coneMat, float alpha01, float rangeMultiplier = 1f)
        {
            float a = Mathf.Clamp01(alpha01);
            float rm = Mathf.Clamp(rangeMultiplier, 0.5f, 1.25f);
            float dimMult = rm < 0.99f ? 0.78f : 1f;

            if (spotLight != null)
            {
                spotLight.range = 15f * rm;
                spotLight.intensity = 16f * a * dimMult;
            }
        }

        private void ApplyFlashlightConeEffects()
        {
            if (GameManager.Instance == null || GameManager.Instance.ActiveEnemies == null) return;
            var enemies = GameManager.Instance.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                GameObject e = enemies[i];
                if (e == null || !e.activeInHierarchy) continue;
                if (!IsPointIlluminatedByFlashlight(e.transform.position)) continue;

                AlienAI alien = e.GetComponent<AlienAI>();
                if (alien != null)
                {
                    alien.ForceRevealFromStealth(0.65f);
                }

                // Gently dazzle/slow enemies caught directly inside the bright beam
                Rigidbody rb = e.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    Vector3 v = rb.linearVelocity;
                    rb.linearVelocity = new Vector3(v.x * 0.80f, v.y, v.z * 0.80f);
                }
            }
        }

        private static Vector3 GetPlayerAimFlatDir(PlayerController pc)
        {
            if (pc == null) return Vector3.forward;

            // Keep flashlight locked to the character's facing direction when a UI popup/inventory is open or sitting/sleeping
            bool uiBlockingAim = (InventoryUI.Instance != null && InventoryUI.Instance.IsOpen) ||
                                 (PopUpManager.Instance != null && PopUpManager.Instance.HasActivePopUps) ||
                                 pc.IsSitting || pc.IsSleeping;
            if (!uiBlockingAim)
            {
                Camera cam = Camera.main;
                if (cam != null && UnityEngine.InputSystem.Mouse.current != null)
                {
                    Vector2 mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                    Ray ray = cam.ScreenPointToRay(mousePos);
                    Plane ground = new Plane(Vector3.up, new Vector3(0f, pc.transform.position.y, 0f));
                    if (ground.Raycast(ray, out float enter))
                    {
                        Vector3 dir = ray.GetPoint(enter) - pc.transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.01f) return dir.normalized;
                    }
                }
            }

            Vector3 aim = pc.AimDirection.sqrMagnitude > 0.01f ? pc.AimDirection : pc.transform.forward;
            aim.y = 0f;
            return aim.sqrMagnitude > 0.01f ? aim.normalized : Vector3.forward;
        }

        private void CleanupFlashlight()
        {
            if (_flashlightObj != null)
            {
                Destroy(_flashlightObj);
                _flashlightObj = null;
                _flashlightSpot = null;
            }
            if (_flashlightConeMat != null)
            {
                Destroy(_flashlightConeMat);
                _flashlightConeMat = null;
            }
        }

        private void CleanupSkyFlare()
        {
            if (_redSkyFlareCoroutine != null)
            {
                StopCoroutine(_redSkyFlareCoroutine);
                _redSkyFlareCoroutine = null;
            }
            if (_redSkyFlareRoot != null)
            {
                Destroy(_redSkyFlareRoot);
                _redSkyFlareRoot = null;
                _redSkyFlareLight = null;
                _redSkyFlareSpotLight = null;
            }
            if (_redSkyFlareGroundPool != null)
            {
                Destroy(_redSkyFlareGroundPool);
                _redSkyFlareGroundPool = null;
            }
            if (_redSkyFlareGroundMat != null)
            {
                Destroy(_redSkyFlareGroundMat);
                _redSkyFlareGroundMat = null;
            }
        }

        private void Cleanup3DLights()
        {
            CleanupFlashlight();
            CleanupSkyFlare();
            DestroyThermalOutlineSystem();
        }

        // =========================================================================
        //  THERMAL BIO-VISOR: 3D RED ENEMY OUTLINER THROUGH DARKNESS & OBSTACLES
        // =========================================================================

        private void LateUpdate()
        {
            if (!IsGameplaySceneActive() || !IsThermalVisorActive)
            {
                if (_activeThermalShells.Count > 0 ||
                    (_thermalOutlineCam != null && _thermalOutlineCam.enabled) ||
                    (_thermalOverlayCanvasObj != null && _thermalOverlayCanvasObj.activeSelf))
                {
                    DisableAndClearThermalOutlines();
                }
                return;
            }

            Camera mainCam = Camera.main;
            if (mainCam == null) return;

            EnsureThermalOutlineSystem(mainCam);
            if (_thermalOutlineCam == null || _thermalOverlayCanvasObj == null) return;

            // Keep MainCamera from ever rendering the Layer-31 thermal outline shells
            int layerBit = 1 << ThermalOutlineLayer;
            if ((mainCam.cullingMask & layerBit) != 0)
            {
                mainCam.cullingMask &= ~layerBit;
            }

            // Resize RT cleanly if window resolution changed
            int targetW = Mathf.Max(256, Screen.width);
            int targetH = Mathf.Max(256, Screen.height);
            if (_thermalRenderTex == null || _thermalRenderTex.width != targetW || _thermalRenderTex.height != targetH)
            {
                RecreateThermalRenderTexture(targetW, targetH);
            }

            // Mirror MainCamera transform & projection in LateUpdate (zero 1-frame outline lag!)
            Transform srcT = mainCam.transform;
            Transform dstT = _thermalOutlineCam.transform;
            dstT.SetPositionAndRotation(srcT.position, srcT.rotation);
            _thermalOutlineCam.fieldOfView = mainCam.fieldOfView;
            _thermalOutlineCam.orthographic = mainCam.orthographic;
            _thermalOutlineCam.orthographicSize = mainCam.orthographicSize;
            _thermalOutlineCam.nearClipPlane = mainCam.nearClipPlane;
            _thermalOutlineCam.farClipPlane = mainCam.farClipPlane;
            _thermalOutlineCam.aspect = mainCam.aspect;

            if (!_thermalOutlineCam.enabled) _thermalOutlineCam.enabled = true;
            if (!_thermalOverlayCanvasObj.activeSelf) _thermalOverlayCanvasObj.SetActive(true);

            _thermalSyncTimer -= Time.unscaledDeltaTime;
            if (_thermalSyncTimer <= 0f)
            {
                _thermalSyncTimer = 0.15f;
                SyncThermalEnemyOutlineShells();
            }
        }

        private void EnsureThermalOutlineSystem(Camera mainCam)
        {
            if (_thermalDepthMaskMat == null)
            {
                Shader maskShader = Shader.Find("TheLastEmpire/ThermalEnemyDepthMask");
                if (maskShader != null)
                {
                    _thermalDepthMaskMat = new Material(maskShader) { name = "ThermalEnemyDepthMask_Inst" };
                }
            }

            if (_thermalOutlineRedMat == null)
            {
                Shader outlineShader = Shader.Find("TheLastEmpire/ThermalEnemyOutline")
                                    ?? Shader.Find("TheLastEmpire/CharacterToonOutline");
                if (outlineShader != null)
                {
                    _thermalOutlineRedMat = new Material(outlineShader) { name = "ThermalEnemyOutlineRed_Inst" };
                    _thermalOutlineRedMat.SetColor("_OutlineColor", new Color(1.0f, 0.14f, 0.10f, 1.0f));
                    _thermalOutlineRedMat.SetFloat("_OutlineWidth", 0.024f);
                    _thermalOutlineRedMat.SetFloat("_ScreenSpaceScale", 0.0032f);
                    _thermalOutlineRedMat.SetFloat("_MinWorldWidth", 0.016f);
                    _thermalOutlineRedMat.SetFloat("_MaxWorldWidth", 0.068f);
                }
            }

            if (_thermalOutlineRedMat == null) return;

            if (_thermalOutlineCam == null)
            {
                GameObject camObj = new GameObject("[ThermalOutlineCamera]");
                DontDestroyOnLoad(camObj);
                _thermalOutlineCam = camObj.AddComponent<Camera>();
                _thermalOutlineCam.cullingMask = 1 << ThermalOutlineLayer;
                _thermalOutlineCam.clearFlags = CameraClearFlags.SolidColor;
                _thermalOutlineCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _thermalOutlineCam.depth = -100f;
                _thermalOutlineCam.allowHDR = false;
                _thermalOutlineCam.allowMSAA = false;
                _thermalOutlineCam.useOcclusionCulling = false;

                UniversalAdditionalCameraData urpData = _thermalOutlineCam.GetUniversalAdditionalCameraData();
                if (urpData != null)
                {
                    urpData.renderType = CameraRenderType.Base;
                    urpData.renderPostProcessing = false;
                    urpData.renderShadows = false;
                    urpData.requiresColorOption = CameraOverrideOption.Off;
                    urpData.requiresDepthOption = CameraOverrideOption.Off;
                    urpData.stopNaN = false;
                    urpData.dithering = false;
                    urpData.antialiasing = AntialiasingMode.None;
                }
            }

            if (_thermalOverlayCanvasObj == null)
            {
                _thermalOverlayCanvasObj = new GameObject("[ThermalOutlineOverlay]");
                DontDestroyOnLoad(_thermalOverlayCanvasObj);

                Canvas canvas = _thermalOverlayCanvasObj.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 96; // Directly ABOVE NightDarknessOverlay (95) and BELOW Inventory (99) / MainHUD (100)

                GameObject rawObj = new GameObject("ThermalOutlineRawImage");
                rawObj.transform.SetParent(_thermalOverlayCanvasObj.transform, false);
                _thermalOverlayRawImage = rawObj.AddComponent<RawImage>();
                _thermalOverlayRawImage.color = Color.white;
                _thermalOverlayRawImage.raycastTarget = false;

                RectTransform rt = _thermalOverlayRawImage.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }

            if (_thermalRenderTex == null)
            {
                RecreateThermalRenderTexture(Mathf.Max(256, Screen.width), Mathf.Max(256, Screen.height));
            }
        }

        private void RecreateThermalRenderTexture(int width, int height)
        {
            if (_thermalOutlineCam != null) _thermalOutlineCam.targetTexture = null;
            if (_thermalOverlayRawImage != null) _thermalOverlayRawImage.texture = null;
            if (_thermalRenderTex != null)
            {
                _thermalRenderTex.Release();
                Destroy(_thermalRenderTex);
                _thermalRenderTex = null;
            }

            _thermalRenderTex = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "ThermalEnemyOutlineRT",
                antiAliasing = 1,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false
            };
            _thermalRenderTex.Create();

            if (_thermalOutlineCam != null) _thermalOutlineCam.targetTexture = _thermalRenderTex;
            if (_thermalOverlayRawImage != null) _thermalOverlayRawImage.texture = _thermalRenderTex;
        }

        private void SyncThermalEnemyOutlineShells()
        {
            if (_thermalOutlineRedMat == null) return;

            var activeList = GameManager.Instance != null ? GameManager.Instance.ActiveEnemies : null;

            // 1. Remove shells for dead, inactive, or despawned/pooled enemies
            _thermalStaleKeys.Clear();
            foreach (var kvp in _activeThermalShells)
            {
                GameObject enemy = kvp.Key;
                bool keep = enemy != null && enemy.activeInHierarchy;
                if (keep)
                {
                    Health h = enemy.GetComponent<Health>();
                    if (h != null && h.IsDead) keep = false;
                }
                if (!keep)
                {
                    _thermalStaleKeys.Add(enemy);
                }
            }
            for (int i = 0; i < _thermalStaleKeys.Count; i++)
            {
                GameObject key = _thermalStaleKeys[i];
                if (_activeThermalShells.TryGetValue(key, out List<GameObject> shells))
                {
                    for (int s = 0; s < shells.Count; s++)
                    {
                        if (shells[s] != null) Destroy(shells[s]);
                    }
                    _activeThermalShells.Remove(key);
                }
            }

            if (activeList == null) return;

            // 2. Attach red outline shells to newly spawned/active alive enemies
            for (int i = 0; i < activeList.Count; i++)
            {
                GameObject enemy = activeList[i];
                if (enemy == null || !enemy.activeInHierarchy) continue;
                if (_activeThermalShells.ContainsKey(enemy)) continue;

                Health h = enemy.GetComponent<Health>();
                if (h != null && h.IsDead) continue;

                List<GameObject> created = BuildThermalShellsForEnemy(enemy);
                if (created.Count > 0)
                {
                    _activeThermalShells[enemy] = created;
                }
            }
        }

        private List<GameObject> BuildThermalShellsForEnemy(GameObject enemy)
        {
            var shells = new List<GameObject>();
            SkinnedMeshRenderer[] skinned = enemy.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            bool hasRiggedBody = false;

            for (int i = 0; i < skinned.Length; i++)
            {
                SkinnedMeshRenderer src = skinned[i];
                if (src == null || src.sharedMesh == null) continue;
                if (ShouldSkipThermalRenderer(src, skipPrimitives: true)) continue;

                Mesh smoothMesh = CharacterToonOutline.GetOrCreateSmoothNormalMesh(src.sharedMesh) ?? src.sharedMesh;
                hasRiggedBody = true;

                if (_thermalDepthMaskMat != null)
                {
                    shells.Add(CreateSkinnedThermalShell(src, src.sharedMesh, _thermalDepthMaskMat, ThermalShellPrefix + "Mask_" + src.gameObject.name));
                }
                shells.Add(CreateSkinnedThermalShell(src, smoothMesh, _thermalOutlineRedMat, ThermalShellPrefix + "Rim_" + src.gameObject.name));
            }

            // Include static MeshRenderers (e.g. Robots, Drones, static enemy props) while skipping primitive placeholders on rigged enemies
            MeshRenderer[] statics = enemy.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < statics.Length; i++)
            {
                MeshRenderer src = statics[i];
                if (src == null) continue;
                if (ShouldSkipThermalRenderer(src, skipPrimitives: hasRiggedBody)) continue;

                MeshFilter mf = src.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Mesh smoothMesh = CharacterToonOutline.GetOrCreateSmoothNormalMesh(mf.sharedMesh) ?? mf.sharedMesh;
                if (_thermalDepthMaskMat != null)
                {
                    shells.Add(CreateStaticThermalShell(src, mf.sharedMesh, _thermalDepthMaskMat, ThermalShellPrefix + "Mask_" + src.gameObject.name));
                }
                shells.Add(CreateStaticThermalShell(src, smoothMesh, _thermalOutlineRedMat, ThermalShellPrefix + "Rim_" + src.gameObject.name));
            }

            return shells;
        }

        private static GameObject CreateSkinnedThermalShell(SkinnedMeshRenderer src, Mesh mesh, Material mat, string name)
        {
            GameObject shellObj = new GameObject(name);
            shellObj.transform.SetParent(src.transform, false);
            shellObj.transform.localPosition = Vector3.zero;
            shellObj.transform.localRotation = Quaternion.identity;
            shellObj.transform.localScale = Vector3.one;
            shellObj.layer = ThermalOutlineLayer;

            SkinnedMeshRenderer dst = shellObj.AddComponent<SkinnedMeshRenderer>();
            dst.sharedMesh = mesh;
            dst.bones = src.bones;
            dst.rootBone = src.rootBone;
            dst.localBounds = src.localBounds;
            dst.updateWhenOffscreen = true;
            dst.quality = src.quality;
            dst.shadowCastingMode = ShadowCastingMode.Off;
            dst.receiveShadows = false;
            dst.lightProbeUsage = LightProbeUsage.Off;
            dst.reflectionProbeUsage = ReflectionProbeUsage.Off;

            int subCount = Mathf.Max(1, mesh.subMeshCount);
            Material[] mats = new Material[subCount];
            for (int s = 0; s < subCount; s++) mats[s] = mat;
            dst.sharedMaterials = mats;
            return shellObj;
        }

        private static GameObject CreateStaticThermalShell(MeshRenderer src, Mesh mesh, Material mat, string name)
        {
            GameObject shellObj = new GameObject(name);
            shellObj.transform.SetParent(src.transform, false);
            shellObj.transform.localPosition = Vector3.zero;
            shellObj.transform.localRotation = Quaternion.identity;
            shellObj.transform.localScale = Vector3.one;
            shellObj.layer = ThermalOutlineLayer;

            MeshFilter dstMf = shellObj.AddComponent<MeshFilter>();
            dstMf.sharedMesh = mesh;

            MeshRenderer dstMr = shellObj.AddComponent<MeshRenderer>();
            dstMr.shadowCastingMode = ShadowCastingMode.Off;
            dstMr.receiveShadows = false;
            dstMr.lightProbeUsage = LightProbeUsage.Off;
            dstMr.reflectionProbeUsage = ReflectionProbeUsage.Off;

            int subCount = Mathf.Max(1, mesh.subMeshCount);
            Material[] mats = new Material[subCount];
            for (int s = 0; s < subCount; s++) mats[s] = mat;
            dstMr.sharedMaterials = mats;
            return shellObj;
        }

        private static bool ShouldSkipThermalRenderer(Renderer r, bool skipPrimitives)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) return true;
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) return true;

            string rawName = r.gameObject.name;
            if (rawName.StartsWith("_ToonOutlineShell_") || rawName.StartsWith(ThermalShellPrefix)) return true;

            string n = rawName.ToLowerInvariant();
            if (n.Contains("shadow") || n.Contains("vfx") || n.Contains("effect") || n.Contains("muzzle") ||
                n.Contains("flash") || n.Contains("trail") || n.Contains("flame") || n.Contains("glow") ||
                n.Contains("ring") || n.Contains("marker") || n.Contains("indicator") || n.Contains("beam") ||
                n.Contains("canvas") || n.Contains("text") || n.Contains("collider") || n.Contains("trigger") ||
                n.Contains("range") || n.Contains("aura") || n.Contains("telegraph") || n.Contains("decal") ||
                n.Contains("hp") || n.Contains("healthbar") || n.Contains("warning"))
            {
                return true;
            }

            if (skipPrimitives)
            {
                Mesh msh = null;
                if (r is SkinnedMeshRenderer smr) msh = smr.sharedMesh;
                else if (r is MeshRenderer)
                {
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    if (mf != null) msh = mf.sharedMesh;
                }
                if (msh != null)
                {
                    string mn = msh.name;
                    if (mn == "Capsule" || mn == "Sphere" || mn == "Cube" || mn == "Cylinder" || mn == "Quad" || mn == "Plane")
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void DisableAndClearThermalOutlines()
        {
            foreach (var kvp in _activeThermalShells)
            {
                List<GameObject> shells = kvp.Value;
                if (shells == null) continue;
                for (int i = 0; i < shells.Count; i++)
                {
                    if (shells[i] != null) Destroy(shells[i]);
                }
            }
            _activeThermalShells.Clear();
            _thermalSyncTimer = 0f;

            if (_thermalOutlineCam != null) _thermalOutlineCam.enabled = false;
            if (_thermalOverlayCanvasObj != null && _thermalOverlayCanvasObj.activeSelf)
            {
                _thermalOverlayCanvasObj.SetActive(false);
            }
        }

        private void DestroyThermalOutlineSystem()
        {
            DisableAndClearThermalOutlines();

            if (_thermalOutlineCam != null)
            {
                _thermalOutlineCam.targetTexture = null;
                Destroy(_thermalOutlineCam.gameObject);
                _thermalOutlineCam = null;
            }
            if (_thermalOverlayCanvasObj != null)
            {
                Destroy(_thermalOverlayCanvasObj);
                _thermalOverlayCanvasObj = null;
                _thermalOverlayRawImage = null;
            }
            if (_thermalRenderTex != null)
            {
                _thermalRenderTex.Release();
                Destroy(_thermalRenderTex);
                _thermalRenderTex = null;
            }
            if (_thermalDepthMaskMat != null)
            {
                Destroy(_thermalDepthMaskMat);
                _thermalDepthMaskMat = null;
            }
            if (_thermalOutlineRedMat != null)
            {
                Destroy(_thermalOutlineRedMat);
                _thermalOutlineRedMat = null;
            }
        }

        private void ShowToast(string msg, Color col)
        {
            _toastText = msg;
            _toastColor = col;
            _toastTimer = 3.2f;
        }

        // =========================================================================
        //  HUD: ACTIVE NIGHT BUFF PILLS + THERMAL BIO-VISOR ENEMY TRACKERS
        // =========================================================================

        private void EnsureGuiStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_pillStyle == null)
            {
                _pillStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 13,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
            if (_toastStyle == null)
            {
                _toastStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 15,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
        }

        private void OnGUI()
        {
            if (!IsGameplaySceneActive()) return;

            bool anyBuff = IsFlashlightActive || IsNvgActive || IsRedFlareActive || IsThermalVisorActive;
            if (!anyBuff && _toastTimer <= 0f) return;

            EnsureGuiStyles();
            Color prev = GUI.color;

            // Active Night Combat Buff Timer Pills (Top-Right below clock)
            // (Thermal Bio-Visor now renders real 3D glowing red enemy outlines through darkness via [ThermalOutlineOverlay]!)
            // Skip duplicating whichever device is already shown on NightVision_HUD
            if (anyBuff)
            {
                bool hudShowing = _nightVisionHud != null && DisplayedGearType != NightGearType.None && GetGearEnergy(DisplayedGearType) > 0.001f;
                float px = Screen.width - 236f;
                float py = 112f;

                if (IsFlashlightActive && (!hudShowing || DisplayedGearType != NightGearType.TacticalFlashlight))
                {
                    DrawBuffPill(new Rect(px, py, 220f, 24f), $"FLASHLIGHT  {Mathf.CeilToInt(FlashlightEnergy)}/100", new Color(1f, 0.90f, 0.45f));
                    py += 28f;
                }
                if (IsNvgActive && (!hudShowing || DisplayedGearType != NightGearType.NightVisionGoggles))
                {
                    DrawBuffPill(new Rect(px, py, 220f, 24f), $"NVG (+15% CRIT)  {Mathf.CeilToInt(NvgEnergy)}/100", new Color(0.30f, 1f, 0.45f));
                    py += 28f;
                }
                if (IsRedFlareActive)
                {
                    DrawBuffPill(new Rect(px, py, 220f, 24f), $"RED FLARE (+15% DMG)  {RedFlareTimer:F0}s", new Color(1f, 0.30f, 0.25f));
                    py += 28f;
                }
                if (IsThermalVisorActive && (!hudShowing || DisplayedGearType != NightGearType.ThermalBioVisor))
                {
                    DrawBuffPill(new Rect(px, py, 220f, 24f), $"THERMAL (+20% ALIEN)  {Mathf.CeilToInt(ThermalVisorEnergy)}/100", new Color(1f, 0.56f, 0.16f));
                }
            }

            // 3. Activation Toast Banner
            if (_toastTimer > 0f && !string.IsNullOrEmpty(_toastText))
            {
                float alpha = Mathf.Clamp01(_toastTimer / 0.5f);
                float w = Mathf.Min(500f, Screen.width * 0.52f);
                Rect tr = new Rect((Screen.width - w) * 0.5f, Screen.height - 135f, w, 30f);
                GUI.color = new Color(0.05f, 0.05f, 0.08f, 0.80f * alpha);
                GUI.DrawTexture(tr, _whiteTex);
                _toastStyle.normal.textColor = new Color(_toastColor.r, _toastColor.g, _toastColor.b, alpha);
                GUI.color = Color.white;
                GUI.Label(tr, _toastText, _toastStyle);
            }

            GUI.color = prev;
        }

        private void DrawBuffPill(Rect rect, string text, Color accent)
        {
            GUI.color = new Color(0.05f, 0.06f, 0.09f, 0.82f);
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = accent;
            GUI.DrawTexture(new Rect(rect.x, rect.y, 4f, rect.height), _whiteTex);
            _pillStyle.normal.textColor = accent;
            GUI.color = Color.white;
            GUI.Label(rect, text, _pillStyle);
        }
    }
}
