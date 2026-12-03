using UnityEngine;
using UnityEngine.InputSystem;
using Eco.Audio;
using Eco.Combat;

namespace Eco.Player
{
    /// <summary>
    /// Fires a grabhook toward hookable structures or enemies, pulling the player
    /// along a visible cable to cross gaps, reach high structures, or close distance.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerGrabhook : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform hookOrigin;
        [SerializeField] private LineRenderer cableRenderer;
        [SerializeField] private Transform grabhookVisual;
        [SerializeField] private Animator grabhookAnimator;
        [SerializeField] private bool hideLineWhenUsing3DVisual = true;

        private static readonly int FireHash = Animator.StringToHash("Fire");
        private static readonly int RetractHash = Animator.StringToHash("Retract");
        private static readonly int IsPullingHash = Animator.StringToHash("IsPulling");

        private Quaternion grabhookRestLocalRot;

        [Header("Hook Settings")]
        [SerializeField] private LayerMask hookableLayer = ~0;
        [SerializeField] private string hookableTag = "Hookable";
        [SerializeField] private bool requireTag = true;
        [SerializeField] private float maxHookDistance = 28f;
        [SerializeField] private float aimAssistRadius = 0.35f;
        [SerializeField] private float pullSpeed = 26f;
        [SerializeField] private float stopDistance = 2.0f;
        [SerializeField] private float maxPullDuration = 1.6f;
        [SerializeField] private float hookCooldown = 1.2f;
        [SerializeField] private float releaseJumpBoost = 6.5f;
        [SerializeField] private float enemyHookDamage = 10f;

        private PlayerController controller;
        private Transform hookedTarget;
        private Vector3 hookedLocalPoint;
        private Vector3 hookedWorldPoint;
        private bool isPulling;
        private float pullTimer;
        private float lastHookTime = -999f;

        public bool IsPulling => isPulling;
        public float CooldownRemaining => Mathf.Max(0f, (lastHookTime + hookCooldown) - Time.time);

        private void Awake()
        {
            controller = GetComponent<PlayerController>();

            if (cableRenderer == null)
            {
                cableRenderer = GetComponent<LineRenderer>();
            }

            if (cableRenderer != null)
            {
                cableRenderer.positionCount = 2;
                cableRenderer.enabled = false;
            }

            if (grabhookVisual != null)
            {
                grabhookRestLocalRot = grabhookVisual.localRotation;
                if (grabhookAnimator == null)
                {
                    grabhookAnimator = grabhookVisual.GetComponentInChildren<Animator>();
                }
            }
        }

        private void OnDisable()
        {
            if (isPulling)
            {
                StopPull(false);
            }
        }

        private void Update()
        {
            if (isPulling)
            {
                UpdatePull();
                return;
            }

            if (grabhookVisual != null)
            {
                grabhookVisual.localRotation = Quaternion.Slerp(
                    grabhookVisual.localRotation,
                    grabhookRestLocalRot,
                    Time.deltaTime * 12f);
            }

            if (Mouse.current == null || Cursor.lockState != CursorLockMode.Locked) return;

            if (Mouse.current.rightButton.wasPressedThisFrame && Time.time >= lastHookTime + hookCooldown)
            {
                TryFireHook();
            }
        }

        private void TryFireHook()
        {
            Transform cam = controller.CameraRoot;
            if (cam == null) return;

            bool hitValid = Physics.SphereCast(
                cam.position,
                aimAssistRadius,
                cam.forward,
                out RaycastHit hit,
                maxHookDistance,
                hookableLayer,
                QueryTriggerInteraction.Ignore);

            if (!hitValid) return;
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform == transform) return;

            EnemyHealth enemyHealth = hit.collider.GetComponentInParent<EnemyHealth>();
            bool isLiveEnemy = enemyHealth != null && !enemyHealth.IsDead;

            if (!isLiveEnemy && requireTag && !string.IsNullOrEmpty(hookableTag) && !hit.collider.CompareTag(hookableTag))
            {
                return;
            }

            if (isLiveEnemy && enemyHookDamage > 0f)
            {
                enemyHealth.TakeDamage(enemyHookDamage);
                Debug.Log($"[PlayerGrabhook] Hook atingiu inimigo '{enemyHealth.name}' causando {enemyHookDamage} de dano.");
            }

            StartPull(hit.collider.transform, hit.point);
        }

        private void StartPull(Transform target, Vector3 worldHitPoint)
        {
            isPulling = true;
            pullTimer = maxPullDuration;
            lastHookTime = Time.time;

            hookedTarget = target;
            hookedWorldPoint = worldHitPoint;
            hookedLocalPoint = target != null ? target.InverseTransformPoint(worldHitPoint) : worldHitPoint;

            controller.SetVerticalVelocity(0f);
            controller.ResetAirJumps();
            controller.BeginMovementOverride();

            EcoAudioManager.Instance?.Play2D(EcoSoundId.GrabhookFireLatch);
            EcoAudioManager.Instance?.StartLoop(this, EcoSoundId.GrabhookPullLoop, force2D: true);

            if (grabhookAnimator != null)
            {
                grabhookAnimator.SetBool(IsPullingHash, true);
                grabhookAnimator.ResetTrigger(RetractHash);
                grabhookAnimator.SetTrigger(FireHash);
            }

            AimGrabhookAtTarget();

            if (cableRenderer != null && !(hideLineWhenUsing3DVisual && grabhookVisual != null))
            {
                cableRenderer.enabled = true;
                UpdateCableVisual();
            }
        }

        private void UpdatePull()
        {
            if (hookedTarget != null)
            {
                hookedWorldPoint = hookedTarget.TransformPoint(hookedLocalPoint);
            }

            Vector3 toTarget = hookedWorldPoint - transform.position;
            float distance = toTarget.magnitude;

            if (distance <= stopDistance || pullTimer <= 0f)
            {
                StopPull(false);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                StopPull(true);
                return;
            }

            Vector3 direction = toTarget / distance;
            controller.MoveCharacter(direction * (pullSpeed * Time.deltaTime));
            pullTimer -= Time.deltaTime;

            AimGrabhookAtTarget();
            UpdateCableVisual();
        }

        private void AimGrabhookAtTarget()
        {
            if (grabhookVisual == null) return;
            Vector3 dir = hookedWorldPoint - grabhookVisual.position;
            if (dir.sqrMagnitude > 0.001f)
            {
                grabhookVisual.rotation = Quaternion.LookRotation(dir.normalized);
            }
        }

        private void StopPull(bool applyReleaseJump)
        {
            isPulling = false;
            hookedTarget = null;
            controller.EndMovementOverride();
            EcoAudioManager.Instance?.StopLoop(this, EcoSoundId.GrabhookPullLoop);

            if (grabhookAnimator != null)
            {
                grabhookAnimator.SetBool(IsPullingHash, false);
                grabhookAnimator.ResetTrigger(FireHash);
                grabhookAnimator.SetTrigger(RetractHash);
            }

            if (applyReleaseJump)
            {
                controller.SetVerticalVelocity(releaseJumpBoost);
                controller.ResetAirJumps();
                EcoAudioManager.Instance?.Play2D(EcoSoundId.PlayerJumpDouble, 0.85f, 1.15f);
            }
            else
            {
                controller.SetVerticalVelocity(2.5f);
            }

            if (cableRenderer != null)
            {
                cableRenderer.enabled = false;
            }
        }

        private void UpdateCableVisual()
        {
            if (cableRenderer == null || !cableRenderer.enabled) return;

            Vector3 startPos = hookOrigin != null
                ? hookOrigin.position
                : (controller.CameraRoot != null ? controller.CameraRoot.position - Vector3.up * 0.25f : transform.position);

            cableRenderer.SetPosition(0, startPos);
            cableRenderer.SetPosition(1, hookedWorldPoint);
        }
    }
}
