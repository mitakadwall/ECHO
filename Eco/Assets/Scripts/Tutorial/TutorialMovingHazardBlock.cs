using UnityEngine;
using Eco.Audio;
using Eco.Combat;
using Eco.Player;

namespace Eco.Tutorial
{
    /// <summary>
    /// Moves a tutorial M3 hazard block either:
    /// - Laterally along Z clamped to its assigned metal rail ('metal M3', 'metal M3.001', 'metal M3.002'), or
    /// - Forward/backward along X clamped to its floor rail ('bloco grande M3').
    /// Touching the block deals non-lethal damage and teleports the player back in front of 'saida M2__exp'.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class TutorialMovingHazardBlock : MonoBehaviour
    {
        public enum MovementMode
        {
            LateralZFromMetalRail = 0,
            ForwardBackXOnRail = 1
        }

        [Header("Movement Mode & References")]
        [SerializeField] private MovementMode movementMode = MovementMode.LateralZFromMetalRail;
        [SerializeField] private Renderer metalRailRenderer;
        [SerializeField] private Transform respawnReference;

        [Header("Forward/Back X Rail Limits (ForwardBackXOnRail mode)")]
        [SerializeField] private float railMinX = -73.25f;
        [SerializeField] private float railMaxX = -65.75f;
        [SerializeField] private float railEndMargin = 0.05f;

        [Header("Movement Timing")]
        [SerializeField] private float travelSpeed = 3.4f;
        [SerializeField] private float endpointPause = 0.25f;
        [SerializeField, Range(0f, 1f)] private float initialPhase = 0f;
        [SerializeField] private float metalOverlapMargin = 0.35f;
        [SerializeField] private float wallClearance = 0.12f;

        [Header("Non-Lethal Hazard & Respawn")]
        [SerializeField] private float damageAmount = 15f;
        [SerializeField] private float minTutorialHealth = 10f;
        [SerializeField] private float contactMargin = 0.16f;
        [SerializeField] private float hitCooldown = 0.6f;
        [SerializeField] private float respawnForwardOffset = 1.6f;
        [SerializeField] private float respawnHeightY = 1.05f;
        [SerializeField] private float respawnYaw = 270f;

        private static float lastGlobalHitTime = -999f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            lastGlobalHitTime = -999f;
        }

        private Renderer blockRenderer;
        private PlayerController playerController;
        private CharacterController playerCharacterController;
        private Health playerHealth;
        private PlayerDash playerDash;

        private float minCenterAxis;
        private float maxCenterAxis;
        private float pivotToBoundsCenterAxis;
        private float cycleTimer;
        private float oneWayDuration;
        private float fullCycleDuration;
        private bool hasValidRail;

        public MovementMode Mode => movementMode;
        public float MinCenterAxis => minCenterAxis;
        public float MaxCenterAxis => maxCenterAxis;
        public float MinCenterZ => minCenterAxis;
        public float MaxCenterZ => maxCenterAxis;
        public Renderer MetalRailRenderer => metalRailRenderer;
        public Transform RespawnReference => respawnReference;

        public void Configure(
            Renderer metalRail,
            Transform respawnRef,
            float speed,
            float phase,
            float pause = 0.25f)
        {
            movementMode = MovementMode.LateralZFromMetalRail;
            metalRailRenderer = metalRail;
            respawnReference = respawnRef;
            travelSpeed = speed;
            initialPhase = Mathf.Repeat(phase, 1f);
            endpointPause = Mathf.Max(0f, pause);
        }

        public void ConfigureForwardBackX(
            float minX,
            float maxX,
            Transform respawnRef,
            float speed,
            float phase,
            float pause = 0.3f,
            float endMargin = 0.05f)
        {
            movementMode = MovementMode.ForwardBackXOnRail;
            metalRailRenderer = null;
            railMinX = Mathf.Min(minX, maxX);
            railMaxX = Mathf.Max(minX, maxX);
            railEndMargin = Mathf.Max(0f, endMargin);
            respawnReference = respawnRef;
            travelSpeed = speed;
            initialPhase = Mathf.Repeat(phase, 1f);
            endpointPause = Mathf.Max(0f, pause);
        }

        private void Awake()
        {
            if (Time.time < lastGlobalHitTime)
            {
                lastGlobalHitTime = -999f;
            }

            blockRenderer = GetComponent<Renderer>();
            ComputeRailLimits();
        }

        private void Start()
        {
            CachePlayerReferences();
            if (hasValidRail)
            {
                ApplyPositionForCycleTime(cycleTimer);
                EcoAudioManager.Instance?.StartLoop(this, EcoSoundId.TutorialHazardRail, transform, 0.65f);
            }
        }

        private void OnDisable()
        {
            EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.TutorialHazardRail);
        }

        private void Update()
        {
            if (hasValidRail && fullCycleDuration > 0.001f)
            {
                cycleTimer = Mathf.Repeat(cycleTimer + Time.deltaTime, fullCycleDuration);
                ApplyPositionForCycleTime(cycleTimer);
            }

            CheckPlayerContact();
        }

        private void ComputeRailLimits()
        {
            if (blockRenderer == null)
            {
                blockRenderer = GetComponent<Renderer>();
            }

            if (blockRenderer == null)
            {
                hasValidRail = false;
                return;
            }

            Bounds blockBounds = blockRenderer.bounds;

            if (movementMode == MovementMode.LateralZFromMetalRail)
            {
                if (metalRailRenderer == null)
                {
                    hasValidRail = false;
                    return;
                }

                Bounds metalBounds = metalRailRenderer.bounds;
                float blockHalfZ = blockBounds.extents.z;
                pivotToBoundsCenterAxis = blockBounds.center.z - transform.position.z;

                if (metalBounds.center.z < 0f)
                {
                    // Metal rail extends from the -Z wall toward corridor center (+Z)
                    minCenterAxis = metalBounds.min.z + wallClearance + blockHalfZ;
                    maxCenterAxis = metalBounds.max.z - metalOverlapMargin + blockHalfZ;
                }
                else
                {
                    // Metal rail extends from the +Z wall toward corridor center (-Z)
                    minCenterAxis = metalBounds.min.z + metalOverlapMargin - blockHalfZ;
                    maxCenterAxis = metalBounds.max.z - wallClearance - blockHalfZ;
                }
            }
            else
            {
                // ForwardBackXOnRail: keep the entire block footprint strictly inside [railMinX, railMaxX]
                float blockHalfX = blockBounds.extents.x;
                pivotToBoundsCenterAxis = blockBounds.center.x - transform.position.x;
                minCenterAxis = railMinX + railEndMargin + blockHalfX;
                maxCenterAxis = railMaxX - railEndMargin - blockHalfX;
            }

            if (minCenterAxis > maxCenterAxis)
            {
                float mid = 0.5f * (minCenterAxis + maxCenterAxis);
                minCenterAxis = mid;
                maxCenterAxis = mid;
            }

            float distance = Mathf.Max(0.01f, maxCenterAxis - minCenterAxis);
            oneWayDuration = distance / Mathf.Max(0.25f, travelSpeed);
            fullCycleDuration = 2f * (oneWayDuration + endpointPause);
            cycleTimer = Mathf.Repeat(initialPhase, 1f) * fullCycleDuration;
            hasValidRail = true;
        }

        private void ApplyPositionForCycleTime(float tCycle)
        {
            float halfCycle = oneWayDuration + endpointPause;
            float normalized;

            if (tCycle < oneWayDuration)
            {
                normalized = tCycle / oneWayDuration;
            }
            else if (tCycle < halfCycle)
            {
                normalized = 1f;
            }
            else if (tCycle < halfCycle + oneWayDuration)
            {
                normalized = 1f - ((tCycle - halfCycle) / oneWayDuration);
            }
            else
            {
                normalized = 0f;
            }

            // Smooth acceleration/deceleration like a heavy hydraulic rail piston
            float eased = normalized * normalized * (3f - 2f * normalized);
            float targetCenter = Mathf.Lerp(minCenterAxis, maxCenterAxis, eased);

            Vector3 pos = transform.position;
            if (movementMode == MovementMode.LateralZFromMetalRail)
            {
                pos.z = targetCenter - pivotToBoundsCenterAxis;
            }
            else
            {
                pos.x = targetCenter - pivotToBoundsCenterAxis;
            }
            transform.position = pos;
        }

        private void CachePlayerReferences()
        {
            if (playerController != null) return;

            playerController = FindAnyObjectByType<PlayerController>();
            if (playerController != null)
            {
                playerCharacterController = playerController.GetComponent<CharacterController>();
                playerHealth = playerController.GetComponent<Health>();
                playerDash = playerController.GetComponent<PlayerDash>();
            }
        }

        private void CheckPlayerContact()
        {
            if (Time.time < lastGlobalHitTime + hitCooldown) return;

            if (playerController == null)
            {
                CachePlayerReferences();
                if (playerController == null) return;
            }

            if (blockRenderer == null || playerCharacterController == null) return;

            // Include CharacterController.skinWidth so walking flush against the solid MeshCollider triggers reliably
            float effectiveMargin = playerCharacterController.skinWidth + contactMargin;
            Bounds hazardBounds = blockRenderer.bounds;
            hazardBounds.Expand(effectiveMargin * 2f);

            if (hazardBounds.Intersects(playerCharacterController.bounds))
            {
                HandlePlayerHit();
            }
        }

        /// <summary>
        /// Called directly by PlayerController.OnControllerColliderHit when the CharacterController collides with this block.
        /// </summary>
        public void NotifyPlayerCollision()
        {
            if (Time.time < lastGlobalHitTime + hitCooldown) return;

            if (playerController == null)
            {
                CachePlayerReferences();
            }

            HandlePlayerHit();
        }

        private void HandlePlayerHit()
        {
            lastGlobalHitTime = Time.time;

            if (playerHealth != null)
            {
                playerHealth.TakeNonLethalDamage(damageAmount, minTutorialHealth);
            }

            if (playerDash != null)
            {
                playerDash.CancelDash();
            }

            if (playerController != null)
            {
                Vector3 targetPos = ComputeRespawnPosition();
                playerController.TeleportTo(targetPos, respawnYaw);
            }
        }

        public Vector3 ComputeRespawnPosition()
        {
            if (respawnReference != null)
            {
                Renderer doorRenderer = respawnReference.GetComponent<Renderer>();
                if (doorRenderer != null)
                {
                    Bounds b = doorRenderer.bounds;
                    return new Vector3(b.min.x - respawnForwardOffset, respawnHeightY, b.center.z);
                }

                Vector3 p = respawnReference.position;
                return new Vector3(p.x - respawnForwardOffset, respawnHeightY, p.z);
            }

            return new Vector3(-50.0f, respawnHeightY, 0f);
        }

        private void OnDrawGizmosSelected()
        {
            Renderer r = GetComponent<Renderer>();
            if (r == null) return;

            Bounds blockBounds = r.bounds;
            Vector3 a;
            Vector3 b;

            if (movementMode == MovementMode.LateralZFromMetalRail)
            {
                if (metalRailRenderer == null) return;

                Bounds metalBounds = metalRailRenderer.bounds;
                float halfZ = blockBounds.extents.z;

                float minZ;
                float maxZ;
                if (metalBounds.center.z < 0f)
                {
                    minZ = metalBounds.min.z + wallClearance + halfZ;
                    maxZ = metalBounds.max.z - metalOverlapMargin + halfZ;
                }
                else
                {
                    minZ = metalBounds.min.z + metalOverlapMargin - halfZ;
                    maxZ = metalBounds.max.z - wallClearance - halfZ;
                }

                a = new Vector3(blockBounds.center.x, blockBounds.center.y, minZ);
                b = new Vector3(blockBounds.center.x, blockBounds.center.y, maxZ);
            }
            else
            {
                float halfX = blockBounds.extents.x;
                float minX = railMinX + railEndMargin + halfX;
                float maxX = railMaxX - railEndMargin - halfX;
                a = new Vector3(minX, blockBounds.center.y, blockBounds.center.z);
                b = new Vector3(maxX, blockBounds.center.y, blockBounds.center.z);
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(a, b);
            Gizmos.DrawWireCube(a, blockBounds.size);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(b, blockBounds.size);
        }
    }
}
