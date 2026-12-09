using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TheLastEmpire
{
    // =========================================================================
    //  1. Vanguard: Adrenaline Rush
    // =========================================================================
    public class AdrenalineRushAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Adrenaline Rush";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "+75% Speed, +30% Attack Rate, 20% Dmg Resistance, Rapid Hunger Drain";
        public bool IsActive => _isActive;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null && _player.ActiveCharacterData.shiftCooldown > 0f)
            ? _player.ActiveCharacterData.shiftCooldown
            : 4.0f;

        private PlayerController _player;
        private bool _isActive = false;
        private float _cooldownTimer = 0f;
        private float _activeTime = 0f;
        private const float MaxActiveDuration = 4.0f;

        public void Initialize(PlayerController player)
        {
            _player = player;
        }

        public void OnShiftPressed() { }

        public void OnShiftHeld()
        {
            if (_player == null || _player.CurrentHunger <= 0f || _cooldownTimer > 0f)
            {
                if (_isActive) OnShiftReleased();
                return;
            }

            if (!_isActive)
            {
                _isActive = true;
                _activeTime = 0f;
            }
        }

        public void OnShiftReleased()
        {
            if (_isActive)
            {
                _isActive = false;
                _cooldownTimer = CooldownDuration;
            }
        }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isActive && _player != null)
            {
                _activeTime += Time.deltaTime;
                if (_activeTime >= MaxActiveDuration)
                {
                    OnShiftReleased();
                    return;
                }

                // Extra hunger drain applied during adrenaline state (configured in CharacterData)
                float drainRate = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.adrenalineHungerDrainRate : 1.5f;
                _player.DrainHunger(Time.deltaTime * drainRate);
            }
        }

        public void OnDestroy() { _isActive = false; }
    }

    // =========================================================================
    //  2. Juggernaut: Unstoppable Charge
    // =========================================================================
    public class UnstoppableChargeAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Unstoppable Charge";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Burst dash that deflects bullets, deals impact damage, and stuns enemies";
        public bool IsActive => _isCharging;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftCooldown : 5.0f;

        private PlayerController _player;
        private bool _isCharging = false;
        private float _chargeTimer = 0f;
        private float _cooldownTimer = 0f;
        private Vector3 _chargeDir;
        private readonly HashSet<int> _hitEnemyIds = new HashSet<int>();

        private float GetChargeSpeed() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.chargeSpeed : 18f;
        private float GetChargeDuration() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.chargeDuration : 0.35f;
        private float GetChargeDamage() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.chargeDamage : 25f;
        private float GetChargeStunDuration() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.chargeStunDuration : 1.0f;
        private float GetChargeHungerCost() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.chargeHungerCost : 5.0f;

        public void Initialize(PlayerController player)
        {
            _player = player;
        }

        public void OnShiftPressed()
        {
            if (_player == null || _cooldownTimer > 0f || _isCharging) return;

            Vector2 moveInput = _player.MoveInput;
            _chargeDir = moveInput.sqrMagnitude > 0.05f 
                ? new Vector3(moveInput.x, 0f, moveInput.y).normalized 
                : new Vector3(_player.AimDirection.x, 0f, _player.AimDirection.z).normalized;

            if (_chargeDir.sqrMagnitude < 0.01f) _chargeDir = Vector3.right;

            _hitEnemyIds.Clear();
            _isCharging = true;
            _chargeTimer = GetChargeDuration();
            _cooldownTimer = CooldownDuration;
            _player.DrainHunger(GetChargeHungerCost()); // Configured hunger cost for burst

            Rigidbody playerRb = _player.GetComponent<Rigidbody>();
            if (playerRb != null)
            {
                playerRb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            }
        }

        public void OnShiftHeld() { }
        public void OnShiftReleased() { }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isCharging && _player != null)
            {
                _chargeTimer -= Time.deltaTime;

                float speed = GetChargeSpeed();
                float damage = GetChargeDamage();
                float stun = GetChargeStunDuration();

                // Move with high speed strictly on XZ plane (no vertical launch!)
                Rigidbody rb = _player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
                    rb.linearVelocity = new Vector3(_chargeDir.x * speed, 0f, _chargeDir.z * speed);
                }

                // Deflect incoming enemy projectiles during Unstoppable Charge (synced across Co-op)
                if (!_player.IsRemotePlayer)
                {
                    Collider[] projHits = Physics.OverlapSphere(_player.transform.position, 1.9f, ~0, QueryTriggerInteraction.Collide);
                    for (int i = 0; i < projHits.Length; i++)
                    {
                        Collider h = projHits[i];
                        if (h == null) continue;
                        Projectile proj = h.GetComponent<Projectile>() ?? h.GetComponentInParent<Projectile>();
                        if (proj != null && proj.gameObject.activeInHierarchy && proj.IsEnemyShot)
                        {
                            Vector3 projPos = proj.transform.position;
                            Vector3 incomingDir = proj.transform.forward;
                            incomingDir.y = 0f;
                            if (incomingDir.sqrMagnitude > 0.0001f) incomingDir.Normalize();
                            else incomingDir = Vector3.forward;

                            Vector3 away = projPos - _player.transform.position;
                            away.y = 0f;
                            if (away.sqrMagnitude < 0.01f) away = _chargeDir;
                            away.Normalize();

                            proj.Deflect(away, _player.gameObject);
                            TheLastEmpire.Network.NetworkPlayerBridge.BroadcastLocalProjectileDeflect(projPos, incomingDir, away);
                        }
                    }
                }

                // Check collisions with enemies in frontal cone (hit each enemy cleanly once per charge)
                Collider[] hits = Physics.OverlapSphere(_player.transform.position, 1.8f);
                foreach (var h in hits)
                {
                    if (h != null && (h.CompareTag("Enemy") || h.GetComponent<BaseEnemyAI>() != null))
                    {
                        int enemyKey = h.gameObject.GetInstanceID();
                        if (!_hitEnemyIds.Add(enemyKey)) continue;

                        Health enemyHealth = h.GetComponent<Health>();
                        if (enemyHealth != null && !enemyHealth.IsDead)
                        {
                            enemyHealth.TakeDamage(damage);
                        }

                        BaseEnemyAI ai = h.GetComponent<BaseEnemyAI>();
                        if (ai != null)
                        {
                            Vector3 pushDir = h.transform.position - _player.transform.position;
                            pushDir.y = 0f;
                            pushDir = pushDir.sqrMagnitude > 0.001f ? pushDir.normalized : _chargeDir;
                            ai.ApplyMeleeKnockback(pushDir, speed, stun); // Horizontal-only impact knockback + temp Y freeze
                        }
                    }
                }

                if (_chargeTimer <= 0f)
                {
                    _isCharging = false;
                    _hitEnemyIds.Clear();
                    if (rb != null)
                    {
                        rb.constraints = RigidbodyConstraints.FreezeRotation;
                    }
                }
            }
        }

        public void OnDestroy()
        {
            if (_isCharging && _player != null)
            {
                Rigidbody rb = _player.GetComponent<Rigidbody>();
                if (rb != null) rb.constraints = RigidbodyConstraints.FreezeRotation;
            }
            _isCharging = false;
        }
    }

    // =========================================================================
    //  3. Phantom: Shadow Step
    // =========================================================================
    public class ShadowStepAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Shadow Step";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Phase into shadow, walk through enemies, guaranteed critical strike on exit";
        public bool IsActive => _isInShadow;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null && _player.ActiveCharacterData.shiftCooldown > 0f)
            ? _player.ActiveCharacterData.shiftCooldown
            : 5.0f;

        private PlayerController _player;
        private bool _isInShadow = false;
        private bool _hasGuaranteedCrit = false;
        private float _cooldownTimer = 0f;
        private float _activeTime = 0f;
        private const float MaxShadowDuration = 4.0f;
        private SpriteRenderer _sr;
        private Color _originalColor = Color.white;

        public bool HasGuaranteedCrit => _hasGuaranteedCrit;

        public void Initialize(PlayerController player)
        {
            _player = player;
            if (_player != null)
            {
                _sr = _player.GetComponent<SpriteRenderer>();
                if (_sr != null) _originalColor = _sr.color;
            }
        }

        public void OnShiftPressed() { }

        public void OnShiftHeld()
        {
            if (_player == null || _player.CurrentHunger <= 0f || _cooldownTimer > 0f)
            {
                if (_isInShadow) OnShiftReleased();
                return;
            }

            if (!_isInShadow)
            {
                _isInShadow = true;
                _activeTime = 0f;
                if (_sr != null)
                {
                    _sr.color = new Color(0.4f, 0.5f, 1f, 0.45f); // Ghost blue tint
                }
            }
        }

        public void OnShiftReleased()
        {
            if (_isInShadow)
            {
                _isInShadow = false;
                _hasGuaranteedCrit = true; // Next attack lands critical damage!
                _cooldownTimer = CooldownDuration;
                if (_sr != null)
                {
                    _sr.color = _originalColor;
                }
            }
        }

        public void ConsumeCritBonus()
        {
            _hasGuaranteedCrit = false;
        }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isInShadow && _player != null)
            {
                _activeTime += Time.deltaTime;
                if (_activeTime >= MaxShadowDuration)
                {
                    OnShiftReleased();
                    return;
                }

                // Extra hunger drain applied in shadow form
                float drainRate = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shadowHungerDrainRate : 2.5f;
                _player.DrainHunger(Time.deltaTime * drainRate);
            }
        }

        public void OnDestroy()
        {
            _isInShadow = false;
            if (_sr != null) _sr.color = _originalColor;
        }
    }

    // =========================================================================
    //  4. Marksman: Eagle Eye
    // =========================================================================
    public class EagleEyeAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Eagle Eye";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Tactical stance: camera zooms out, expanded weapon range, piercing bullets";
        public bool IsActive => _isAiming;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null && _player.ActiveCharacterData.shiftCooldown > 0f)
            ? _player.ActiveCharacterData.shiftCooldown
            : 3.0f;

        private PlayerController _player;
        private bool _isAiming = false;
        private float _cooldownTimer = 0f;
        private Camera _cam;
        private float _defaultCamSize = 5.0f;
        private float _targetCamSize = 7.0f;

        public void Initialize(PlayerController player)
        {
            _player = player;
            _cam = Camera.main;
            if (_cam != null)
            {
                _defaultCamSize = _cam.orthographic ? _cam.orthographicSize : _cam.fieldOfView;
                float zoomMult = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.eagleEyeZoomMultiplier : 1.30f;
                _targetCamSize = _defaultCamSize * zoomMult;
            }
        }

        public void OnShiftPressed() { }

        public void OnShiftHeld()
        {
            if (_player == null || _player.CurrentHunger <= 0f || _cooldownTimer > 0f)
            {
                if (_isAiming) OnShiftReleased();
                return;
            }

            _isAiming = true;
        }

        public void OnShiftReleased()
        {
            if (_isAiming)
            {
                _isAiming = false;
                _cooldownTimer = CooldownDuration;
            }
        }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_cam != null)
            {
                float zoomMult = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.eagleEyeZoomMultiplier : 1.30f;
                _targetCamSize = _defaultCamSize * zoomMult;

                float target = _isAiming ? _targetCamSize : _defaultCamSize;
                if (_cam.orthographic)
                {
                    _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, target, Time.deltaTime * 5f);
                }
                else
                {
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, target, Time.deltaTime * 5f);
                }
            }

            if (_isAiming && _player != null)
            {
                float drainRate = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.eagleEyeHungerDrainRate : 0.8f;
                _player.DrainHunger(Time.deltaTime * drainRate);
            }
        }

        public void OnDestroy()
        {
            _isAiming = false;
            if (_cam != null)
            {
                if (_cam.orthographic) _cam.orthographicSize = _defaultCamSize;
                else _cam.fieldOfView = _defaultCamSize;
            }
        }
    }

    // =========================================================================
    
    // =========================================================================
    //  5. Scavenger: Grappling Hook (Spider-Man Cable / Wire Launcher)
    // =========================================================================
    public class GrapplingHookAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Grappling Hook";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Fires a survival grappling wire forward: latches onto buildings/obstacles and zips you directly to the point.";
        public bool IsActive => _isPulling || _isExtendingMiss;
        public bool IsPulling => _isPulling;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftCooldown : 3.0f;

        private PlayerController _player;
        private bool _isPulling = false;
        private bool _isExtendingMiss = false;
        private float _cooldownTimer = 0f;
        private float _pullTimer = 0f;
        private const float MaxPullDuration = 1.2f;

        private Vector3 _hookTargetPoint;
        private Vector3 _hookLatchWorldPoint;
        private LineRenderer _cableLine;
        private GameObject _hookAnchorVisual;
        private SpriteRenderer _hookAnchorSprite;
        private SpriteRenderer _previewTargetBracket;
        private SpriteRenderer _previewDirectionChevron;
        private LineRenderer _previewAimLine;
        private float _lastDistanceToTarget = 999f;
        private float _stuckTimer = 0f;

        private float GetGrappleRange() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.grappleRange : 18f;
        private float GetGrapplePullSpeed() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.grapplePullSpeed : 22f;
        private float GetGrappleHungerCost() => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.grappleHungerCost : 3.5f;

        public void Initialize(PlayerController player)
        {
            _player = player;
            CreateCableRenderer();
            CreatePreviewVisuals();
        }

        private bool TryFindGrappleLatch(out Vector3 origin, out Vector3 aimDir, out RaycastHit validHit)
        {
            validHit = default;
            origin = _player.transform.position + Vector3.up * 0.7f;
            aimDir = _player.AimDirection;
            aimDir.y = 0f;
            if (aimDir.sqrMagnitude < 0.01f) aimDir = _player.transform.forward;
            aimDir.Normalize();

            float maxRange = GetGrappleRange();
            RaycastHit[] hits = Physics.RaycastAll(origin, aimDir, maxRange, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (h.collider.transform.root == _player.transform.root) continue;
                if (h.collider.CompareTag("Player")) continue;
                if (h.collider.isTrigger) continue;
                if (h.collider.GetComponent<CollectibleItem>() != null) continue;
                if (h.normal.y > 0.65f) continue;
                if (h.collider.CompareTag("Enemy") || h.collider.GetComponent<BaseEnemyAI>() != null) continue;

                validHit = h;
                return true;
            }

            return false;
        }

        public void OnShiftPressed()
        {
            if (_player == null || _cooldownTimer > 0f || _isPulling || _player.CurrentHunger <= 0f) return;

            float maxRange = GetGrappleRange();
            if (TryFindGrappleLatch(out Vector3 origin, out Vector3 aimDir, out RaycastHit hit))
            {
                Vector3 latchPt = hit.point;

                // Position target slightly away from wall along normal so player doesn't clip
                Vector3 standPos = latchPt + hit.normal * 0.8f;
                standPos.y = _player.transform.position.y; // Keep player level on ground

                _hookTargetPoint = standPos;
                _hookLatchWorldPoint = latchPt;
                _lastDistanceToTarget = Vector3.Distance(_player.transform.position, _hookTargetPoint);
                _stuckTimer = 0f;
                _isPulling = true;
                _pullTimer = MaxPullDuration;
                _cooldownTimer = CooldownDuration;

                _player.DrainHunger(GetGrappleHungerCost());

                HidePreviewVisuals();
                ShowCable(origin, latchPt);
                CreateAnchorVisual(latchPt, hit.normal);
                PlayerController.BroadcastAbilityVisual(PlayerController.AbilityVisualGrapple, origin, latchPt, 1.25f, MaxPullDuration);
            }
            else
            {
                // Missed: shoot yellow wire forward briefly with short cooldown
                Vector3 missPt = origin + aimDir * (maxRange * 0.75f);
                _isExtendingMiss = true;
                _pullTimer = 0.22f;
                _cooldownTimer = 0.8f;
                HidePreviewVisuals();
                ShowCable(origin, missPt);
                PlayerController.BroadcastAbilityVisual(PlayerController.AbilityVisualGrapple, origin, missPt, 0f, 0.22f);
            }
        }

        public void OnShiftHeld() { }
        public void OnShiftReleased() { }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isExtendingMiss)
            {
                _pullTimer -= Time.deltaTime;
                if (_cableLine != null && _player != null)
                {
                    _cableLine.SetPosition(0, _player.transform.position + Vector3.up * 0.7f);
                }
                if (_pullTimer <= 0f)
                {
                    _isExtendingMiss = false;
                    HideCable();
                }
                return;
            }

            if (_isPulling && _player != null)
            {
                _pullTimer -= Time.deltaTime;

                Vector3 currentPos = _player.transform.position;
                Vector3 toTarget = _hookTargetPoint - currentPos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                // Update cable origin to player's current moving position
                if (_cableLine != null)
                {
                    _cableLine.SetPosition(0, currentPos + Vector3.up * 0.7f);
                }

                // Yellow anchor hitbox bracket & directional chevron (no spin, 25% alpha)
                if (_hookAnchorSprite != null)
                {
                    HitboxSpriteLibrary.SetWorldDiameter(_hookAnchorSprite, 1.25f);
                    _hookAnchorSprite.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                    _hookAnchorSprite.color = HitboxSpriteLibrary.DefaultOriginalColor;
                }
                if (_previewDirectionChevron != null && _previewDirectionChevron.sprite != null && dist > 1.2f)
                {
                    if (!_previewDirectionChevron.gameObject.activeSelf) _previewDirectionChevron.gameObject.SetActive(true);
                    Vector3 dir = toTarget.normalized;
                    Vector3 mid = currentPos + dir * Mathf.Min(dist * 0.5f, 2.2f);
                    _previewDirectionChevron.transform.position = new Vector3(mid.x, 0.12f, mid.z);
                    _previewDirectionChevron.transform.rotation = HitboxSpriteLibrary.GetGroundChevronRotation(dir);
                    float bw = _previewDirectionChevron.sprite.bounds.size.x;
                    float bh = _previewDirectionChevron.sprite.bounds.size.y;
                    if (bw > 0.001f && bh > 0.001f)
                        _previewDirectionChevron.transform.localScale = new Vector3(1.5f / bw, 0.75f / bh, 1f);
                    _previewDirectionChevron.color = HitboxSpriteLibrary.DefaultOriginalColor;
                }

                // Grant brief invulnerability (I-Frames) during high-speed pull
                if (_player.PlayerHealth != null)
                {
                    _player.PlayerHealth.TriggerInvulnerability(0.1f);
                }

                // Detect if player is stuck against an obstacle
                if (Mathf.Abs(dist - _lastDistanceToTarget) < 0.05f)
                {
                    _stuckTimer += Time.deltaTime;
                }
                else
                {
                    _stuckTimer = 0f;
                }
                _lastDistanceToTarget = dist;

                // Check arrival, timeout, or stuck
                if (dist < 0.9f || _pullTimer <= 0f || _stuckTimer > 0.25f)
                {
                    EndGrapplePull();
                    return;
                }

                // Rapid pull towards target
                float speed = GetGrapplePullSpeed();
                Vector3 pullVelocity = toTarget.normalized * speed;

                Rigidbody rb = _player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = new Vector3(pullVelocity.x, rb.linearVelocity.y, pullVelocity.z);
                }

                // Make player face pulling direction
                if (toTarget.sqrMagnitude > 0.05f)
                {
                    _player.transform.forward = toTarget.normalized;
                }
                return;
            }

            // Keep grapple aim preview completely hidden until Shift is actually pressed
            HidePreviewVisuals();
        }

        private void UpdateGrappleYellowAimPreview()
        {
            if (_player == null || _player.IsRemotePlayer || _player.IsDowned ||
                (_player.PlayerHealth != null && _player.PlayerHealth.IsDead) ||
                _cooldownTimer > 0f || _player.CurrentHunger <= 0f ||
                (WeatherManager.Instance != null && WeatherManager.Instance.IsShiftBlockedByWeather) ||
                (PopUpManager.Instance != null && PopUpManager.Instance.HasActivePopUps) ||
                (BuildingPlacer.Instance != null && BuildingPlacer.Instance.ShouldBlockCombat))
            {
                HidePreviewVisuals();
                return;
            }

            if (_previewTargetBracket == null || _previewDirectionChevron == null || _previewAimLine == null)
            {
                CreatePreviewVisuals();
            }

            if (TryFindGrappleLatch(out Vector3 origin, out Vector3 aimDir, out RaycastHit hit))
            {
                Vector3 latchPt = hit.point;
                Vector3 groundLatch = new Vector3(latchPt.x + hit.normal.x * 0.35f, 0.09f, latchPt.z + hit.normal.z * 0.35f);

                // Yellow target lock-on corner bracket (UI_Hitbox_Sprites_5 — original yellow, no spin, 25% alpha)
                if (_previewTargetBracket != null)
                {
                    if (_previewTargetBracket.sprite == null) _previewTargetBracket.sprite = HitboxSpriteLibrary.CornerLockBrackets;
                    if (_previewTargetBracket.sprite != null)
                    {
                        if (!_previewTargetBracket.gameObject.activeSelf) _previewTargetBracket.gameObject.SetActive(true);
                        _previewTargetBracket.transform.position = groundLatch;
                        _previewTargetBracket.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                        HitboxSpriteLibrary.SetWorldDiameter(_previewTargetBracket, 1.2f);
                        _previewTargetBracket.color = HitboxSpriteLibrary.DefaultOriginalColor;
                    }
                }

                // Subtle yellow guide wire from player to latch target
                if (_previewAimLine != null)
                {
                    if (!_previewAimLine.enabled) _previewAimLine.enabled = true;
                    _previewAimLine.SetPosition(0, new Vector3(origin.x, 0.14f, origin.z));
                    _previewAimLine.SetPosition(1, new Vector3(latchPt.x, 0.14f, latchPt.z));
                }

                // Yellow directional chevrons (UI_Hitbox_Sprites_7) along grapple path (original yellow, 25% alpha)
                if (_previewDirectionChevron != null)
                {
                    if (_previewDirectionChevron.sprite == null) _previewDirectionChevron.sprite = HitboxSpriteLibrary.DirectionalChevrons;
                    float dist = Vector3.Distance(origin, latchPt);
                    if (_previewDirectionChevron.sprite != null && dist > 1.8f)
                    {
                        if (!_previewDirectionChevron.gameObject.activeSelf) _previewDirectionChevron.gameObject.SetActive(true);
                        Vector3 chevPos = origin + aimDir * Mathf.Min(dist * 0.5f, 2.2f);
                        _previewDirectionChevron.transform.position = new Vector3(chevPos.x, 0.10f, chevPos.z);
                        _previewDirectionChevron.transform.rotation = HitboxSpriteLibrary.GetGroundChevronRotation(aimDir);
                        float bw = _previewDirectionChevron.sprite.bounds.size.x;
                        float bh = _previewDirectionChevron.sprite.bounds.size.y;
                        if (bw > 0.001f && bh > 0.001f)
                            _previewDirectionChevron.transform.localScale = new Vector3(1.25f / bw, 0.62f / bh, 1f);
                        _previewDirectionChevron.color = HitboxSpriteLibrary.DefaultOriginalColor;
                    }
                    else if (_previewDirectionChevron.gameObject.activeSelf)
                    {
                        _previewDirectionChevron.gameObject.SetActive(false);
                    }
                }
            }
            else
            {
                HidePreviewVisuals();
            }
        }

        private void EndGrapplePull()
        {
            _isPulling = false;
            HideCable();
            HidePreviewVisuals();
            if (_hookAnchorVisual != null)
            {
                GameObject.Destroy(_hookAnchorVisual);
                _hookAnchorVisual = null;
                _hookAnchorSprite = null;
            }
            if (_player != null)
            {
                Rigidbody rb = _player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = Vector3.zero;
                }
            }
        }

        private void CreatePreviewVisuals()
        {
            if (_player == null) return;

            if (_previewTargetBracket == null)
            {
                _previewTargetBracket = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                    "GrappleYellowTargetBracket", null, HitboxSpriteLibrary.CornerLockBrackets, HitboxSpriteLibrary.GrappleYellow, 7);
                _previewTargetBracket.gameObject.SetActive(false);
            }

            if (_previewDirectionChevron == null)
            {
                _previewDirectionChevron = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                    "GrappleYellowChevron", null, HitboxSpriteLibrary.DirectionalChevrons, HitboxSpriteLibrary.GrappleYellow, 6);
                _previewDirectionChevron.gameObject.SetActive(false);
            }

            if (_previewAimLine == null)
            {
                GameObject lineObj = new GameObject("GrappleYellowAimLine");
                lineObj.transform.SetParent(_player.transform, false);
                _previewAimLine = lineObj.AddComponent<LineRenderer>();
                _previewAimLine.startWidth = 0.035f;
                _previewAimLine.endWidth = 0.025f;
                _previewAimLine.useWorldSpace = true;
                _previewAimLine.loop = false;
                _previewAimLine.positionCount = 2;

                Material mat = new Material(Shader.Find("Sprites/Default"));
                Color c = new Color(1f, 0.92f, 0.12f, 0.45f);
                mat.color = c;
                _previewAimLine.material = mat;
                _previewAimLine.startColor = c;
                _previewAimLine.endColor = new Color(1f, 0.96f, 0.25f, 0.75f);
                _previewAimLine.enabled = false;
            }
        }

        private void HidePreviewVisuals()
        {
            if (_previewTargetBracket != null && _previewTargetBracket.gameObject.activeSelf)
                _previewTargetBracket.gameObject.SetActive(false);
            if (_previewDirectionChevron != null && _previewDirectionChevron.gameObject.activeSelf)
                _previewDirectionChevron.gameObject.SetActive(false);
            if (_previewAimLine != null && _previewAimLine.enabled)
                _previewAimLine.enabled = false;
        }

        private void CreateCableRenderer()
        {
            if (_cableLine != null || _player == null) return;

            GameObject cableObj = new GameObject("GrappleCableRenderer");
            cableObj.transform.SetParent(_player.transform);
            cableObj.transform.localPosition = Vector3.zero;

            _cableLine = cableObj.AddComponent<LineRenderer>();
            _cableLine.startWidth = 0.09f;
            _cableLine.endWidth = 0.06f;
            _cableLine.useWorldSpace = true;
            _cableLine.loop = false;
            _cableLine.positionCount = 2;

            Material lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") 
                ?? Shader.Find("Unlit/Color") 
                ?? Shader.Find("Sprites/Default"));

            Color wireColor = new Color(1.0f, 0.92f, 0.12f, 1.0f); // Vivid bright YELLOW grapple wire
            lineMat.color = wireColor;
            _cableLine.material = lineMat;
            _cableLine.startColor = wireColor;
            _cableLine.endColor = new Color(1.0f, 0.98f, 0.42f, 0.98f);
            _cableLine.enabled = false;
        }

        private void ShowCable(Vector3 start, Vector3 end)
        {
            if (_cableLine == null) CreateCableRenderer();
            if (_cableLine != null)
            {
                _cableLine.positionCount = 2;
                _cableLine.SetPosition(0, start);
                _cableLine.SetPosition(1, end);
                _cableLine.enabled = true;
            }
        }

        private void HideCable()
        {
            if (_cableLine != null) _cableLine.enabled = false;
        }

        private void CreateAnchorVisual(Vector3 pos, Vector3 normal)
        {
            if (_hookAnchorVisual != null)
            {
                GameObject.Destroy(_hookAnchorVisual);
                _hookAnchorVisual = null;
                _hookAnchorSprite = null;
            }

            Sprite bracketSprite = HitboxSpriteLibrary.CornerLockBrackets;
            if (bracketSprite != null)
            {
                _hookAnchorSprite = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                    "GrappleHookAnchorHitbox", null, bracketSprite, HitboxSpriteLibrary.GrappleYellow, 9);
                _hookAnchorVisual = _hookAnchorSprite.gameObject;
                _hookAnchorVisual.transform.position = new Vector3(pos.x + normal.x * 0.25f, 0.12f, pos.z + normal.z * 0.25f);
                HitboxSpriteLibrary.SetWorldDiameter(_hookAnchorSprite, 1.25f);
            }
            else
            {
                _hookAnchorVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _hookAnchorVisual.name = "GrappleHookAnchor";
                _hookAnchorVisual.transform.position = pos;
                _hookAnchorVisual.transform.localScale = Vector3.one * 0.30f;
                GameObject.Destroy(_hookAnchorVisual.GetComponent<Collider>());

                MeshRenderer mr = _hookAnchorVisual.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.material = new Material(Shader.Find("Universal Render Pipeline/Unlit") 
                        ?? Shader.Find("Unlit/Color") 
                        ?? Shader.Find("Sprites/Default"));
                    mr.material.color = new Color(1f, 0.92f, 0.12f, 1f);
                }
            }
        }

        public void OnDestroy()
        {
            EndGrapplePull();
            if (_cableLine != null && _cableLine.gameObject != null)
            {
                GameObject.Destroy(_cableLine.gameObject);
                _cableLine = null;
            }
            if (_previewTargetBracket != null && _previewTargetBracket.gameObject != null)
            {
                GameObject.Destroy(_previewTargetBracket.gameObject);
                _previewTargetBracket = null;
            }
            if (_previewDirectionChevron != null && _previewDirectionChevron.gameObject != null)
            {
                GameObject.Destroy(_previewDirectionChevron.gameObject);
                _previewDirectionChevron = null;
            }
            if (_previewAimLine != null && _previewAimLine.gameObject != null)
            {
                GameObject.Destroy(_previewAimLine.gameObject);
                _previewAimLine = null;
            }
        }
    }

    //  5. Scavenger: Toxic Trail
    // =========================================================================
    public class ToxicTrailAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Toxic Trail";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Leaves toxic cloud trail that slows enemies with poison DoT";
        public bool IsActive => _isActive;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null && _player.ActiveCharacterData.shiftCooldown > 0f)
            ? _player.ActiveCharacterData.shiftCooldown
            : 4.0f;

        private PlayerController _player;
        private bool _isActive = false;
        private float _cooldownTimer = 0f;
        private float _activeTime = 0f;
        private const float MaxTrailDuration = 4.0f;
        private float _cloudSpawnTimer = 0f;
        private const float CloudInterval = 0.22f;

        public void Initialize(PlayerController player)
        {
            _player = player;
        }

        public void OnShiftPressed() { }

        public void OnShiftHeld()
        {
            if (_player == null || _player.CurrentHunger <= 0f || _cooldownTimer > 0f)
            {
                if (_isActive) OnShiftReleased();
                return;
            }

            if (!_isActive)
            {
                _isActive = true;
                _activeTime = 0f;
            }
        }

        public void OnShiftReleased()
        {
            if (_isActive)
            {
                _isActive = false;
                _cooldownTimer = CooldownDuration;
            }
        }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isActive && _player != null)
            {
                _activeTime += Time.deltaTime;
                if (_activeTime >= MaxTrailDuration)
                {
                    OnShiftReleased();
                    return;
                }

                float drainRate = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.toxicHungerDrainRate : 1.8f;
                _player.DrainHunger(Time.deltaTime * drainRate);

                _cloudSpawnTimer -= Time.deltaTime;
                if (_cloudSpawnTimer <= 0f)
                {
                    _cloudSpawnTimer = CloudInterval;
                    SpawnToxicCloudDecal(_player.transform.position);
                }
            }
        }

        private void SpawnToxicCloudDecal(Vector3 pos)
        {
            float duration = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.toxicCloudDuration : 3.5f;
            float radius = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.toxicCloudRadius : 1.6f;
            float dps = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.toxicPoisonDps : 8f;
            float slow = (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.toxicSlowPercent : 0.5f;

            GameObject cloudObj = new GameObject("ToxicCloudDecal");
            cloudObj.transform.position = pos + Vector3.up * 0.1f;
            ToxicCloudHazard hazard = cloudObj.AddComponent<ToxicCloudHazard>();
            hazard.Initialize(pos, duration, radius, dps, slow);
            PlayerController.BroadcastAbilityVisual(PlayerController.AbilityVisualToxicCloud, pos, pos, radius, duration);
        }

        public void OnDestroy() { _isActive = false; }
    }

    // =========================================================================
    //  Hazard Trigger Component for Toxic Trail
    // =========================================================================
    public class ToxicCloudHazard : MonoBehaviour
    {
        private float _lifetime;
        private float _radius;
        private float _dotDamage;
        private float _slowPercent;
        private float _timer = 0f;

        public void Initialize(Vector3 pos, float duration, float radius, float dotDamage, float slowPercent = 0.5f)
        {
            _lifetime = duration;
            _radius = radius;
            _dotDamage = dotDamage;
            _slowPercent = slowPercent;

            // Visual hitbox ring/decal (1st sprite: UI_Hitbox_Sprites_0 original sprite color, no spin, 25% alpha)
            Sprite toxicSprite = HitboxSpriteLibrary.HazardCircle;
            if (toxicSprite != null)
            {
                SpriteRenderer sr = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                    "ToxicHitboxSprite", transform, toxicSprite, HitboxSpriteLibrary.DefaultOriginalColor, 4);
                HitboxSpriteLibrary.SetWorldDiameter(sr, radius * 2f);
            }
            else
            {
                GameObject vis = GameObject.CreatePrimitive(PrimitiveType.Quad);
                vis.transform.SetParent(transform, false);
                vis.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                vis.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
                Destroy(vis.GetComponent<Collider>());

                MeshRenderer mr = vis.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default"));
                    mr.material.color = new Color(0.2f, 0.9f, 0.3f, 0.28f); // Toxic green
                }
            }
        }

        private void Update()
        {
            _timer += Time.deltaTime;
            if (_timer >= _lifetime)
            {
                Destroy(gameObject);
                return;
            }

            // Damage and slow nearby enemies
            Collider[] hits = Physics.OverlapSphere(transform.position, _radius);
            foreach (var h in hits)
            {
                if (h != null && (h.CompareTag("Enemy") || h.GetComponent<BaseEnemyAI>() != null))
                {
                    Health health = h.GetComponent<Health>();
                    if (health != null && !health.IsDead)
                    {
                        health.TakeDamage(_dotDamage * Time.deltaTime);
                    }
                }
            }
        }
    }


    // =========================================================================
    //  6. Rebel: Cyclone Swing
    // =========================================================================
    public class CycloneSwingAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Cyclone Swing";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "360 whirlwind bat swing: deflects bullets, deals AOE knockback, and 40% damage reduction";
        public bool IsActive => _isSpinning;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftCooldown : 4.5f;

        private PlayerController _player;
        private bool _isSpinning = false;
        private float _spinTimer = 0f;
        private float _cooldownTimer = 0f;
        private float _hitTimer = 0f;
        private float _swingSfxTimer = 0f;
        private int _spinPulseCount = 0;
        private LineRenderer _whirlwindRing;
        private SpriteRenderer _whirlwindHitboxSprite;
        private float _visualRotationAngle = 0f;

        public void Initialize(PlayerController player)
        {
            _player = player;
        }

        public void OnShiftPressed()
        {
            if (_player == null || _cooldownTimer > 0f || _isSpinning) return;
            if (_player.CurrentHunger <= 0f) return;

            float hungerCost = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneHungerCost : 4.0f;
            _player.DrainHunger(hungerCost);

            _isSpinning = true;
            _spinTimer = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneDuration : 1.2f;
            _cooldownTimer = CooldownDuration;
            _hitTimer = 0f;
            _swingSfxTimer = 0f;
            _spinPulseCount = 0;

            CreateWhirlwindVisual();
            PlaySpinAnimation();
        }

        public void OnShiftHeld() { }
        public void OnShiftReleased() { }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isSpinning && _player != null)
            {
                _spinTimer -= Time.deltaTime;
                _hitTimer -= Time.deltaTime;
                _swingSfxTimer -= Time.deltaTime;

                float radius = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneRadius : 2.4f;
                float dpsHit = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneDamagePerHit : 22f;
                float knockback = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneKnockback : 12f;
                float interval = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.cycloneHitInterval : 0.25f;

                _visualRotationAngle += Time.deltaTime * 720f;
                UpdateWhirlwindVisual(radius);

                if (_swingSfxTimer <= 0f)
                {
                    _swingSfxTimer = 0.16f;
                    GameAudioManager.Instance?.PlayCycloneSpinPulse(_player.transform.position, !_player.IsRemotePlayer, _spinPulseCount);
                    _spinPulseCount++;
                }

                if (_hitTimer <= 0f)
                {
                    _hitTimer = interval;
                    PerformCyclonePulse(radius, dpsHit, knockback);
                }

                DeflectEnemyProjectiles(radius);

                if (_spinTimer <= 0f)
                {
                    EndCyclone();
                }
            }
        }

        private void PerformCyclonePulse(float radius, float damage, float knockback)
        {
            if (_player == null) return;
            Vector3 center = _player.transform.position;

            StylizedMeleeSlashVfx.SpawnWhirlwindPulse(_player.transform, radius, _visualRotationAngle, Mathf.Max(0.22f, _hitTimer * 1.15f));

            Collider[] hits = Physics.OverlapSphere(center, radius);
            foreach (var h in hits)
            {
                if (h != null && (h.CompareTag("Enemy") || h.GetComponent<BaseEnemyAI>() != null))
                {
                    Health enemyHealth = h.GetComponent<Health>();
                    if (enemyHealth != null && !enemyHealth.IsDead)
                    {
                        DamageResult dmgRes = DamageCalculator.CalculateMeleeDamage(damage, _player.gameObject, "Baseball Bat");
                        enemyHealth.TakeDamage(dmgRes.FinalDamage, h.transform.position, dmgRes.IsCritical);

                        if (enemyHealth.IsDead && _player.ActiveCharacterData != null && _player.ActiveCharacterData.rebelMeleeKillHungerRestore > 0f)
                        {
                            _player.RestoreHunger(_player.ActiveCharacterData.rebelMeleeKillHungerRestore);
                        }
                    }

                    BaseEnemyAI ai = h.GetComponent<BaseEnemyAI>();
                    if (ai != null)
                    {
                        Vector3 pushDir = (h.transform.position - center);
                        pushDir.y = 0f;
                        if (pushDir.sqrMagnitude < 0.01f) pushDir = _player.transform.forward;
                        ai.ApplyMeleeKnockback(pushDir.normalized, knockback, 0.4f);
                    }
                }
            }
        }

        private void DeflectEnemyProjectiles(float radius)
        {
            if (_player == null || _player.IsRemotePlayer) return;
            Vector3 center = _player.transform.position;

            Collider[] hits = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Collide);
            foreach (var h in hits)
            {
                if (h == null) continue;
                Projectile proj = h.GetComponent<Projectile>() ?? h.GetComponentInParent<Projectile>();
                if (proj != null && proj.gameObject.activeInHierarchy && proj.IsEnemyShot)
                {
                    Vector3 projPos = proj.transform.position;
                    Vector3 incomingDir = proj.transform.forward;
                    incomingDir.y = 0f;
                    if (incomingDir.sqrMagnitude > 0.0001f) incomingDir.Normalize();
                    else incomingDir = Vector3.forward;

                    Vector3 away = projPos - center;
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.01f) away = -incomingDir;
                    away.Normalize();

                    proj.Deflect(away, _player.gameObject);
                    GameAudioManager.Instance?.PlayBulletDeflect(projPos, !_player.IsRemotePlayer);
                    TheLastEmpire.Network.NetworkPlayerBridge.BroadcastLocalProjectileDeflect(projPos, incomingDir, away);
                }
            }
        }

        private void PlaySpinAnimation()
        {
            // Driven cleanly by Chibi_Player_Controller's dedicated 360° Shift_CycloneSwing state via IsShiftActive + ShiftType=5
            if (_player != null)
            {
                _player.ShowMeleeWeaponVisual();
            }
        }

        private void CreateWhirlwindVisual()
        {
            if (_player == null) return;

            Sprite burstSprite = HitboxSpriteLibrary.HazardCircle;
            if (burstSprite != null)
            {
                if (_whirlwindHitboxSprite == null)
                {
                    _whirlwindHitboxSprite = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                        "CycloneWhirlwindHitbox", _player.transform, burstSprite, HitboxSpriteLibrary.DefaultOriginalColor, 6);
                    _whirlwindHitboxSprite.transform.localPosition = Vector3.up * 0.08f;
                }
                _whirlwindHitboxSprite.color = HitboxSpriteLibrary.DefaultOriginalColor;
                _whirlwindHitboxSprite.gameObject.SetActive(true);
                if (_whirlwindRing != null) _whirlwindRing.enabled = false;
                return;
            }

            if (_whirlwindRing == null)
            {
                GameObject ringObj = new GameObject("CycloneWhirlwindRing");
                ringObj.transform.SetParent(_player.transform, false);
                ringObj.transform.localPosition = Vector3.up * 0.35f;

                _whirlwindRing = ringObj.AddComponent<LineRenderer>();
                _whirlwindRing.useWorldSpace = false;
                _whirlwindRing.loop = true;
                _whirlwindRing.startWidth = 0.12f;
                _whirlwindRing.endWidth = 0.12f;

                Material lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") 
                    ?? Shader.Find("Unlit/Color") 
                    ?? Shader.Find("Sprites/Default"));
                Color ringColor = new Color(0.98f, 0.20f, 0.40f, 0.90f);
                lineMat.color = ringColor;
                _whirlwindRing.material = lineMat;
                _whirlwindRing.startColor = ringColor;
                _whirlwindRing.endColor = new Color(1.0f, 0.70f, 0.10f, 0.80f);
            }

            if (_whirlwindRing != null)
            {
                _whirlwindRing.enabled = true;
            }
        }

        private void UpdateWhirlwindVisual(float radius)
        {
            if (_whirlwindHitboxSprite != null && _whirlwindHitboxSprite.gameObject.activeSelf)
            {
                _whirlwindHitboxSprite.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                _whirlwindHitboxSprite.color = HitboxSpriteLibrary.DefaultOriginalColor;
                HitboxSpriteLibrary.SetWorldDiameter(_whirlwindHitboxSprite, radius * 2f);
                return;
            }

            if (_whirlwindRing == null) return;
            const int segments = 24;
            _whirlwindRing.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f + (_visualRotationAngle * Mathf.Deg2Rad);
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                _whirlwindRing.SetPosition(i, new Vector3(x, 0f, z));
            }
        }

        private void EndCyclone()
        {
            _isSpinning = false;
            if (_whirlwindHitboxSprite != null)
            {
                _whirlwindHitboxSprite.gameObject.SetActive(false);
            }
            if (_whirlwindRing != null)
            {
                _whirlwindRing.enabled = false;
            }
        }

        public void OnDestroy()
        {
            EndCyclone();
            if (_whirlwindHitboxSprite != null && _whirlwindHitboxSprite.gameObject != null)
            {
                GameObject.Destroy(_whirlwindHitboxSprite.gameObject);
                _whirlwindHitboxSprite = null;
            }
            if (_whirlwindRing != null && _whirlwindRing.gameObject != null)
            {
                GameObject.Destroy(_whirlwindRing.gameObject);
                _whirlwindRing = null;
            }
        }
    }

    // =========================================================================
    //  7. Demolitionist: Satchel Vault
    // =========================================================================
    public class SatchelVaultAbility : IShiftAbility
    {
        public string AbilityName => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityName : "Satchel Vault";
        public string Description => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftAbilityDescription : "Plants C4 satchel mine and rolls forward 4.5m with evasion I-frames";
        public bool IsActive => _isVaulting;
        public float CooldownRemaining => _cooldownTimer;
        public float CooldownDuration => (_player != null && _player.ActiveCharacterData != null) ? _player.ActiveCharacterData.shiftCooldown : 5.0f;
        public bool IsVaulting => _isVaulting;

        private PlayerController _player;
        private bool _isVaulting = false;
        private float _vaultTimer = 0f;
        private float _cooldownTimer = 0f;
        private Vector3 _vaultDirection;

        public void Initialize(PlayerController player)
        {
            _player = player;
        }

        public void OnShiftPressed()
        {
            if (_player == null || _cooldownTimer > 0f || _isVaulting) return;
            if (_player.CurrentHunger <= 0f) return;

            float hungerCost = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelHungerCost : 5.0f;
            _player.DrainHunger(hungerCost);

            SpawnSatchelMine(_player.transform.position);

            float distance = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.vaultDistance : 4.5f;
            float speed = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.vaultSpeed : 16f;
            float duration = distance / Mathf.Max(1f, speed);

            // กลิ้งไปข้างหน้า (ถ้ากำลังกดเดิน WASD ให้กลิ้งไปทิศที่เดิน ถ้าไม่ได้กดเดินให้กลิ้งไปด้านหน้าตามทิศเล็ง)
            if (_player.MoveInput.sqrMagnitude > 0.01f)
            {
                _vaultDirection = new Vector3(_player.MoveInput.x, 0f, _player.MoveInput.y).normalized;
            }
            else
            {
                _vaultDirection = _player.AimDirection;
                _vaultDirection.y = 0f;
                if (_vaultDirection.sqrMagnitude < 0.01f) _vaultDirection = _player.transform.forward;
                _vaultDirection.y = 0f;
                _vaultDirection.Normalize();
            }

            if (_vaultDirection.sqrMagnitude > 0.01f)
            {
                _player.transform.forward = _vaultDirection;
            }

            _isVaulting = true;
            _vaultTimer = duration;
            _cooldownTimer = CooldownDuration;

            Health h = _player.GetComponent<Health>();
            if (h != null)
            {
                h.TriggerInvulnerability(duration + 0.1f);
            }

            Animator anim = _player.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.Play("DashRoll", 0, 0f);
            }
        }

        public void OnShiftHeld() { }
        public void OnShiftReleased() { }

        public void UpdateAbility()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
                if (_cooldownTimer < 0f) _cooldownTimer = 0f;
            }

            if (_isVaulting && _player != null)
            {
                _vaultTimer -= Time.deltaTime;
                float speed = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.vaultSpeed : 16f;

                Rigidbody rb = _player.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.linearVelocity = new Vector3(_vaultDirection.x * speed, rb.linearVelocity.y, _vaultDirection.z * speed);
                }

                if (_vaultTimer <= 0f)
                {
                    _isVaulting = false;
                    if (rb != null)
                    {
                        rb.linearVelocity = Vector3.zero;
                    }
                }
            }
        }

        private void SpawnSatchelMine(Vector3 pos)
        {
            float damage = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelDamage : 65f;
            float blastRadius = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelBlastRadius : 2.25f;
            float stunDuration = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelStunDuration : 1.2f;
            float armDelay = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelArmDelay : 0.3f;
            float autoDetonate = (_player.ActiveCharacterData != null) ? _player.ActiveCharacterData.satchelAutoDetonateTime : 2.5f;

            if (_player.ActiveCharacterData != null && _player.ActiveCharacterData.explosiveRadiusBonus > 0f)
            {
                blastRadius *= (1f + _player.ActiveCharacterData.explosiveRadiusBonus);
            }

            GameObject mineObj = new GameObject("C4_SatchelMine");
            mineObj.transform.position = pos + Vector3.up * 0.1f;
            SatchelMineHazard hazard = mineObj.AddComponent<SatchelMineHazard>();
            hazard.Initialize(_player.gameObject, damage, blastRadius, stunDuration, armDelay, autoDetonate);
            PlayerController.BroadcastAbilityVisual(PlayerController.AbilityVisualSatchelMine, pos, pos, blastRadius, autoDetonate);
        }

        public void OnDestroy()
        {
            _isVaulting = false;
        }
    }

    // =========================================================================
    //  Satchel Mine Hazard Component
    // =========================================================================
    public class SatchelMineHazard : MonoBehaviour
    {
        private GameObject _owner;
        private float _damage;
        private float _blastRadius;
        private float _stunDuration;
        private float _armDelay;
        private float _autoDetonateTime;
        private float _timer = 0f;
        private bool _isArmed = false;
        private bool _hasDetonated = false;

        private GameObject _mineVisual;
        private Light _beepingLed;
        private SpriteRenderer _blastHitboxSprite;

        public void Initialize(GameObject owner, float damage, float blastRadius, float stunDuration, float armDelay, float autoDetonateTime)
        {
            _owner = owner;
            _damage = damage;
            _blastRadius = blastRadius;
            _stunDuration = stunDuration;
            _armDelay = armDelay;
            _autoDetonateTime = autoDetonateTime;

            CreateMineVisual();
        }

        private void CreateMineVisual()
        {
            _mineVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _mineVisual.transform.SetParent(transform, false);
            _mineVisual.transform.localScale = new Vector3(0.45f, 0.18f, 0.30f);
            Destroy(_mineVisual.GetComponent<Collider>());

            MeshRenderer mr = _mineVisual.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.material = new Material(Shader.Find("Universal Render Pipeline/Lit") 
                    ?? Shader.Find("Standard") 
                    ?? Shader.Find("Universal Render Pipeline/Unlit"));
                mr.material.color = new Color(0.18f, 0.20f, 0.18f);
            }

            GameObject ledObj = new GameObject("BeepingLed");
            ledObj.transform.SetParent(transform, false);
            ledObj.transform.localPosition = Vector3.up * 0.15f;
            _beepingLed = ledObj.AddComponent<Light>();
            _beepingLed.type = LightType.Point;
            _beepingLed.range = 1.5f;
            _beepingLed.color = Color.red;
            _beepingLed.intensity = 2f;

            // Ground blast hitbox ring using 1st sprite: UI_Hitbox_Sprites_0 (original color, no spin, 25% alpha)
            Sprite blastSp = HitboxSpriteLibrary.HazardCircle;
            if (blastSp != null)
            {
                _blastHitboxSprite = HitboxSpriteLibrary.CreateGroundSpriteIndicator(
                    "SatchelBlastHitbox", transform, blastSp, HitboxSpriteLibrary.DefaultOriginalColor, 5);
                _blastHitboxSprite.transform.localPosition = new Vector3(0f, -0.04f, 0f);
                HitboxSpriteLibrary.SetWorldDiameter(_blastHitboxSprite, _blastRadius * 2f);
            }
        }

        private void Update()
        {
            if (_hasDetonated) return;

            _timer += Time.deltaTime;

            if (_beepingLed != null)
            {
                float freq = _isArmed ? 12f : 4f;
                _beepingLed.intensity = (Mathf.Sin(_timer * freq) > 0f) ? 2.5f : 0.2f;
            }
            if (_blastHitboxSprite != null)
            {
                _blastHitboxSprite.color = HitboxSpriteLibrary.DefaultOriginalColor;
                _blastHitboxSprite.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            }

            if (!_isArmed)
            {
                if (_timer >= _armDelay)
                {
                    _isArmed = true;
                }
                return;
            }

            Collider[] hits = Physics.OverlapSphere(transform.position, 1.5f);
            foreach (var h in hits)
            {
                if (h != null && (h.CompareTag("Enemy") || h.GetComponent<BaseEnemyAI>() != null))
                {
                    Detonate();
                    return;
                }
            }

            if (_timer >= _autoDetonateTime)
            {
                Detonate();
            }
        }

        public void Detonate()
        {
            if (_hasDetonated) return;
            _hasDetonated = true;

            Vector3 explosionPos = transform.position;

            // 2D Stylized Black-Ink Explosion (zero ParticleSystem, zero GC)
            StylizedGunVfx.SpawnExplosion(explosionPos, _blastRadius, ExplosionVfxStyle.Fire);

            Collider[] targets = Physics.OverlapSphere(explosionPos, _blastRadius);
            foreach (var col in targets)
            {
                if (col == null || col.gameObject == gameObject) continue;

                // ไม่ให้ระเบิด C4 ของตัวเองสร้างดาเมจใส่เจ้าของหรือเพื่อนร่วมทีม (PlayerController)
                if (col.gameObject == _owner ||
                    col.CompareTag("Player") ||
                    col.GetComponent<PlayerController>() != null ||
                    col.GetComponentInParent<PlayerController>() != null)
                {
                    continue;
                }

                Health health = col.GetComponent<Health>();
                if (health != null && !health.IsDead)
                {
                    float dist = Vector3.Distance(explosionPos, col.transform.position);
                    DamageResult dmgResult = DamageCalculator.CalculateExplosionDamage(_damage, dist, _blastRadius, _owner);
                    health.TakeDamage(dmgResult.FinalDamage, col.transform.position, dmgResult.IsCritical, true);
                }

                BaseEnemyAI enemyAI = col.GetComponent<BaseEnemyAI>();
                if (enemyAI != null)
                {
                    Vector3 pushDir = (col.transform.position - explosionPos);
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.forward;
                    enemyAI.ApplyMeleeKnockback(pushDir.normalized, 14f, _stunDuration);
                }
            }

            Destroy(gameObject);
        }
    }

}
