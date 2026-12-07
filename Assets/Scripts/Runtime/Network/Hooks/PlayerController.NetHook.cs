using UnityEngine;
using UnityEngine.InputSystem;
using TheLastEmpire.Network;

namespace TheLastEmpire
{
    /// <summary>
    /// PlayerController.NetHook — ส่วนขยาย partial class สำหรับระบบ Co-op Multiplayer 1–6 คน
    /// - แยกควบคุม LocalPlayer (0ms Input Lag) และ RemotePlayer / Simulated Co-op Teammate
    /// - ระบบล้มคลานรอเพื่อนชุบชีวิต (Co-op Downed & Revive: 30 วินาที / กด E ค้าง 3 วินาที ชุบเลือด 30%)
    /// - แสดงป้ายชื่อ + หลอดเลือดเหนือหัวเพื่อนร่วมทีม
    /// </summary>
    public partial class PlayerController
    {
        public static bool NextInstantiatedIsRemote = false;

        [Header("Overhead Player Name (Drag & Drop in Inspector)")]
        [Tooltip("ลาก Text (TMP) บนหัวตัวละครใน PlayerPrefabs (เช่น Canvas -> Text (TMP)) มาใส่ช่องนี้เพื่อแสดงชื่อผู้เล่น")]
        [SerializeField] private TMPro.TMP_Text overheadNameText;

        public bool IsRemotePlayer { get; set; } = false;
        public bool IsSimulatedCoopBot { get; set; } = false;
        public ulong NetworkClientId { get; set; } = 0;
        public int PartySlotIndex { get; set; } = 0;
        public string NetworkPlayerName { get; set; } = "PLAYER-1";
        public int NetworkStageX { get; set; } = 64;
        public int NetworkStageY { get; set; } = 64;
        public int NetworkInteriorId { get; set; } = 0;
        public bool IsRemoteFlashlightOn { get; private set; } = false;

        private bool _isRemoteShiftActive = false;
        private byte _remoteShiftType = 0;
        private GameObject _remoteFlashlightObj;
        private Light _remoteFlashlightSpot;
        private Material _remoteFlashlightConeMat;
        private SpriteRenderer _remoteCycloneRing;
        private float _remoteCyclonePulseTimer = 0f;
        private float _remoteCycloneSfxTimer = 0f;
        private int _remoteCycloneSfxIndex = 0;
        private float _remoteCycloneYaw = 0f;

        public const byte AbilityVisualGrapple = 1;
        public const byte AbilityVisualToxicCloud = 2;
        public const byte AbilityVisualSatchelMine = 3;
        public const byte AbilityVisualVaultSlide = 4;

        private bool _isRemoteVaultSliding = false;
        private float _remoteVaultElapsed = 0f;
        private float _remoteVaultDuration = 0.55f;
        private Vector3 _remoteVaultStartPos;
        private Vector3 _remoteVaultEndPos;
        private float _remoteVaultSurfaceY;

        public void StartRemoteVaultSlideVisual(Vector3 startPos, Vector3 endPos, float surfaceY, float duration)
        {
            if (!IsRemotePlayer) return;
            _isRemoteVaultSliding = true;
            _remoteVaultElapsed = 0f;
            _remoteVaultDuration = Mathf.Clamp(duration, 0.25f, 1.2f);
            _remoteVaultStartPos = startPos;
            _remoteVaultEndPos = endPos;
            _remoteVaultSurfaceY = surfaceY;
            _vaultSlidePoseWeight = 0f;

            Vector3 dir = endPos - startPos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                transform.forward = dir.normalized;
                _networkTargetAimDir = dir.normalized;
            }

            if (_animator == null) _animator = animator != null ? animator : GetComponentInChildren<Animator>();
            if (_animator != null)
            {
                string baseState = (IsHoldingRanged && _animator.HasState(0, Animator.StringToHash("GunHold"))) ? "GunHold" : "Idle";
                if (_animator.HasState(0, Animator.StringToHash(baseState)))
                {
                    _animator.Play(baseState, 0, 0f);
                }
            }
        }

        public bool HasOverheadNameLabel => ResolveOverheadNameText() != null;

        private TMPro.TMP_Text ResolveOverheadNameText()
        {
            if (overheadNameText != null) return overheadNameText;
            var labels = GetComponentsInChildren<TMPro.TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] != null)
                {
                    overheadNameText = labels[i];
                    break;
                }
            }
            return overheadNameText;
        }

        /// <summary>
        /// อัปเดตข้อความชื่อผู้เล่นเหนือหัวใน PlayerPrefabs (Canvas -> Text (TMP))
        /// แสดงชื่อของตัวเราเองและชื่อเพื่อนร่วมทีมแทนคำว่า "You"
        /// </summary>
        public void RefreshOverheadNameLabel()
        {
            TMPro.TMP_Text label = ResolveOverheadNameText();
            if (label == null) return;

            label.gameObject.SetActive(true);

            string displayName = string.IsNullOrWhiteSpace(NetworkPlayerName)
                ? (IsRemotePlayer ? $"ALLY-{PartySlotIndex + 1}" : EmpireNetworkManager.GetOrInitLocalPlayerName())
                : NetworkPlayerName;

            if (IsDowned)
            {
                string reviveStatus = ReviveProgress01 > 0.01f
                    ? $"[REVIVING {(ReviveProgress01 * 100f):F0}%]"
                    : (IsRemotePlayer ? "[HOLD E TO REVIVE]" : "[WAITING FOR TEAMMATE]");
                label.text = $"{displayName}\n{reviveStatus}";
                label.color = new Color(1f, 0.45f, 0.20f, 1f);
            }
            else
            {
                label.text = displayName;
                label.color = IsRemotePlayer
                    ? new Color(0.35f, 0.95f, 0.55f, 1f)
                    : new Color(1f, 0.92f, 0.35f, 1f);
            }
        }

        /// <summary>
        /// ตรวจสอบว่าผู้เล่นคนนี้อยู่ในช่องพิกัดด่าน (Stage X, Y) เดียวกับผู้เล่นเครื่องเราหรือไม่
        /// - ถ้าอยู่ช่องเดียวกัน -> มองเห็นกันและร่วมสู้ด้วยกัน
        /// - ถ้าอยู่คนละช่อง -> ซ่อนตัวละครของอีกฝ่ายไว้จนกว่าจะเดินมาเจอกันในช่องเดียวกัน
        /// </summary>
        public bool IsInSameStageAsLocalPlayer
        {
            get
            {
                if (!IsRemotePlayer || IsSimulatedCoopBot) return true;
                int localX = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
                int localY = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
                int localInterior = BuildingInteriorManager.CurrentInteriorId;
                return NetworkStageX == localX && NetworkStageY == localY && NetworkInteriorId == localInterior;
            }
        }

        public void RefreshStageVisibility()
        {
            if (!IsRemotePlayer || IsSimulatedCoopBot) return;
            bool shouldBeVisible = IsInSameStageAsLocalPlayer;
            if (gameObject.activeSelf != shouldBeVisible)
            {
                gameObject.SetActive(shouldBeVisible);
            }
        }

        // Co-op Downed & Revive State (Section 4.7)
        public const bool UnlimitedDownedDuration = true;
        public const float MaxDownedBleedoutSeconds = 30f;
        public const float ReviveHoldDurationSeconds = 3.0f;
        public const float ReviveInteractRadius = 2.6f;

        public bool IsDowned { get; private set; } = false;
        public float DownedBleedoutTimer { get; private set; } = 0f;
        public float ReviveProgress01 { get; private set; } = 0f;
        private float _revivePacketSendTimer = 0f;
        private bool _hasTriggeredCoopPartyWipe = false;

        /// <summary>
        /// true เมื่อผู้เล่นอยู่ในโหมด Co-op / Online และยังมีเพื่อนร่วมทีมคนอื่นรอดชีวิตอยู่ -> ห้ามขึ้น GameOver
        /// </summary>
        public bool ShouldSuppressGameOverForCoop()
        {
            if (PlayerRegistry.GetTotalPlayerCount() <= 1) return false;
            return PlayerRegistry.HasAnyOtherAlivePlayer(this);
        }

        private Vector3 _networkTargetPosition;
        private Vector3 _networkTargetAimDir = Vector3.forward;
        private Vector3 _networkTargetVelocity;
        private bool _hasNetworkPose = false;
        private bool _remoteDeathAnimPlayed = false;

        // AI timers for Simulated Co-op Teammate Bot (+ Manual P2 Arrow-Key Override)
        private float _botDecisionTimer = 0f;
        private float _botFireTimer = 0f;
        private float _manualP2OverrideTimer = 0f;
        private Vector3 _botMoveTargetOffset = new Vector3(1.8f, 0f, -1.5f);

        public HeldItemType CurrentHeldItemType => _heldItemType;
        public bool IsDashing => _isDashing;

        public void ConfigureAsRemotePlayer(ulong clientId, int slotIndex, string playerName, string characterId, bool isSimulatedBot)
        {
            IsRemotePlayer = true;
            IsSimulatedCoopBot = isSimulatedBot;
            NetworkClientId = clientId;
            PartySlotIndex = slotIndex;
            NetworkPlayerName = string.IsNullOrEmpty(playerName) ? $"ALLY-{slotIndex + 1}" : playerName;

            _networkTargetPosition = transform.position;
            _networkTargetAimDir = transform.forward;
            _hasNetworkPose = true;

            float angle = (slotIndex * 65f) * Mathf.Deg2Rad;
            _botMoveTargetOffset = new Vector3(Mathf.Cos(angle) * 2.2f, 0f, Mathf.Sin(angle) * 2.2f);

            // ปิด PlayerInput บนตัวละคร Remote เพื่อไม่ให้คีย์บอร์ด/เมาส์ของเราไปบังคับตัวเพื่อน
            PlayerInput pi = GetComponent<PlayerInput>();
            if (pi != null)
            {
                pi.enabled = false;
            }

            // ซ่อนวงเล็งระเบิด/เลเซอร์ของตัวเพื่อนบนจอเรา
            if (_throwRangeIndicator != null) _throwRangeIndicator.gameObject.SetActive(false);
            if (_aoeIndicator != null) _aoeIndicator.gameObject.SetActive(false);
            if (_throwRangeSpriteRenderer != null) _throwRangeSpriteRenderer.gameObject.SetActive(false);
            if (_aoeSpriteRenderer != null) _aoeSpriteRenderer.gameObject.SetActive(false);
            if (_laserSightIndicator != null) _laserSightIndicator.gameObject.SetActive(false);
            if (_laserTargetDot != null) _laserTargetDot.gameObject.SetActive(false);
            if (_sniperReticleSprite != null) _sniperReticleSprite.gameObject.SetActive(false);
            if (_sniperChevronSprite != null) _sniperChevronSprite.gameObject.SetActive(false);

            // อัปเดตชื่อเพื่อนร่วมทีมลงบนป้ายชื่อเหนือหัวของ PlayerPrefabs (แทนคำว่า "You")
            RefreshOverheadNameLabel();

            // สลับโมเดลตัวละครตาม Character ID ของเพื่อน
            if (!string.IsNullOrEmpty(characterId))
            {
                ApplyRemoteCharacterById(characterId);
            }

            PlayerRegistry.Register(this);
        }

        public void ApplyRemoteCharacterById(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) return;
            if (activeCharacterData != null && string.Equals(activeCharacterData.characterId, characterId, System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // 1. ค้นหาจาก CharacterDatabase SO กลางก่อน (ครบทั้ง 7 อาชีพ พร้อม characterModelPrefab)
            if (CharacterDatabase.Instance != null)
            {
                CharacterData dbChar = CharacterDatabase.Instance.GetCharacter(characterId);
                if (dbChar != null)
                {
                    SwitchCharacterModel(dbChar);
                    return;
                }
            }

            // 2. Fallback: ค้นหาจากลิสต์ characterModels ที่แปะไว้บน PlayerPrefabs
            if (characterModels != null)
            {
                for (int i = 0; i < characterModels.Count; i++)
                {
                    var entry = characterModels[i];
                    if (entry == null) continue;
                    string id = entry.characterData != null ? entry.characterData.characterId : entry.characterId;
                    if (string.Equals(id, characterId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        if (entry.characterData != null)
                        {
                            SwitchCharacterModel(entry.characterData);
                        }
                        else if (entry.modelObject != null)
                        {
                            ApplySelectedCharacterModel(activeCharacterData);
                        }
                        return;
                    }
                }
            }
        }

        public void ApplyNetworkState(PlayerStateNetPayload state)
        {
            if (!IsRemotePlayer) return;

            NetworkPlayerName = string.IsNullOrEmpty(state.playerName) ? NetworkPlayerName : state.playerName;
            PartySlotIndex = state.slotIndex;
            bool stageChanged = NetworkStageX != state.stageX || NetworkStageY != state.stageY || NetworkInteriorId != state.interiorId;
            NetworkStageX = state.stageX;
            NetworkStageY = state.stageY;
            NetworkInteriorId = state.interiorId;
            RefreshStageVisibility();

            if (stageChanged && EmpireNetworkManager.IsOnlineHost && NetworkClientId > 0)
            {
                NightCombatItemManager.Instance?.SendActiveStageFlaresToClient(NetworkClientId, state.stageX, state.stageY, state.interiorId);
            }

            _networkTargetPosition = state.position;
            _networkTargetVelocity = state.velocity;
            if (state.aimDirection.sqrMagnitude > 0.001f)
            {
                _networkTargetAimDir = state.aimDirection.normalized;
            }
            _hasNetworkPose = true;

            _moveInput = new Vector2(state.velocity.x, state.velocity.z);
            if (_moveInput.sqrMagnitude > 1f) _moveInput.Normalize();

            bool startedDashing = state.isDashing && !_isDashing;
            _isSprinting = state.isSprinting;
            _isDashing = state.isDashing;
            _isRemoteShiftActive = state.isShiftActive;
            _remoteShiftType = state.shiftType;
            IsRemoteFlashlightOn = state.isFlashlightOn;
            IsDowned = state.isDowned;
            DownedBleedoutTimer = state.downedRemainingSeconds;
            ReviveProgress01 = state.reviveProgress01;
            RefreshOverheadNameLabel();

            if (startedDashing && _animator != null)
            {
                _shootAnimLayerTimer = 0f;
                _meleeAnimTimer = 0f;
                if (_animator.layerCount > 1)
                {
                    _animator.Play("UpperBody_Empty", 1, 0f);
                    _animator.SetLayerWeight(1, 0f);
                }
                _animator.ResetTrigger("DashRoll");
                _animator.SetTrigger("DashRoll");
            }

            if (_isSitting != state.isSitting)
            {
                SetSitting(state.isSitting);
            }
            if (_isSleeping != state.isSleeping)
            {
                SetSleeping(state.isSleeping);
            }

            if (!string.IsNullOrEmpty(state.characterId))
            {
                ApplyRemoteCharacterById(state.characterId);
            }

            if (_health != null && state.maxHealth > 0f)
            {
                // Update remote avatar HP cleanly via SetHealthFromNetwork (no duplicate friendly-fire damage numbers and 0 HP syncs without I-frames)
                _health.SetHealthFromNetwork(state.currentHealth, state.maxHealth);
            }

            // ซิงค์อนิเมชันตาย/ฟื้นของเพื่อนร่วมทีมเมื่อ HP หมดหรือกลับมาฟื้น
            bool remoteIsDead = state.maxHealth > 0f && state.currentHealth <= 0f && !state.isDowned;
            if (remoteIsDead && !_remoteDeathAnimPlayed)
            {
                _remoteDeathAnimPlayed = true;
                _shootAnimLayerTimer = 0f;
                _meleeAnimTimer = 0f;
                if (_animator == null) _animator = animator != null ? animator : GetComponentInChildren<Animator>();
                if (_animator != null)
                {
                    if (_animator.layerCount > 1)
                    {
                        _animator.SetLayerWeight(1, 0f);
                        _animator.Play("UpperBody_Empty", 1, 0f);
                    }
                    _animator.ResetTrigger("Die");
                    _animator.SetTrigger("Die");
                    _animator.CrossFadeInFixedTime("Death", 0.06f, 0, 0f);
                }
            }
            else if (!remoteIsDead && _remoteDeathAnimPlayed)
            {
                _remoteDeathAnimPlayed = false;
                if (_animator != null)
                {
                    _animator.CrossFadeInFixedTime("Idle", 0.08f, 0, 0f);
                }
            }

            HeldItemType remoteType = (HeldItemType)state.heldItemType;
            if (remoteType == HeldItemType.None)
            {
                if (_heldItemType != HeldItemType.None)
                {
                    _heldItemType = HeldItemType.None;
                    if (rangeWeapon != null) rangeWeapon.SetActive(false);
                    if (meleeWeapon != null) meleeWeapon.SetActive(false);
                }
            }
            else if (!string.IsNullOrEmpty(state.activeWeaponName))
            {
                if (remoteType == HeldItemType.Ranged && CurrentWeaponName != state.activeWeaponName)
                {
                    SetHeldRangedWeapon(state.activeWeaponName);
                }
                else if (remoteType == HeldItemType.Melee && CurrentMeleeWeaponName != state.activeWeaponName)
                {
                    SetHeldMeleeWeapon(state.activeWeaponName);
                }
            }
        }

        public void PlayRemoteShootAnimation()
        {
            if (!IsRemotePlayer || _isSitting || _isSleeping || _remoteDeathAnimPlayed) return;
            if (_animator == null)
            {
                _animator = animator != null ? animator : GetComponentInChildren<Animator>();
            }
            if (_animator == null) return;

            _meleeAnimTimer = 0f;
            _shootAnimLayerTimer = 0.42f;
            _animator.ResetTrigger("Shoot");
            _animator.SetTrigger("Shoot");
            int shootLayer = _animator.layerCount > 1 ? 1 : 0;
            if (shootLayer == 1)
            {
                _animator.SetLayerWeight(1, 1f);
            }
            _animator.Play("Shoot", shootLayer, 0f);
        }

        private void UpdateRemotePlayerVisuals()
        {
            UpdateMuzzleFlashLight();
            UpdateFlamethrowerConeVfx();
            UpdateRemoteFlashlightAndShiftVisuals();

            if (IsSimulatedCoopBot)
            {
                UpdateSimulatedCoopBotAI();
                UpdateCoopDownedAndRevive();
                UpdateAnimation();
                return;
            }

            if (_isRemoteVaultSliding)
            {
                _remoteVaultElapsed += Time.deltaTime;
                float u = Mathf.Clamp01(_remoteVaultElapsed / Mathf.Max(0.05f, _remoteVaultDuration));
                float horizT = u * u * (3f - 2f * u);
                Vector3 pos = Vector3.Lerp(_remoteVaultStartPos, _remoteVaultEndPos, horizT);
                pos.y = EvaluateVaultSlideCurve(u, _remoteVaultStartPos.y, _remoteVaultSurfaceY, out _vaultSlidePoseWeight);
                transform.position = pos;

                Vector3 slideDir = _remoteVaultEndPos - _remoteVaultStartPos;
                slideDir.y = 0f;
                if (slideDir.sqrMagnitude > 0.001f)
                {
                    transform.forward = slideDir.normalized;
                    _aimDirection = transform.forward;
                }

                if (u >= 1f)
                {
                    _isRemoteVaultSliding = false;
                    _vaultSlidePoseWeight = 0f;
                    transform.position = _remoteVaultEndPos;
                }
                return;
            }

            if (_hasNetworkPose)
            {
                transform.position = Vector3.Lerp(transform.position, _networkTargetPosition, Time.deltaTime * 16f);
                if (_networkTargetAimDir.sqrMagnitude > 0.01f)
                {
                    transform.forward = Vector3.Slerp(transform.forward, _networkTargetAimDir, Time.deltaTime * 18f);
                    _aimDirection = transform.forward;
                }
            }

            UpdateAnimation();
        }

        private void UpdateRemoteFlashlightAndShiftVisuals()
        {
            bool visible = gameObject.activeInHierarchy && IsInSameStageAsLocalPlayer && !IsDowned;

            // 1. Remote teammate 3D Forward Cone Tactical Flashlight (Volumetric Cone Mesh + SpotLight)
            bool showFlashlight = visible && IsRemoteFlashlightOn;
            if (showFlashlight)
            {
                if (_remoteFlashlightObj == null)
                {
                    _remoteFlashlightObj = NightCombatItemManager.CreateFlashlightConeRig(transform, "RemoteTacticalFlashlight", out _remoteFlashlightSpot, out _remoteFlashlightConeMat);
                }
                if (!_remoteFlashlightObj.activeSelf) _remoteFlashlightObj.SetActive(true);
                Vector3 aimDir = _aimDirection.sqrMagnitude > 0.01f ? _aimDirection : transform.forward;
                aimDir.y = 0f;
                if (aimDir.sqrMagnitude < 0.01f) aimDir = Vector3.forward;
                aimDir.Normalize();
                _remoteFlashlightObj.transform.position = transform.position;
                _remoteFlashlightObj.transform.rotation = Quaternion.LookRotation(aimDir, Vector3.up);
                NightCombatItemManager.UpdateFlashlightRigIntensity(_remoteFlashlightSpot, _remoteFlashlightConeMat, 1f);
            }
            else if (_remoteFlashlightObj != null && _remoteFlashlightObj.activeSelf)
            {
                _remoteFlashlightObj.SetActive(false);
            }

            // 2. Remote teammate CycloneSwing AOE hitbox ring + Stylized Black-Ink Whirlwind Slash VFX
            bool showCyclone = visible && _isRemoteShiftActive && _remoteShiftType == (byte)ShiftAbilityType.CycloneSwing;
            if (showCyclone)
            {
                float cycloneRadius = activeCharacterData != null ? activeCharacterData.cycloneRadius : 2.6f;
                float pulseInterval = activeCharacterData != null && activeCharacterData.cycloneHitInterval > 0.05f
                    ? activeCharacterData.cycloneHitInterval
                    : 0.25f;

                if (_remoteCycloneRing == null)
                {
                    Sprite hazardSp = HitboxSpriteLibrary.HazardCircle;
                    if (hazardSp != null)
                    {
                        _remoteCycloneRing = HitboxSpriteLibrary.CreateGroundSpriteIndicator("RemoteCycloneHitbox", transform, hazardSp, HitboxSpriteLibrary.DefaultOriginalColor, 5);
                        if (_remoteCycloneRing != null)
                        {
                            _remoteCycloneRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                            HitboxSpriteLibrary.SetWorldDiameter(_remoteCycloneRing, cycloneRadius * 2f);
                        }
                    }
                }
                if (_remoteCycloneRing != null)
                {
                    if (!_remoteCycloneRing.gameObject.activeSelf) _remoteCycloneRing.gameObject.SetActive(true);
                    _remoteCycloneRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    _remoteCycloneRing.color = HitboxSpriteLibrary.DefaultOriginalColor;
                }

                _remoteCycloneYaw += Time.deltaTime * 720f;
                _remoteCyclonePulseTimer -= Time.deltaTime;
                _remoteCycloneSfxTimer -= Time.deltaTime;
                if (_remoteCycloneSfxTimer <= 0f)
                {
                    _remoteCycloneSfxTimer = 0.16f;
                    GameAudioManager.Instance?.PlayCycloneSpinPulse(transform.position, isLocalPlayer: false, _remoteCycloneSfxIndex);
                    _remoteCycloneSfxIndex++;
                }
                if (_remoteCyclonePulseTimer <= 0f)
                {
                    _remoteCyclonePulseTimer = pulseInterval;
                    StylizedMeleeSlashVfx.SpawnWhirlwindPulse(transform, cycloneRadius, _remoteCycloneYaw, Mathf.Max(0.22f, pulseInterval * 1.15f));
                }
            }
            else
            {
                _remoteCyclonePulseTimer = 0f;
                _remoteCycloneSfxTimer = 0f;
                _remoteCycloneSfxIndex = 0;
                if (_remoteCycloneRing != null && _remoteCycloneRing.gameObject.activeSelf)
                {
                    _remoteCycloneRing.gameObject.SetActive(false);
                }
            }

            // 3. Remote teammate EagleEye RED Laser Sight (ONLY visible while teammate is holding Shift!)
            bool showRemoteEagleLaser = visible && !_isSitting && !_isSleeping && _isRemoteShiftActive && _remoteShiftType == (byte)ShiftAbilityType.EagleEye;
            if (showRemoteEagleLaser)
            {
                if (_laserSightIndicator == null)
                {
                    _laserSightIndicator = CreateLaserLineRenderer("RemoteEagleLaserSight", new Color(1f, 0.08f, 0.06f, 0.78f), 0.045f);
                }
                if (_laserSightIndicator != null)
                {
                    if (!_laserSightIndicator.gameObject.activeSelf) _laserSightIndicator.gameObject.SetActive(true);
                    Vector3 aimDir = _aimDirection.sqrMagnitude > 0.01f ? _aimDirection : transform.forward;
                    aimDir.y = 0f;
                    if (aimDir.sqrMagnitude < 0.01f) aimDir = Vector3.forward;
                    aimDir.Normalize();

                    Vector3 startPos = transform.position + Vector3.up * 0.18f + aimDir * 0.45f;
                    float laserLen = 28f;
                    Vector3 endPos = startPos + aimDir * laserLen;
                    int mask = ~LayerMask.GetMask("Player", "Ignore Raycast");
                    if (Physics.Raycast(startPos + Vector3.up * 0.35f, aimDir, out RaycastHit hit, laserLen, mask, QueryTriggerInteraction.Ignore))
                    {
                        endPos = new Vector3(hit.point.x, startPos.y, hit.point.z);
                    }
                    _laserSightIndicator.SetPosition(0, startPos);
                    _laserSightIndicator.SetPosition(1, endPos);
                }
            }
            else if (_laserSightIndicator != null && _laserSightIndicator.gameObject.activeSelf)
            {
                _laserSightIndicator.gameObject.SetActive(false);
            }
        }

        // =====================================================
        //  Co-op Shift Ability Visual Sync (Grapple / Toxic / Satchel)
        // =====================================================

        public static void BroadcastAbilityVisual(byte visualType, Vector3 startPos, Vector3 endPos, float radius, float duration)
        {
            if (!EmpireNetworkManager.IsOnline || EmpireNetworkManager.Instance == null) return;

            int sx = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
            int sy = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
            int interiorId = BuildingInteriorManager.CurrentInteriorId;
            ulong myClientId = EmpireNetworkManager.Instance.LocalClientId;

            EmpireNetworkManager.Instance.SendPacket(NetPacketType.AbilityVisualSync, w =>
            {
                w.Write(myClientId);
                w.Write(sx);
                w.Write(sy);
                w.Write(interiorId);
                w.Write(visualType);
                w.Write(startPos.x);
                w.Write(startPos.y);
                w.Write(startPos.z);
                w.Write(endPos.x);
                w.Write(endPos.y);
                w.Write(endPos.z);
                w.Write(radius);
                w.Write(duration);
            });
        }

        public static void HandleRemoteAbilityVisual(
            ulong senderClientId,
            int stageX,
            int stageY,
            int interiorId,
            byte visualType,
            Vector3 startPos,
            Vector3 endPos,
            float radius,
            float duration,
            bool relayIfHost)
        {
            if (relayIfHost && EmpireNetworkManager.Instance != null)
            {
                EmpireNetworkManager.Instance.SendPacket(NetPacketType.AbilityVisualSync, w =>
                {
                    w.Write(senderClientId);
                    w.Write(stageX);
                    w.Write(stageY);
                    w.Write(interiorId);
                    w.Write(visualType);
                    w.Write(startPos.x);
                    w.Write(startPos.y);
                    w.Write(startPos.z);
                    w.Write(endPos.x);
                    w.Write(endPos.y);
                    w.Write(endPos.z);
                    w.Write(radius);
                    w.Write(duration);
                });
            }

            if (EmpireNetworkManager.Instance != null && senderClientId == EmpireNetworkManager.Instance.LocalClientId)
            {
                return;
            }

            int myX = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerX : 64;
            int myY = WorldMapManager.Instance != null ? WorldMapManager.Instance.CurrentPlayerY : 64;
            int myInt = BuildingInteriorManager.CurrentInteriorId;
            if (myX != stageX || myY != stageY || myInt != interiorId) return;

            MonoBehaviour runner = (MonoBehaviour)(PlayerRegistry.LocalPlayer ?? PlayerController.Instance ?? (object)EmpireNetworkManager.Instance);
            if (runner == null) return;

            PlayerController caster = PlayerRegistry.GetPlayerByClientId(senderClientId);
            runner.StartCoroutine(PlayRemoteAbilityVisualRoutine(caster, visualType, startPos, endPos, radius, Mathf.Clamp(duration, 0.1f, 8f)));
        }

        private static System.Collections.IEnumerator PlayRemoteAbilityVisualRoutine(
            PlayerController caster,
            byte visualType,
            Vector3 startPos,
            Vector3 endPos,
            float radius,
            float duration)
        {
            if (visualType == AbilityVisualVaultSlide)
            {
                if (caster != null)
                {
                    caster.StartRemoteVaultSlideVisual(startPos, endPos, radius, duration);
                }
                yield break;
            }

            if (visualType == AbilityVisualGrapple)
            {
                GameObject root = new GameObject("NetRemoteGrappleVisual");
                LineRenderer lr = root.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.08f;
                lr.endWidth = 0.06f;
                lr.useWorldSpace = true;
                Shader sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null) lr.material = new Material(sh);
                lr.startColor = new Color(1f, 0.88f, 0.15f, 0.9f);
                lr.endColor = new Color(1f, 0.72f, 0.05f, 0.9f);

                SpriteRenderer anchorSr = null;
                if (radius > 0.1f)
                {
                    Sprite sp = HitboxSpriteLibrary.CornerLockBrackets;
                    if (sp != null)
                    {
                        anchorSr = HitboxSpriteLibrary.CreateGroundSpriteIndicator("NetGrappleAnchor", root.transform, sp, HitboxSpriteLibrary.DefaultOriginalColor, 7);
                        anchorSr.transform.position = new Vector3(endPos.x, 0.09f, endPos.z);
                        anchorSr.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        HitboxSpriteLibrary.SetWorldDiameter(anchorSr, radius);
                    }
                }

                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.deltaTime;
                    Vector3 curOrigin = caster != null ? (caster.transform.position + Vector3.up * 0.7f) : startPos;
                    lr.SetPosition(0, curOrigin);
                    lr.SetPosition(1, endPos);
                    if (caster != null && radius > 0.1f && Vector3.Distance(caster.transform.position, endPos) < 1.2f)
                    {
                        break;
                    }
                    yield return null;
                }
                Destroy(root);
            }
            else if (visualType == AbilityVisualToxicCloud || visualType == AbilityVisualSatchelMine)
            {
                Sprite hazardSp = HitboxSpriteLibrary.HazardCircle;
                GameObject root = new GameObject(visualType == AbilityVisualToxicCloud ? "NetRemoteToxicCloud" : "NetRemoteSatchelMine");
                root.transform.position = new Vector3(startPos.x, 0.06f, startPos.z);

                if (hazardSp != null)
                {
                    SpriteRenderer sr = HitboxSpriteLibrary.CreateGroundSpriteIndicator("NetHazardCircle", root.transform, hazardSp, HitboxSpriteLibrary.DefaultOriginalColor, 5);
                    if (sr != null)
                    {
                        sr.transform.localPosition = Vector3.zero;
                        sr.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        HitboxSpriteLibrary.SetWorldDiameter(sr, Mathf.Max(0.8f, radius * 2f));
                    }
                }

                if (visualType == AbilityVisualSatchelMine)
                {
                    GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Collider col = box.GetComponent<Collider>();
                    if (col != null) Destroy(col);
                    box.transform.SetParent(root.transform, false);
                    box.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    box.transform.localScale = new Vector3(0.32f, 0.16f, 0.24f);
                    Renderer r = box.GetComponent<Renderer>();
                    if (r != null)
                    {
                        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                        if (unlit != null)
                        {
                            Material m = new Material(unlit);
                            m.color = new Color(0.95f, 0.25f, 0.15f, 1f);
                            r.sharedMaterial = m;
                        }
                    }
                }

                yield return new WaitForSeconds(duration);
                if (root != null) Destroy(root);
            }
        }

        private void FixedUpdateRemotePlayer()
        {
            if (IsSimulatedCoopBot)
            {
                if (IsDowned || (_health != null && _health.IsDead))
                {
                    if (_rb != null) _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y, 0f);
                    return;
                }
                if (_rb != null)
                {
                    float spd = (_isSprinting ? moveSpeed * 1.35f : moveSpeed) * GlobalPlayerSpeedMultiplier;
                    _rb.linearVelocity = new Vector3(_moveInput.x * spd, _rb.linearVelocity.y, _moveInput.y * spd);
                }
                return;
            }

            if (_rb != null)
            {
                // Make remote player kinematic while sitting/sleeping on furniture so PhysX gravity/bed colliders never push them off
                bool onFurniture = _isSitting || _isSleeping;
                if (_rb.isKinematic != onFurniture)
                {
                    _rb.isKinematic = onFurniture;
                    _rb.useGravity = !onFurniture;
                }
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                }
            }
        }

        /// <summary>
        /// ลอจิก AI สำหรับเพื่อนร่วมทีมจำลอง (Co-op Bot Teammate)
        /// - เดินตามคุ้มกันหัวหน้าทีม, หันยิงซอมบี้ที่อยู่ในระยะอัตโนมัติ, และวิ่งเข้ามาชุบชีวิตเมื่อผู้เล่นล้ม (Downed)
        /// </summary>
        private void UpdateSimulatedCoopBotAI()
        {
            if (_health != null && _health.IsDead) return;
            if (IsDowned)
            {
                _moveInput = Vector2.zero;
                return;
            }

            if (_fireCooldownTimer > 0f) _fireCooldownTimer -= Time.deltaTime;
            _botDecisionTimer -= Time.deltaTime;
            _botFireTimer -= Time.deltaTime;

            // รองรับการบังคับผู้เล่นคนที่ 2 (P2) ด้วยปุ่มลูกศร (Arrow Keys) + Right Ctrl / Enter เพื่อยิงปืน
            // สำหรับกรณีต้องการเทสต์บังคับ 2 ตัวละครพร้อมกันบนหน้าจอเดียว!
            if (PartySlotIndex == 1 && Keyboard.current != null)
            {
                Vector2 p2ArrowInput = Vector2.zero;
                if (Keyboard.current.upArrowKey.isPressed) p2ArrowInput.y += 1f;
                if (Keyboard.current.downArrowKey.isPressed) p2ArrowInput.y -= 1f;
                if (Keyboard.current.rightArrowKey.isPressed) p2ArrowInput.x += 1f;
                if (Keyboard.current.leftArrowKey.isPressed) p2ArrowInput.x -= 1f;
                bool p2Shoot = Keyboard.current.rightCtrlKey.isPressed || Keyboard.current.enterKey.isPressed || Keyboard.current.numpad0Key.isPressed;

                if (p2ArrowInput.sqrMagnitude > 0.01f || p2Shoot)
                {
                    _manualP2OverrideTimer = 3.5f;
                }

                if (_manualP2OverrideTimer > 0f)
                {
                    _manualP2OverrideTimer -= Time.deltaTime;
                    if (p2ArrowInput.sqrMagnitude > 1f) p2ArrowInput.Normalize();
                    _moveInput = p2ArrowInput;
                    _isSprinting = Keyboard.current.rightShiftKey.isPressed && _moveInput.sqrMagnitude > 0.01f;

                    if (_moveInput.sqrMagnitude > 0.01f)
                    {
                        _aimDirection = new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;
                        transform.forward = _aimDirection;
                    }

                    if (p2Shoot && _fireCooldownTimer <= 0f)
                    {
                        if (CurrentWeapon != null && CurrentWeapon.currentMagazine <= 0)
                        {
                            CurrentWeapon.currentMagazine = CurrentWeapon.magazineSize > 0 ? CurrentWeapon.magazineSize : 12;
                        }
                        ShootWeapon();
                    }
                    return;
                }
            }

            PlayerController leader = PlayerRegistry.LocalPlayer;
            if (leader == null) return;

            // 1. หากหัวหน้าทีมหรือเพื่อนล้ม (IsDowned) ให้บอทวิ่งเข้าไปชุบชีวิตทันที!
            PlayerController downedAlly = FindNearestDownedTeammate(18f);
            if (downedAlly != null)
            {
                Vector3 toDowned = downedAlly.transform.position - transform.position;
                toDowned.y = 0f;
                float distToDowned = toDowned.magnitude;
                if (distToDowned > ReviveInteractRadius * 0.75f)
                {
                    Vector3 dir = toDowned.normalized;
                    _moveInput = new Vector2(dir.x, dir.z);
                    _isSprinting = true;
                    _aimDirection = dir;
                    transform.forward = dir;
                }
                else
                {
                    _moveInput = Vector2.zero;
                    _isSprinting = false;
                    downedAlly.AddReviveProgress(Time.deltaTime / ReviveHoldDurationSeconds);
                }
                return;
            }

            // 2. เดินเกาะกลุ่มกับหัวหน้าทีม
            Vector3 desiredFollowPos = leader.transform.position + _botMoveTargetOffset;
            Vector3 toFollow = desiredFollowPos - transform.position;
            toFollow.y = 0f;
            float followDist = toFollow.magnitude;

            if (followDist > 14f)
            {
                // วาร์ปตามถ้าหลุดขอบไกลเกินไป
                transform.position = desiredFollowPos + Vector3.up * 0.2f;
                _moveInput = Vector2.zero;
                _isSprinting = false;
            }
            else if (followDist > 1.35f)
            {
                Vector3 dir = toFollow.normalized;
                _moveInput = new Vector2(dir.x, dir.z);
                _isSprinting = followDist > 3.8f;
            }
            else
            {
                _moveInput = Vector2.zero;
                _isSprinting = false;
            }

            // 3. ค้นหาศัตรูที่ใกล้ที่สุดในฉากแล้วยิงช่วยสู้
            BaseEnemyAI nearestEnemy = FindNearestAliveEnemy(13.5f);
            if (nearestEnemy != null)
            {
                Vector3 toEnemy = nearestEnemy.transform.position - transform.position;
                toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude > 0.01f)
                {
                    _aimDirection = toEnemy.normalized;
                    _aimTargetPoint = nearestEnemy.transform.position;
                    transform.forward = _aimDirection;
                }

                if (_botFireTimer <= 0f && _fireCooldownTimer <= 0f)
                {
                    if (CurrentWeapon != null && CurrentWeapon.currentMagazine <= 0)
                    {
                        CurrentWeapon.currentMagazine = CurrentWeapon.magazineSize > 0 ? CurrentWeapon.magazineSize : 12;
                    }
                    ShootWeapon();
                    _botFireTimer = Mathf.Max(0.28f, CurrentWeapon != null ? CurrentWeapon.fireRate * 1.15f : 0.35f);
                }
            }
            else if (_moveInput.sqrMagnitude > 0.05f)
            {
                _aimDirection = new Vector3(_moveInput.x, 0f, _moveInput.y).normalized;
                transform.forward = _aimDirection;
            }
        }

        private BaseEnemyAI FindNearestAliveEnemy(float maxRadius)
        {
            if (GameManager.Instance == null || GameManager.Instance.ActiveEnemies == null) return null;
            BaseEnemyAI best = null;
            float bestDistSq = maxRadius * maxRadius;
            var list = GameManager.Instance.ActiveEnemies;
            for (int i = 0; i < list.Count; i++)
            {
                GameObject go = list[i];
                if (go == null || !go.activeInHierarchy) continue;
                BaseEnemyAI ai = go.GetComponent<BaseEnemyAI>();
                if (ai == null) continue;
                Health h = go.GetComponent<Health>();
                if (h != null && h.IsDead) continue;

                float dSq = (go.transform.position - transform.position).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = ai;
                }
            }
            return best;
        }

        // =====================================================
        //  Co-op Downed & Revive System (Section 4.7)
        // =====================================================

        private bool TryEnterCoopDownedState()
        {
            // หากเล่นคนเดียว (ไม่มีเพื่อนในปาร์ตี้) ให้ตายตามปกติ
            if (PlayerRegistry.GetTotalPlayerCount() <= 1)
            {
                IsDowned = false;
                return false;
            }

            // หากถูกสั่ง Party Wipe แล้ว ห้ามเข้าโหมด Downed อีก ให้ตายสนิททันที
            if (EmpireNetworkManager.Instance != null && EmpireNetworkManager.Instance.HasTriggeredPartyWipe)
            {
                IsDowned = false;
                return false;
            }

            // เช็กก่อนรีเซ็ตเลือด: ถ้าไม่มีเพื่อนคนอื่นที่ยังยืนสู้ได้เหลืออยู่แล้ว (เราคือคนสุดท้ายที่ตาย!)
            // ห้ามฟื้น 1 HP เป็น Downed -> สั่ง Party Wipe ทั้งห้องทันที และให้ตายสนิทเพื่อขึ้น Game Over!
            if (!PlayerRegistry.HasAnyOtherAlivePlayer(this))
            {
                IsDowned = false;
                TriggerPartyWipeDeath();
                return false;
            }

            // ยังมีเพื่อนร่วมทีมรอดชีวิตอยู่ -> เข้าสู่สถานะล้มรอเพื่อนมาช่วย (ไม่จำกัดเวลา ห้ามขึ้น GameOver!)
            IsDowned = true;
            DownedBleedoutTimer = MaxDownedBleedoutSeconds;
            ReviveProgress01 = 0f;
            _hasTriggeredCoopPartyWipe = false;

            // คงเลือดไว้ที่ 1 HP ชั่วคราวระหว่างล้มรอเพื่อน เพื่อไม่ให้ Health.IsDead ล็อกทุกอย่างถาวรจนชุบไม่ได้
            if (_health != null)
            {
                _health.SetHealthFromNetwork(1f, _health.MaxHealth);
                _health.TriggerInvulnerability(2.5f);
            }

            SetSitting(true);
            RefreshOverheadNameLabel();

            if (!IsRemotePlayer)
            {
                PlayerHUD.Instance?.ShowCoopWaitingForSquadBanner("<color=#FFAA33>YOU ARE DOWNED</color>  |  WAITING FOR TEAMMATE TO REVIVE (HOLD [E])");
                if (LootUI.HasInstance && LootUI.Instance.HasDialogHintUI)
                {
                    LootUI.Instance.ShowDialogHint("DOWNED - Waiting for teammate to revive [Hold E]", transform, Vector3.up * 2.3f, 0f);
                }
            }

            Debug.Log($"<color=#F59E0B>[Co-op Revive]</color> {NetworkPlayerName} is DOWNED! Waiting indefinitely for teammate revive (no GameOver while teammates are alive).");
            return true;
        }

        private void TriggerPartyWipeDeath()
        {
            if (_hasTriggeredCoopPartyWipe) return;
            _hasTriggeredCoopPartyWipe = true;

            var all = PlayerRegistry.AllPlayers;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerController p = all[i];
                if (p != null)
                {
                    p.IsDowned = false;
                }
            }

            if (LootUI.HasInstance)
            {
                LootUI.Instance.HideDialogHint(transform);
            }

            Debug.Log("<color=#EF4444>[Co-op Revive]</color> PARTY WIPE! All operatives are downed/dead.");
            if (EmpireNetworkManager.Instance != null)
            {
                EmpireNetworkManager.Instance.NotifyPartyWipe();
            }
            else
            {
                PlayerHUD hud = PlayerHUD.Instance ?? Object.FindFirstObjectByType<PlayerHUD>();
                hud?.ShowCoopPartyWipeGameOver();
            }
        }

        public void ForcePartyWipeDeathFromNetwork()
        {
            bool wasDowned = IsDowned;
            IsDowned = false;
            DownedBleedoutTimer = 0f;
            ReviveProgress01 = 0f;
            _hasTriggeredCoopPartyWipe = true;
            if (wasDowned)
            {
                SetSitting(false);
            }

            if (LootUI.HasInstance)
            {
                LootUI.Instance.HideDialogHint(transform);
            }

            if (!IsRemotePlayer && _health != null && !_health.IsDead)
            {
                _health.SetHealthFromNetwork(0f, _health.MaxHealth);
                HandlePlayerDeath();
            }
        }

        private void UpdateCoopDownedAndRevive()
        {
            if (IsDowned)
            {
                if (_health != null)
                {
                    // ป้องกันซอมบี้ตีซ้ำตอนล้มรอชุบ (ไม่จำกัดเวลา รอจนกว่าเพื่อนจะมาชุบหรือตายยกตี้)
                    _health.TriggerInvulnerability(0.5f);
                }

                // ตรวจว่าเพื่อนทุกคนในปาร์ตี้ล้ม/ตายหมดแล้วหรือยัง (Party Wipe)
                if (!IsRemotePlayer && PlayerRegistry.AreAllPlayersDeadOrDowned())
                {
                    IsDowned = false;
                    SetSitting(false);
                    TriggerPartyWipeDeath();
                    if (_health != null && !_health.IsDead)
                    {
                        _health.SetHealthFromNetwork(0f, _health.MaxHealth);
                        _health.onDeath?.Invoke();
                    }
                    return;
                }

                if (!UnlimitedDownedDuration)
                {
                    DownedBleedoutTimer -= Time.deltaTime;
                    if (DownedBleedoutTimer <= 0f)
                    {
                        IsDowned = false;
                        SetSitting(false);
                        if (_health != null && !_health.IsDead)
                        {
                            _health.SetHealthFromNetwork(0f, _health.MaxHealth);
                            _health.onDeath?.Invoke();
                        }
                        return;
                    }
                }

                // ตราบใดที่ยังมีเพื่อนรอดชีวิตอยู่ในโหมด Online/Co-op ให้รอเพื่อนมาช่วยต่อไปเรื่อยๆ ห้ามตายขึ้น GameOver!
                if (!IsRemotePlayer)
                {
                    RefreshOverheadNameLabel();
                    if (LootUI.HasInstance && LootUI.Instance.HasDialogHintUI)
                    {
                        string msg = ReviveProgress01 > 0.01f
                            ? $"REVIVING... {(ReviveProgress01 * 100f):F0}%"
                            : "DOWNED - Waiting for teammate to revive [Hold E]";
                        LootUI.Instance.ShowDialogHint(msg, transform, Vector3.up * 2.3f, 0f);
                    }
                }
                return;
            }

            // หากเรายืนอยู่และกดปุ่ม [E] ค้างใกล้เพื่อนที่ล้มอยู่ (ระยะ 2.6m, ด่านเดียวกัน) ให้ชุบชีวิตเพื่อน
            if (!IsRemotePlayer)
            {
                PlayerController downedAlly = FindNearestDownedTeammate(ReviveInteractRadius);
                bool holdingE = (Keyboard.current != null && Keyboard.current.eKey.isPressed);
#if ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKey(KeyCode.E)) holdingE = true;
#endif
                if (downedAlly != null && holdingE)
                {
                    float delta = Time.deltaTime / ReviveHoldDurationSeconds;
                    bool completed = downedAlly.ReviveProgress01 + delta >= 1f;
                    downedAlly.AddReviveProgress(delta);
                    downedAlly.RefreshOverheadNameLabel();

                    // ส่งซิงค์ความคืบหน้าการชุบชีวิตข้าม Network ให้เครื่องเพื่อนที่ล้มฟื้นจริง!
                    if (EmpireNetworkManager.IsOnline && EmpireNetworkManager.Instance != null)
                    {
                        _revivePacketSendTimer -= Time.deltaTime;
                        if (completed || _revivePacketSendTimer <= 0f)
                        {
                            _revivePacketSendTimer = 0.1f;
                            ulong targetId = downedAlly.NetworkClientId;
                            float prog = completed ? 1f : downedAlly.ReviveProgress01;
                            EmpireNetworkManager.Instance.SendPacket(NetPacketType.ReviveAction, w =>
                            {
                                w.Write(targetId);
                                w.Write(prog);
                                w.Write(completed);
                            });
                        }
                    }
                }
            }
        }

        public static void HandleIncomingReviveAction(ulong targetClientId, float progress01, bool isCompleted)
        {
            PlayerController target = null;
            if (EmpireNetworkManager.Instance != null && targetClientId == EmpireNetworkManager.Instance.LocalClientId)
            {
                target = PlayerRegistry.LocalPlayer ?? PlayerController.Instance;
            }
            else
            {
                target = PlayerRegistry.GetPlayerByClientId(targetClientId);
            }

            if (target == null) return;

            target.ReviveProgress01 = Mathf.Clamp01(progress01);
            if (isCompleted)
            {
                target.CompleteRevive();
            }
            else
            {
                target.RefreshOverheadNameLabel();
            }
        }

        public PlayerController FindNearestDownedTeammate(float radius)
        {
            PlayerController best = null;
            float bestDistSq = radius * radius;
            var all = PlayerRegistry.AllPlayers;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerController candidate = all[i];
                if (candidate == null || candidate == this || !candidate.IsDowned) continue;
                if (!candidate.IsInSameStageAsLocalPlayer || !candidate.gameObject.activeInHierarchy) continue;
                float dSq = (candidate.transform.position - transform.position).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = candidate;
                }
            }
            return best;
        }

        public void AddReviveProgress(float delta01)
        {
            if (!IsDowned) return;
            ReviveProgress01 = Mathf.Clamp01(ReviveProgress01 + delta01);
            if (ReviveProgress01 >= 1f)
            {
                CompleteRevive();
            }
        }

        public void CompleteRevive()
        {
            if (!IsDowned) return;
            IsDowned = false;
            DownedBleedoutTimer = 0f;
            ReviveProgress01 = 0f;
            _hasTriggeredCoopPartyWipe = false;
            SetSitting(false);

            if (_health != null)
            {
                _health.ResetHealth();
                // ฟื้นขึ้นมาด้วยเลือด 30% ตาม GDD Section 4.7
                float targetHp = Mathf.Max(15f, _health.MaxHealth * 0.30f);
                _health.SetHealthFromNetwork(targetHp, _health.MaxHealth);
                _health.TriggerInvulnerability(2.5f);
            }

            RefreshOverheadNameLabel();
            if (!IsRemotePlayer && LootUI.HasInstance)
            {
                LootUI.Instance.HideDialogHint(transform);
            }

            if (!IsRemotePlayer)
            {
                PlayerHUD.Instance?.HideCoopWaitingBanner();
            }

            Debug.Log($"<color=#22C55E>[Co-op Revive]</color> {NetworkPlayerName} was REVIVED at 30% HP!");
        }

        // =====================================================
        //  Combat & Loot Network Notification Hooks
        // =====================================================

        private void NotifyNetworkShoot(
            Vector3 spawnPos,
            Vector3 aimDir,
            Vector3 targetPoint,
            string weaponName,
            float finalDamage,
            float weaponRange,
            bool isRocket,
            int pelletCount = 1,
            float spreadAngle = 0f,
            bool canPierce = false,
            string visualId = "Bullet")
        {
            if (IsRemotePlayer || !EmpireNetworkManager.IsOnline) return;
            NetworkPlayerBridge bridge = GetComponent<NetworkPlayerBridge>();
            if (bridge != null)
            {
                bridge.NotifyLocalWeaponFired(spawnPos, aimDir, targetPoint, weaponName, finalDamage, weaponRange, isRocket, pelletCount, spreadAngle, canPierce, visualId);
            }
        }

        private void NotifyNetworkMelee(Vector3 attackPoint, Vector3 aimDir, string weaponName, int comboStep, float damage, float radius)
        {
            if (IsRemotePlayer || !EmpireNetworkManager.IsOnline) return;
            NetworkPlayerBridge bridge = GetComponent<NetworkPlayerBridge>();
            if (bridge != null)
            {
                bridge.NotifyLocalMeleeSwing(attackPoint, aimDir, weaponName, comboStep, damage, radius);
            }
        }

        private bool TryNetworkClaimCollectible(CollectibleItem item)
        {
            if (item == null || item.IsCollected) return true;
            if (!EmpireNetworkManager.IsOnline || EmpireNetworkManager.IsOnlineHost)
            {
                // เครื่อง Host ตรวจสอบผ่าน NetworkLootManager และอนุญาตทันที
                if (EmpireNetworkManager.IsOnlineHost && NetworkLootManager.Instance != null)
                {
                    return !NetworkLootManager.Instance.TryClaimLootOnHostImmediate(item, this);
                }
                return false;
            }

            // หาก Client เดินแยกไปอยู่คนละช่องพิกัดกับ Host และไอเทมนั้นไม่ได้มาจาก Host ให้เก็บได้ทันที
            if (!item.IsSpawnedFromNetwork && WorldMapManager.Instance != null)
            {
                PlayerController hostAvatar = PlayerRegistry.GetPlayerByClientId(0);
                if (hostAvatar != null &&
                    (hostAvatar.NetworkStageX != WorldMapManager.Instance.CurrentPlayerX ||
                     hostAvatar.NetworkStageY != WorldMapManager.Instance.CurrentPlayerY))
                {
                    return false;
                }
            }

            // เครื่อง Client ส่ง Atomic Claim ไปหา Host เพื่อป้องกัน Loot Dupe 100%
            if (NetworkLootManager.Instance != null)
            {
                NetworkLootManager.Instance.RequestClaimLootFromClient(item);
                return true;
            }
            return false;
        }
    }
}
