using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using Eco.Audio;
using Eco.Combat;

namespace Eco.Player
{
    /// <summary>
    /// Handles first-person melee attacks (Left Mouse), Impact strike (F key) that breaks
    /// light robot defenses and fragile grates, shield blocking (Q key), and Cinemachine camera shake.
    /// </summary>
    [RequireComponent(typeof(Health))]
    [RequireComponent(typeof(CinemachineImpulseSource))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform attackOrigin;
        [SerializeField] private Transform rightArmPivot;
        [SerializeField] private Transform weaponVisual;
        [SerializeField] private Transform shieldVisual;

        [Header("Equipment State")]
        [SerializeField] private bool startWithWeapon = false;
        [SerializeField] private bool startWithShield = false;

        public bool HasWeapon { get; private set; }
        public bool HasShield { get; private set; }

        [Header("Melee Settings")]
        [SerializeField] private float meleeDamage = 20f;
        [SerializeField] private float meleeRange = 2.5f;
        [SerializeField] private float meleeRadius = 0.4f;
        [SerializeField] private float attackCooldown = 0.45f;

        [Header("Impact Settings")]
        [SerializeField] private Key impactKey = Key.F;
        [SerializeField] private float impactDamage = 30f;
        [SerializeField] private float impactRange = 2.8f;
        [SerializeField] private float impactRadius = 0.55f;
        [SerializeField] private float impactCooldown = 1.1f;

        [Header("Camera Disorientation Shake")]
        [SerializeField] private Vector3 blockedShakeVelocity = new Vector3(0.08f, 0.06f, 0.04f);
        [SerializeField] private Vector3 damagedShakeVelocity = new Vector3(0.14f, 0.11f, 0.06f);
        [SerializeField] private Vector3 impactShakeVelocity = new Vector3(0.05f, 0.04f, 0.08f);

        private Health playerHealth;
        private CinemachineImpulseSource impulseSource;
        private float lastAttackTime = -999f;
        private float lastImpactTime = -999f;
        private float swingElapsed = -1f;
        private float swingDuration = 0.36f;
        private bool isImpactSwing;

        private Vector3 armRestLocalPos;
        private Quaternion armRestLocalRot;
        private Quaternion weaponRestLocalRot;
        private Vector3 shieldRestLocalPos;

        private void Awake()
        {
            playerHealth = GetComponent<Health>();
            impulseSource = GetComponent<CinemachineImpulseSource>();

            Transform activePivot = rightArmPivot != null ? rightArmPivot : weaponVisual;
            if (activePivot != null)
            {
                armRestLocalPos = activePivot.localPosition;
                armRestLocalRot = activePivot.localRotation;
            }

            if (weaponVisual != null)
            {
                weaponRestLocalRot = weaponVisual.localRotation;
            }

            if (shieldVisual != null)
            {
                shieldRestLocalPos = shieldVisual.localPosition;
            }

            HasWeapon = startWithWeapon;
            HasShield = startWithShield;
            SyncEquipmentVisuals();
        }

        public void EquipWeapon()
        {
            HasWeapon = true;
            SyncEquipmentVisuals();
        }

        public void EquipShield()
        {
            HasShield = true;
            SyncEquipmentVisuals();
        }

        private void SyncEquipmentVisuals()
        {
            if (weaponVisual != null) weaponVisual.gameObject.SetActive(HasWeapon);
            if (shieldVisual != null) shieldVisual.gameObject.SetActive(HasShield);
            if (!HasShield && playerHealth != null) playerHealth.IsBlocking = false;
        }

        private void OnEnable()
        {
            playerHealth.OnBlockedHit += HandleBlockedHit;
            playerHealth.OnDamaged += HandleDamaged;
        }

        private void OnDisable()
        {
            playerHealth.OnBlockedHit -= HandleBlockedHit;
            playerHealth.OnDamaged -= HandleDamaged;
        }

        private void Update()
        {
            HandleShieldInput();
            HandleMeleeInput();
            HandleImpactInput();
            UpdateVisualFeedback();
        }

        private void HandleShieldInput()
        {
            if (!HasShield)
            {
                playerHealth.IsBlocking = false;
                return;
            }
            if (Keyboard.current == null) return;

            bool isBlocking = Cursor.lockState == CursorLockMode.Locked && Keyboard.current.qKey.isPressed;
            playerHealth.IsBlocking = isBlocking;
        }

        private void HandleMeleeInput()
        {
            if (!HasWeapon) return;
            if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked) return;
            if (playerHealth.IsBlocking) return;

            if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= lastAttackTime + attackCooldown)
            {
                PerformMeleeAttack();
            }
        }

        private void HandleImpactInput()
        {
            if (Keyboard.current == null || Cursor.lockState != CursorLockMode.Locked) return;
            if (playerHealth.IsBlocking) return;

            if (Keyboard.current[impactKey].wasPressedThisFrame && Time.time >= lastImpactTime + impactCooldown)
            {
                PerformImpactStrike();
            }
        }

        private void PerformMeleeAttack()
        {
            lastAttackTime = Time.time;
            swingElapsed = 0f;
            swingDuration = 0.36f;
            isImpactSwing = false;

            EcoAudioManager.Instance?.Play2D(EcoSoundId.MeleeSwing);

            if (TryFindClosestHit(meleeRadius, meleeRange, out RaycastHit bestHit))
            {
                IDamageable damageable = bestHit.collider.GetComponentInParent<IDamageable>();
                if (damageable != null)
                {
                    damageable.TakeDamage(meleeDamage);
                    EcoAudioManager.Instance?.Play3D(EcoSoundId.MeleeHitMetal, bestHit.point);
                    Debug.Log($"[PlayerCombat] Melee hit dealt {meleeDamage} damage.");
                }
            }
        }

        private void PerformImpactStrike()
        {
            lastImpactTime = Time.time;
            swingElapsed = 0f;
            swingDuration = 0.44f;
            isImpactSwing = true;

            EcoAudioManager.Instance?.Play2D(EcoSoundId.ImpactStrike);

            if (!TryFindClosestHit(impactRadius, impactRange, out RaycastHit bestHit)) return;

            IImpactTarget impactTarget = bestHit.collider.GetComponentInParent<IImpactTarget>();
            if (impactTarget != null)
            {
                impactTarget.ReceiveImpact(impactDamage, bestHit.point, attackOrigin.forward);
            }

            IDamageable damageable = bestHit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(impactDamage);
            }

            TriggerDisorientationShake(impactShakeVelocity);
            Debug.Log($"[PlayerCombat] Impact strike hit '{bestHit.collider.name}'.");
        }

        private bool TryFindClosestHit(float radius, float range, out RaycastHit closestHit)
        {
            closestHit = default;
            if (attackOrigin == null) return false;

            RaycastHit[] hits = Physics.SphereCastAll(
                attackOrigin.position,
                radius,
                attackOrigin.forward,
                range,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            float closestDistance = float.MaxValue;
            bool found = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform == transform)
                {
                    continue;
                }

                if (hit.collider.GetComponentInParent<IDamageable>() == null
                    && hit.collider.GetComponentInParent<IImpactTarget>() == null)
                {
                    continue;
                }

                if (hit.distance < closestDistance)
                {
                    closestDistance = hit.distance;
                    closestHit = hit;
                    found = true;
                }
            }

            // Fallback for point-blank enemies (e.g. when pinned by a Striker) whose collider overlaps attackOrigin
            if (!found)
            {
                Vector3 closeCenter = attackOrigin.position + attackOrigin.forward * (radius + 0.35f);
                Collider[] overlaps = Physics.OverlapSphere(closeCenter, radius + 0.45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                foreach (Collider col in overlaps)
                {
                    if (col.transform.IsChildOf(transform) || col.transform == transform) continue;
                    if (col.GetComponentInParent<IDamageable>() == null && col.GetComponentInParent<IImpactTarget>() == null) continue;

                    Vector3 hitPoint = col.ClosestPoint(attackOrigin.position);
                    float d = Vector3.Distance(attackOrigin.position, hitPoint);
                    if (d < closestDistance)
                    {
                        closestDistance = d;
                        // Synthesize hit via direct raycast toward the closest point
                        Vector3 dir = (hitPoint - attackOrigin.position);
                        if (dir.sqrMagnitude > 0.0001f &&
                            col.Raycast(new Ray(attackOrigin.position, dir.normalized), out RaycastHit directHit, range + 1f))
                        {
                            closestHit = directHit;
                            found = true;
                        }
                    }
                }
            }

            return found;
        }

        private void HandleBlockedHit()
        {
            TriggerDisorientationShake(blockedShakeVelocity);
            EcoAudioManager.Instance?.Play2D(EcoSoundId.ShieldRaiseBlock);
            Debug.Log("[PlayerCombat] Attack blocked by shield (0 damage taken).");
        }

        private void HandleDamaged(float amount)
        {
            TriggerDisorientationShake(damagedShakeVelocity);
            EcoAudioManager.Instance?.Play2D(EcoSoundId.PlayerDamageHit);
            Debug.Log($"[PlayerCombat] Player took {amount} damage. HP: {playerHealth.CurrentHealth}/{playerHealth.MaxHealth}");
        }

        private void TriggerDisorientationShake(Vector3 baseVelocity)
        {
            if (impulseSource == null) return;

            Vector3 randomized = new Vector3(
                baseVelocity.x * (Random.value > 0.5f ? 1f : -1f),
                baseVelocity.y * (Random.value > 0.5f ? 1f : -1f),
                baseVelocity.z);

            impulseSource.GenerateImpulseWithVelocity(randomized);
        }

        private void UpdateVisualFeedback()
        {
            Transform activePivot = rightArmPivot != null ? rightArmPivot : weaponVisual;
            if (activePivot != null)
            {
                if (swingElapsed >= 0f)
                {
                    swingElapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(swingElapsed / swingDuration);
                    Vector3 posOffset;
                    Vector3 rotOffset;
                    Vector3 weaponFlickRot;

                    // Rotate around a virtual shoulder/elbow anchor behind & below the bottom-right
                    // camera edge so the cut-off back end of the arm stays pinned off-screen while
                    // the hand and pipe sweep naturally across the view.
                    Vector3 shoulderAnchor = armRestLocalPos + new Vector3(0.04f, -0.20f, -0.36f);

                    Vector3 windupPos = new Vector3(0.02f, 0.01f, -0.03f);
                    Vector3 windupRot = new Vector3(-16f, 10f, -8f);
                    Vector3 windupWeaponRot = new Vector3(-14f, 0f, -6f);

                    Vector3 strikePos = isImpactSwing
                        ? new Vector3(0.0f, -0.02f, 0.03f)
                        : new Vector3(0.0f, -0.01f, 0.02f);
                    Vector3 strikeRot = isImpactSwing
                        ? new Vector3(28f, -24f, 12f)
                        : new Vector3(24f, -26f, 10f);
                    Vector3 strikeWeaponRot = isImpactSwing
                        ? new Vector3(30f, -14f, 12f)
                        : new Vector3(26f, -16f, 10f);

                    if (u < 0.22f)
                    {
                        // Phase 1: Wind-up back and up
                        float p = Mathf.SmoothStep(0f, 1f, u / 0.22f);
                        posOffset = windupPos * p;
                        rotOffset = windupRot * p;
                        weaponFlickRot = windupWeaponRot * p;
                    }
                    else if (u < 0.56f)
                    {
                        // Phase 2: Fast diagonal slash / impact thrust across view
                        float p = Mathf.SmoothStep(0f, 1f, (u - 0.22f) / 0.34f);
                        posOffset = Vector3.Lerp(windupPos, strikePos, p);
                        rotOffset = Vector3.Lerp(windupRot, strikeRot, p);
                        weaponFlickRot = Vector3.Lerp(windupWeaponRot, strikeWeaponRot, p);
                    }
                    else
                    {
                        // Phase 3: Smooth follow-through back to rest
                        float p = Mathf.SmoothStep(0f, 1f, (u - 0.56f) / 0.44f);
                        posOffset = Vector3.Lerp(strikePos, Vector3.zero, p);
                        rotOffset = Vector3.Lerp(strikeRot, Vector3.zero, p);
                        weaponFlickRot = Vector3.Lerp(strikeWeaponRot, Vector3.zero, p);
                    }

                    Quaternion swingDelta = Quaternion.Euler(rotOffset);
                    Vector3 armFromShoulder = armRestLocalPos - shoulderAnchor;
                    activePivot.localPosition = shoulderAnchor + (swingDelta * armFromShoulder) + posOffset;
                    activePivot.localRotation = swingDelta * armRestLocalRot;

                    if (weaponVisual != null && weaponVisual != activePivot)
                    {
                        weaponVisual.localRotation = weaponRestLocalRot * Quaternion.Euler(weaponFlickRot);
                    }

                    if (u >= 1f)
                    {
                        swingElapsed = -1f;
                    }
                }
                else
                {
                    // Subtle breathing sway when idle
                    float swayY = Mathf.Sin(Time.time * 2.2f) * 0.005f;
                    Vector3 targetPos = armRestLocalPos + new Vector3(0f, swayY, 0f);
                    activePivot.localPosition = Vector3.Lerp(activePivot.localPosition, targetPos, Time.deltaTime * 12f);
                    activePivot.localRotation = Quaternion.Slerp(activePivot.localRotation, armRestLocalRot, Time.deltaTime * 12f);

                    if (weaponVisual != null && weaponVisual != activePivot)
                    {
                        weaponVisual.localRotation = Quaternion.Slerp(weaponVisual.localRotation, weaponRestLocalRot, Time.deltaTime * 12f);
                    }
                }
            }

            if (shieldVisual != null)
            {
                Vector3 targetPos = playerHealth.IsBlocking
                    ? new Vector3(-0.10f, -0.04f, 0.50f)
                    : shieldRestLocalPos;
                shieldVisual.localPosition = Vector3.Lerp(shieldVisual.localPosition, targetPos, Time.deltaTime * 14f);
            }
        }
    }
}
