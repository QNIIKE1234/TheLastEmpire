using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TheLastEmpire.Network;

namespace TheLastEmpire
{
    /// <summary>
    /// GameAudioManager - Core Post-Apocalyptic Audio Engine for The Last Empire.
    /// - Lonely desolate wasteland wind ambient ONLY (zero BGM / musical tracks).
    /// - Pooled zero-GC SFX voice ring with smooth top-down distance attenuation & stereo panning.
    /// - Supports Footsteps (concrete + stairs), Stair Climb Up/Down, per-weapon Gunshots,
    ///   Door Open/Close (buildings + placed DoorBuildings), and Metal Toolbox Craft Complete.
    /// - Fully respects SettingManager (Master, BGM/Ambient, SFX) and Co-op spatial isolation.
    /// </summary>
    public enum EnemyAudioFaction
    {
        Zombie = 0,
        Robot = 1,
        Alien = 2
    }

    public class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance
        {
            get
            {
                if (_instance == null) EnsureExists();
                return _instance;
            }
        }
        private static GameAudioManager _instance;
        public static bool HasInstance => _instance != null;

        private const int VoicePoolSize = 10;

        // Cached AudioClips loaded once from Assets/Resources/Audio/
        private AudioClip[] _footstepClips;
        private AudioClip[] _stairStepClips;
        private AudioClip _stairClimbUpClip;
        private AudioClip _stairClimbDownClip;

        private AudioClip _gunPistolClip;
        private AudioClip _gunRifleClip;
        private AudioClip _gunShotgunClip;
        private AudioClip _gunSniperClip;
        private AudioClip _gunCrossbowClip;
        private AudioClip _gunRocketClip;
        private AudioClip _gunFlamethrowerClip;

        private AudioClip _doorOpenClip;
        private AudioClip _doorCloseClip;
        private AudioClip _lootOpenClip;
        private AudioClip _craftCompleteClip;
        private AudioClip _uiClickClip;
        private AudioClip _lonelyWindClip;

        private AudioClip[] _meleeSlashClips;
        private AudioClip _meleeSlashHitClip;
        private AudioClip[] _meleeBluntSwingClips;
        private AudioClip _meleeBluntHitClip;
        private AudioClip[] _cycloneSpinClips;
        private AudioClip _bulletDeflectClip;

        private AudioClip _bossChargeClip;
        private AudioClip _bossStompClip;
        private AudioClip _bossExplodeClip;

        private AudioClip _enemyHitClip;
        private AudioClip[] _zombieIdleClips;
        private AudioClip[] _zombieAttackClips;
        private AudioClip[] _robotIdleClips;
        private AudioClip[] _robotAttackClips;
        private AudioClip[] _alienIdleClips;
        private AudioClip[] _alienAttackClips;

        private AudioSource _windSource;
        private AudioSource[] _sfxVoices;
        private int _nextVoiceIndex = 0;

        private int _lastFootstepIndex = -1;
        private int _lastStairStepIndex = -1;
        private int _lastSlashIndex = -1;
        private int _lastBluntSwingIndex = -1;
        private int _lastCycloneIndex = -1;
        private int _lastZombieIdleIdx = -1;
        private int _lastZombieAtkIdx = -1;
        private int _lastRobotIdleIdx = -1;
        private int _lastRobotAtkIdx = -1;
        private int _lastAlienIdleIdx = -1;
        private int _lastAlienAtkIdx = -1;

        private float _lastFlamethrowerSfxTime = -10f;
        private float _lastUiClickTime = -10f;
        private float _lastEnemyHitSfxTime = -10f;
        private float _lastEnemyIdleVocalTime = -10f;
        private float _lastEnemyAttackSfxTime = -10f;
        private float _currentWindVolume = 0f;
        private float _currentWindPitch = 1f;

        private PointerEventData _uiPointerData;
        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>(12);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            EnsureExists();
        }

        public static GameAudioManager EnsureExists()
        {
            if (_instance != null) return _instance;

            GameAudioManager existing = FindFirstObjectByType<GameAudioManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            GameObject go = new GameObject("[GameAudioManager]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameAudioManager>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else if (_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            LoadAllClips();
            BuildAudioSources();
            StartLonelyWindAmbient();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void LoadAllClips()
        {
            _footstepClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Footstep_01"),
                Resources.Load<AudioClip>("Audio/SFX_Footstep_02"),
                Resources.Load<AudioClip>("Audio/SFX_Footstep_03"),
                Resources.Load<AudioClip>("Audio/SFX_Footstep_04")
            };

            _stairStepClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_StairStep_01"),
                Resources.Load<AudioClip>("Audio/SFX_StairStep_02"),
                Resources.Load<AudioClip>("Audio/SFX_StairStep_03")
            };

            _stairClimbUpClip = Resources.Load<AudioClip>("Audio/SFX_StairClimb_Up");
            _stairClimbDownClip = Resources.Load<AudioClip>("Audio/SFX_StairClimb_Down");

            _gunPistolClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Pistol");
            _gunRifleClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Rifle");
            _gunShotgunClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Shotgun");
            _gunSniperClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Sniper");
            _gunCrossbowClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Crossbow");
            _gunRocketClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Rocket");
            _gunFlamethrowerClip = Resources.Load<AudioClip>("Audio/SFX_Gunshot_Flamethrower");

            _doorOpenClip = Resources.Load<AudioClip>("Audio/SFX_Door_Open");
            _doorCloseClip = Resources.Load<AudioClip>("Audio/SFX_Door_Close");
            _lootOpenClip = Resources.Load<AudioClip>("Audio/SFX_Loot_Open");
            _craftCompleteClip = Resources.Load<AudioClip>("Audio/SFX_Craft_Complete");
            _uiClickClip = Resources.Load<AudioClip>("Audio/SFX_UI_Click");
            _lonelyWindClip = Resources.Load<AudioClip>("Audio/AMB_LonelyWind_Loop");

            _meleeSlashClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Melee_Slash_01"),
                Resources.Load<AudioClip>("Audio/SFX_Melee_Slash_02")
            };
            _meleeSlashHitClip = Resources.Load<AudioClip>("Audio/SFX_Melee_SlashHit");

            _meleeBluntSwingClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Melee_BluntSwing_01"),
                Resources.Load<AudioClip>("Audio/SFX_Melee_BluntSwing_02")
            };
            _meleeBluntHitClip = Resources.Load<AudioClip>("Audio/SFX_Melee_BluntHit");

            _cycloneSpinClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Skill_CycloneSpin_01"),
                Resources.Load<AudioClip>("Audio/SFX_Skill_CycloneSpin_02")
            };
            _bulletDeflectClip = Resources.Load<AudioClip>("Audio/SFX_Skill_BulletDeflect");

            _bossChargeClip = Resources.Load<AudioClip>("Audio/SFX_Boss_Charge");
            _bossStompClip = Resources.Load<AudioClip>("Audio/SFX_Boss_Stomp");
            _bossExplodeClip = Resources.Load<AudioClip>("Audio/SFX_Boss_Explode");

            _enemyHitClip = Resources.Load<AudioClip>("Audio/SFX_Enemy_Hit");
            _zombieIdleClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Zombie_Idle_01"),
                Resources.Load<AudioClip>("Audio/SFX_Zombie_Idle_02")
            };
            _zombieAttackClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Zombie_Attack_01"),
                Resources.Load<AudioClip>("Audio/SFX_Zombie_Attack_02")
            };
            _robotIdleClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Robot_Idle_01"),
                Resources.Load<AudioClip>("Audio/SFX_Robot_Idle_02")
            };
            _robotAttackClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Robot_Attack_01"),
                Resources.Load<AudioClip>("Audio/SFX_Robot_Attack_02")
            };
            _alienIdleClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Alien_Idle_01"),
                Resources.Load<AudioClip>("Audio/SFX_Alien_Idle_02")
            };
            _alienAttackClips = new AudioClip[]
            {
                Resources.Load<AudioClip>("Audio/SFX_Alien_Attack_01"),
                Resources.Load<AudioClip>("Audio/SFX_Alien_Attack_02")
            };
        }

        private void BuildAudioSources()
        {
            _windSource = gameObject.AddComponent<AudioSource>();
            _windSource.loop = true;
            _windSource.playOnAwake = false;
            _windSource.spatialBlend = 0f;
            _windSource.priority = 200;
            _windSource.volume = 0f;

            _sfxVoices = new AudioSource[VoicePoolSize];
            for (int i = 0; i < VoicePoolSize; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.priority = 128;
                _sfxVoices[i] = src;
            }
        }

        private void StartLonelyWindAmbient()
        {
            if (_windSource == null || _lonelyWindClip == null) return;
            _windSource.clip = _lonelyWindClip;
            _windSource.volume = 0f;
            _windSource.Play();
        }

        private void Update()
        {
            UpdateLonelyWindMix();
            UpdateGlobalUiButtonClickSfx();
        }

        private void UpdateGlobalUiButtonClickSfx()
        {
            if (_uiClickClip == null) return;

            bool clicked = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            Vector2 pointerPos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (!clicked && Input.GetMouseButtonDown(0))
            {
                clicked = true;
                pointerPos = Input.mousePosition;
            }
#endif
            if (!clicked) return;

            EventSystem es = EventSystem.current;
            if (es == null) return;

            if (_uiPointerData == null || _uiPointerData.currentInputModule != es.currentInputModule)
            {
                _uiPointerData = new PointerEventData(es);
            }
            _uiPointerData.position = pointerPos;
            _uiRaycastResults.Clear();
            es.RaycastAll(_uiPointerData, _uiRaycastResults);

            for (int i = 0; i < _uiRaycastResults.Count; i++)
            {
                GameObject go = _uiRaycastResults[i].gameObject;
                if (go == null) continue;

                // Stop at the first interactive UI control hit under the cursor
                Button btn = go.GetComponentInParent<Button>();
                if (btn != null && btn.IsInteractable())
                {
                    if (btn.gameObject.name.IndexOf("Backdrop", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        PlayUiClick();
                    }
                    return;
                }

                Toggle toggle = go.GetComponentInParent<Toggle>();
                if (toggle != null && toggle.IsInteractable())
                {
                    PlayUiClick();
                    return;
                }

                TMPro.TMP_Dropdown dd = go.GetComponentInParent<TMPro.TMP_Dropdown>();
                if (dd != null && dd.IsInteractable())
                {
                    PlayUiClick();
                    return;
                }

                // If we hit a blocking UI panel/image first, stop inspecting behind it
                break;
            }
        }

        private void UpdateLonelyWindMix()
        {
            if (_windSource == null || _lonelyWindClip == null) return;

            if (!_windSource.isPlaying)
            {
                _windSource.Play();
            }

            string sceneName = SceneManager.GetActiveScene().name;
            bool isGameplay = !string.IsNullOrEmpty(sceneName) &&
                              sceneName.IndexOf("Gameplay", System.StringComparison.OrdinalIgnoreCase) >= 0;

            float baseWind = isGameplay ? 0.34f : 0.16f;
            float targetPitch = 1.0f;

            // Gently muffle desolate outdoor wind when inside a building
            if (isGameplay && BuildingInteriorManager.IsInsideInterior)
            {
                baseWind *= 0.28f;
                targetPitch = 0.88f;
            }
            else if (isGameplay && WeatherManager.Instance != null)
            {
                // Duck smoothly under heavy storm/blizzard weather audio so layers never clash
                float stormDuck = 1f - Mathf.Clamp01(WeatherManager.Instance.BlizzardIntensity * 0.65f +
                                                     WeatherManager.Instance.RainIntensity * 0.35f);
                baseWind *= Mathf.Lerp(0.35f, 1.0f, stormDuck);
            }

            float master = GetMasterVolume();
            float ambientScale = GetAmbientVolume();
            float targetVol = baseWind * master * ambientScale;

            float dt = Time.unscaledDeltaTime;
            _currentWindVolume = Mathf.Lerp(_currentWindVolume, targetVol, Mathf.Clamp01(dt * 3.0f));
            _currentWindPitch = Mathf.Lerp(_currentWindPitch, targetPitch, Mathf.Clamp01(dt * 2.5f));

            _windSource.volume = _currentWindVolume;
            _windSource.pitch = _currentWindPitch;
        }

        // =========================================================================
        //  Public SFX API
        // =========================================================================

        public void PlayFootstep(Vector3 worldPos, bool isSprinting, bool isLocalPlayer, bool onStairs = false)
        {
            AudioClip clip = onStairs
                ? PickRandomClip(_stairStepClips, ref _lastStairStepIndex)
                : PickRandomClip(_footstepClips, ref _lastFootstepIndex);

            if (clip == null) return;

            // Softer balanced military combat boot volume (with heavy stair tread punch when onStairs)
            float baseVol = isSprinting ? 0.21f : 0.145f;
            if (onStairs) baseVol = isSprinting ? 0.42f : 0.34f;
            if (!isLocalPlayer) baseVol *= 0.65f;

            float pitch = isSprinting
                ? Random.Range(1.01f, 1.09f)
                : Random.Range(0.92f, 1.04f);

            PlaySpatialSfx(clip, worldPos, baseVol, pitch, isLocalPlayer, maxDist: 14f);
        }

        public void PlayStairClimb(bool goingUp)
        {
            AudioClip clip = goingUp ? _stairClimbUpClip : _stairClimbDownClip;
            if (clip == null) return;
            float pitch = Random.Range(0.96f, 1.04f);
            PlayLocalSfx(clip, 0.78f, pitch);
        }

        public void PlayGunshot(string weaponName, Vector3 worldPos, bool isLocalPlayer)
        {
            string w = string.IsNullOrEmpty(weaponName) ? "" : weaponName.ToLowerInvariant();
            AudioClip clip;
            float baseVol;
            float pitchMin = 0.95f;
            float pitchMax = 1.05f;

            if (w.Contains("flamethrower") || w.Contains("flame"))
            {
                // Rate-limit flamethrower bursts so continuous spray sounds smooth, not choppy
                if (Time.unscaledTime - _lastFlamethrowerSfxTime < 0.20f) return;
                _lastFlamethrowerSfxTime = Time.unscaledTime;
                clip = _gunFlamethrowerClip;
                baseVol = 0.56f;
                pitchMin = 0.92f;
                pitchMax = 1.08f;
            }
            else if (w.Contains("crossbow") || w.Contains("bow"))
            {
                clip = _gunCrossbowClip;
                baseVol = 0.48f;
                pitchMin = 0.96f;
                pitchMax = 1.06f;
            }
            else if (w.Contains("rocket") || w.Contains("launcher") || w.Contains("rpg"))
            {
                clip = _gunRocketClip;
                baseVol = 0.78f;
                pitchMin = 0.94f;
                pitchMax = 1.04f;
            }
            else if (w.Contains("sniper"))
            {
                clip = _gunSniperClip;
                baseVol = 0.76f;
                pitchMin = 0.95f;
                pitchMax = 1.03f;
            }
            else if (w.Contains("shotgun"))
            {
                clip = _gunShotgunClip;
                baseVol = 0.74f;
                pitchMin = 0.93f;
                pitchMax = 1.04f;
            }
            else if (w.Contains("rifle") || w.Contains("ak") || w.Contains("assault") || w.Contains("m4") || w.Contains("carbine"))
            {
                clip = _gunRifleClip;
                baseVol = 0.62f;
                pitchMin = 0.95f;
                pitchMax = 1.06f;
            }
            else if (w.Contains("smg") || w.Contains("uzi") || w.Contains("mp5"))
            {
                clip = _gunPistolClip;
                baseVol = 0.54f;
                pitchMin = 1.06f;
                pitchMax = 1.18f;
            }
            else if (w.Contains("revolver"))
            {
                clip = _gunPistolClip;
                baseVol = 0.66f;
                pitchMin = 0.84f;
                pitchMax = 0.92f;
            }
            else
            {
                clip = _gunPistolClip;
                baseVol = 0.58f;
            }

            if (clip == null) return;
            if (!isLocalPlayer) baseVol *= 0.80f;

            PlaySpatialSfx(clip, worldPos, baseVol, Random.Range(pitchMin, pitchMax), isLocalPlayer, maxDist: 28f);
        }

        public void PlayDoorOpen(Vector3 worldPos, bool isLocalPlayer = true)
        {
            if (_doorOpenClip == null) return;
            PlaySpatialSfx(_doorOpenClip, worldPos, 0.74f, Random.Range(0.96f, 1.04f), isLocalPlayer, maxDist: 16f);
        }

        public void PlayDoorClose(Vector3 worldPos, bool isLocalPlayer = true)
        {
            if (_doorCloseClip == null) return;
            PlaySpatialSfx(_doorCloseClip, worldPos, 0.60f, Random.Range(0.94f, 1.06f), isLocalPlayer, maxDist: 16f);
        }

        public void PlayLootOpen()
        {
            if (_lootOpenClip == null) return;
            PlayLocalSfx(_lootOpenClip, 0.72f, Random.Range(0.95f, 1.05f));
        }

        public void PlayCraftComplete()
        {
            if (_craftCompleteClip == null) return;
            PlayLocalSfx(_craftCompleteClip, 0.72f, Random.Range(0.96f, 1.04f));
        }

        public void PlayUiClick()
        {
            if (_uiClickClip == null) return;
            if (Time.unscaledTime - _lastUiClickTime < 0.045f) return;
            _lastUiClickTime = Time.unscaledTime;

            float vol = 0.45f * GetMasterVolume() * GetUiVolume();
            if (vol <= 0.002f) return;

            AudioSource voice = AcquireVoice();
            if (voice == null) return;
            voice.panStereo = 0f;
            voice.pitch = Random.Range(0.96f, 1.05f);
            voice.PlayOneShot(_uiClickClip, Mathf.Clamp01(vol));
        }

        public static bool IsBladedWeaponName(string weaponName)
        {
            if (string.IsNullOrEmpty(weaponName)) return false;
            string w = weaponName.ToLowerInvariant();
            return w.Contains("knife") || w.Contains("katana") || w.Contains("machete") ||
                   w.Contains("axe") || w.Contains("spear") || w.Contains("blade") ||
                   w.Contains("sword") || w.Contains("chainsaw") || w.Contains("dagger");
        }

        public void PlayMeleeSwing(string weaponName, bool isBladed, Vector3 worldPos, bool isLocalPlayer)
        {
            AudioClip clip = isBladed
                ? PickRandomClip(_meleeSlashClips, ref _lastSlashIndex)
                : PickRandomClip(_meleeBluntSwingClips, ref _lastBluntSwingIndex);
            if (clip == null) return;

            string w = string.IsNullOrEmpty(weaponName) ? "" : weaponName.ToLowerInvariant();
            float pitchMin = 0.94f;
            float pitchMax = 1.06f;
            float baseVol = isBladed ? 0.52f : 0.56f;

            if (w.Contains("hammer") || w.Contains("sledge"))
            {
                pitchMin = 0.80f;
                pitchMax = 0.89f;
                baseVol = 0.64f;
            }
            else if (w.Contains("axe"))
            {
                pitchMin = 0.84f;
                pitchMax = 0.93f;
                baseVol = 0.58f;
            }
            else if (w.Contains("knife") || w.Contains("dagger"))
            {
                pitchMin = 1.06f;
                pitchMax = 1.16f;
                baseVol = 0.48f;
            }
            else if (w.Contains("katana"))
            {
                pitchMin = 1.00f;
                pitchMax = 1.09f;
                baseVol = 0.54f;
            }

            if (!isLocalPlayer) baseVol *= 0.75f;
            PlaySpatialSfx(clip, worldPos, baseVol, Random.Range(pitchMin, pitchMax), isLocalPlayer, maxDist: 16f);
        }

        public void PlayMeleeHit(string weaponName, bool isBladed, Vector3 worldPos, bool isLocalPlayer)
        {
            AudioClip clip = isBladed ? _meleeSlashHitClip : _meleeBluntHitClip;
            if (clip == null) return;

            string w = string.IsNullOrEmpty(weaponName) ? "" : weaponName.ToLowerInvariant();
            float pitchMin = 0.93f;
            float pitchMax = 1.07f;
            float baseVol = isBladed ? 0.60f : 0.68f;

            if (w.Contains("hammer") || w.Contains("sledge"))
            {
                pitchMin = 0.80f;
                pitchMax = 0.88f;
                baseVol = 0.76f;
            }
            else if (w.Contains("baton"))
            {
                pitchMin = 1.06f;
                pitchMax = 1.16f;
            }

            if (!isLocalPlayer) baseVol *= 0.75f;
            PlaySpatialSfx(clip, worldPos, baseVol, Random.Range(pitchMin, pitchMax), isLocalPlayer, maxDist: 18f);
        }

        public void PlayCycloneSpinPulse(Vector3 worldPos, bool isLocalPlayer, int pulseIndex = 0)
        {
            // Play the exact baseball-bat swing sound rapidly back-to-back during Cyclone Swing
            AudioClip clip = PickRandomClip(_meleeBluntSwingClips, ref _lastBluntSwingIndex);
            if (clip == null) clip = PickRandomClip(_cycloneSpinClips, ref _lastCycloneIndex);
            if (clip == null) return;

            // Subtle alternating lively pitch so rapid swings sound continuous & natural
            float alt = (pulseIndex % 2 == 0) ? 0.98f : 1.07f;
            float pitch = alt + Random.Range(-0.025f, 0.025f);
            float baseVol = isLocalPlayer ? 0.56f : 0.42f;
            PlaySpatialSfx(clip, worldPos, baseVol, pitch, isLocalPlayer, maxDist: 18f);
        }

        public void PlayBulletDeflect(Vector3 worldPos, bool isLocalPlayer = true)
        {
            if (_bulletDeflectClip == null) return;
            float baseVol = isLocalPlayer ? 0.62f : 0.45f;
            PlaySpatialSfx(_bulletDeflectClip, worldPos, baseVol, Random.Range(0.92f, 1.12f), isLocalPlayer, maxDist: 18f);
        }

        public void PlayBossCharge(Vector3 worldPos, float pitchMul = 1.0f)
        {
            if (_bossChargeClip == null) return;
            float pitch = Mathf.Clamp(pitchMul, 0.7f, 1.4f) * Random.Range(0.95f, 1.05f);
            PlaySpatialSfx(_bossChargeClip, worldPos, 0.80f, pitch, isLocalPlayer: false, maxDist: 34f);
        }

        public void PlayBossStomp(Vector3 worldPos, float volumeScale = 1.0f)
        {
            if (_bossStompClip == null) return;
            float vol = Mathf.Clamp01(0.86f * volumeScale);
            PlaySpatialSfx(_bossStompClip, worldPos, vol, Random.Range(0.92f, 1.05f), isLocalPlayer: false, maxDist: 36f);
        }

        public void PlayBossExplode(Vector3 worldPos, float volumeScale = 1.0f)
        {
            if (_bossExplodeClip == null) return;
            float vol = Mathf.Clamp01(0.88f * volumeScale);
            PlaySpatialSfx(_bossExplodeClip, worldPos, vol, Random.Range(0.93f, 1.06f), isLocalPlayer: false, maxDist: 38f);
        }

        public void PlayDamageHitThud(Vector3 worldPos, bool isLocalPlayerVictim = false)
        {
            if (_enemyHitClip == null) return;
            if (Time.unscaledTime - _lastEnemyHitSfxTime < 0.055f) return;
            _lastEnemyHitSfxTime = Time.unscaledTime;

            float baseVol = isLocalPlayerVictim ? 0.62f : 0.56f;
            float pitch = isLocalPlayerVictim ? Random.Range(0.86f, 0.96f) : Random.Range(0.94f, 1.08f);
            PlaySpatialSfx(_enemyHitClip, worldPos, baseVol, pitch, isLocalPlayerVictim, maxDist: 22f);
        }

        public void PlayEnemyIdle(EnemyAudioFaction faction, Vector3 worldPos, bool isBoss, bool isSmallFast)
        {
            // Global anti-spam cooldown so swarms sound eerie and alive without overlapping chaos
            if (Time.unscaledTime - _lastEnemyIdleVocalTime < 1.35f) return;

            AudioClip clip;
            float baseVol;
            switch (faction)
            {
                case EnemyAudioFaction.Robot:
                    clip = PickRandomClip(_robotIdleClips, ref _lastRobotIdleIdx);
                    baseVol = 0.28f;
                    break;
                case EnemyAudioFaction.Alien:
                    clip = PickRandomClip(_alienIdleClips, ref _lastAlienIdleIdx);
                    baseVol = 0.34f;
                    break;
                default:
                    clip = PickRandomClip(_zombieIdleClips, ref _lastZombieIdleIdx);
                    baseVol = 0.34f;
                    break;
            }
            if (clip == null) return;

            // Quick distance pre-check before consuming global cooldown slot
            Vector3 delta = worldPos - GetLocalListenerWorldPos();
            delta.y = 0f;
            if (delta.sqrMagnitude >= 16f * 16f) return;

            _lastEnemyIdleVocalTime = Time.unscaledTime;

            float pitch = isBoss
                ? Random.Range(0.74f, 0.84f)
                : (isSmallFast ? Random.Range(1.18f, 1.32f) : Random.Range(0.92f, 1.08f));
            if (isBoss) baseVol *= 1.25f;

            PlaySpatialSfx(clip, worldPos, baseVol, pitch, isLocalPlayer: false, maxDist: 16f);
        }

        public void PlayEnemyAttack(EnemyAudioFaction faction, Vector3 worldPos, bool isBoss, bool isSmallFast)
        {
            if (Time.unscaledTime - _lastEnemyAttackSfxTime < 0.11f) return;

            AudioClip clip;
            float baseVol;
            switch (faction)
            {
                case EnemyAudioFaction.Robot:
                    clip = PickRandomClip(_robotAttackClips, ref _lastRobotAtkIdx);
                    baseVol = 0.48f;
                    break;
                case EnemyAudioFaction.Alien:
                    clip = PickRandomClip(_alienAttackClips, ref _lastAlienAtkIdx);
                    baseVol = 0.46f;
                    break;
                default:
                    clip = PickRandomClip(_zombieAttackClips, ref _lastZombieAtkIdx);
                    baseVol = 0.50f;
                    break;
            }
            if (clip == null) return;

            Vector3 delta = worldPos - GetLocalListenerWorldPos();
            delta.y = 0f;
            if (delta.sqrMagnitude >= 22f * 22f) return;

            _lastEnemyAttackSfxTime = Time.unscaledTime;

            float pitch = isBoss
                ? Random.Range(0.76f, 0.86f)
                : (isSmallFast ? Random.Range(1.15f, 1.28f) : Random.Range(0.93f, 1.08f));
            if (isBoss) baseVol *= 1.22f;

            PlaySpatialSfx(clip, worldPos, baseVol, pitch, isLocalPlayer: false, maxDist: 22f);
        }

        // =========================================================================
        //  Internal Voice Pool & Volume Helpers
        // =========================================================================

        private void PlayLocalSfx(AudioClip clip, float baseVolume, float pitch)
        {
            float vol = baseVolume * GetMasterVolume() * GetSfxVolume();
            if (vol <= 0.002f) return;

            AudioSource voice = AcquireVoice();
            if (voice == null) return;
            voice.panStereo = 0f;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, Mathf.Clamp01(vol));
        }

        private void PlaySpatialSfx(AudioClip clip, Vector3 worldPos, float baseVolume, float pitch, bool isLocalPlayer, float maxDist)
        {
            float distGain = 1f;
            float pan = 0f;

            if (!isLocalPlayer)
            {
                Vector3 listenerPos = GetLocalListenerWorldPos();
                Vector3 delta = worldPos - listenerPos;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist >= maxDist) return;

                float t = 1f - (dist / Mathf.Max(0.1f, maxDist));
                distGain = t * t; // Smooth natural quadratic rolloff
                pan = Mathf.Clamp(delta.x / 10f, -0.75f, 0.75f);
            }

            float vol = baseVolume * distGain * GetMasterVolume() * GetSfxVolume();
            if (vol <= 0.002f) return;

            AudioSource voice = AcquireVoice();
            if (voice == null) return;
            voice.panStereo = pan;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, Mathf.Clamp01(vol));
        }

        private AudioSource AcquireVoice()
        {
            if (_sfxVoices == null || _sfxVoices.Length == 0) return null;
            AudioSource voice = _sfxVoices[_nextVoiceIndex];
            _nextVoiceIndex = (_nextVoiceIndex + 1) % _sfxVoices.Length;
            return voice;
        }

        private static Vector3 GetLocalListenerWorldPos()
        {
            PlayerController local = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            if (local != null) return local.transform.position;
            Camera cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }

        private static AudioClip PickRandomClip(AudioClip[] clips, ref int lastIdx)
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];

            int idx = Random.Range(0, clips.Length);
            if (idx == lastIdx) idx = (idx + 1) % clips.Length;
            lastIdx = idx;
            return clips[idx];
        }

        private static float GetMasterVolume()
        {
            if (SettingManager.Instance != null) return SettingManager.Instance.MasterVolume;
            return PlayerPrefs.GetFloat(SettingManager.PrefMasterVolume, SettingManager.DefaultMasterVolume);
        }

        private static float GetSfxVolume()
        {
            if (SettingManager.Instance != null) return SettingManager.Instance.SfxVolume;
            return PlayerPrefs.GetFloat(SettingManager.PrefSfxVolume, SettingManager.DefaultSfxVolume);
        }

        private static float GetAmbientVolume()
        {
            if (SettingManager.Instance != null) return SettingManager.Instance.BgmVolume;
            return PlayerPrefs.GetFloat(SettingManager.PrefBgmVolume, SettingManager.DefaultBgmVolume);
        }

        private static float GetUiVolume()
        {
            if (SettingManager.Instance != null) return SettingManager.Instance.UiVolume;
            return PlayerPrefs.GetFloat(SettingManager.PrefUiVolume, SettingManager.DefaultUiVolume);
        }
    }
}
