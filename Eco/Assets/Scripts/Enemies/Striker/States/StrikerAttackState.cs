using UnityEngine;
using Eco.Enemies.FSM;

namespace Eco.Enemies.Striker.States
{
    /// <summary>
    /// 2-hit heavy combo synced to the updated attack animation (2.875s / 70 frames @ 24fps):
    /// 1) Left blade (L) strikes at ~22% (frame 15) for 15 damage and pins the player close in front of the Striker.
    /// 2) Right blade (R) delivers the 25-damage finisher at ~45% (frame 31).
    /// 3) Player is released at ~56% (when the blades retract), or immediately on Impact / Striker death.
    /// </summary>
    public class StrikerAttackState : IEnemyState
    {
        private readonly StrikerController striker;
        private float elapsed;
        private bool firstHitDone;
        private bool secondHitDone;
        private bool interrupted;

        public StrikerAttackState(StrikerController striker)
        {
            this.striker = striker;
        }

        public void Enter()
        {
            elapsed = 0f;
            firstHitDone = false;
            secondHitDone = false;
            interrupted = false;

            striker.SetVisorCombatMode();
            striker.SetChargingAnimation(false);
            striker.StopAgent();
            striker.TriggerAttackAnimation();
        }

        public void Tick(float deltaTime)
        {
            if (striker.IsStaggered || interrupted)
            {
                striker.ReleasePinnedPlayer();
                striker.SetBladeTelegraph(0f);
                if (!striker.IsStaggered)
                {
                    striker.ChangeState(striker.ChargeState);
                }
                return;
            }

            elapsed += deltaTime;
            float duration = Mathf.Max(0.5f, striker.AttackDuration);
            float firstHitTime = duration * striker.FirstHitNormalizedTime;
            float secondHitTime = duration * striker.SecondHitNormalizedTime;
            float releaseTime = Mathf.Max(secondHitTime + 0.05f, duration * striker.PinReleaseNormalizedTime);

            // Keep pinned player pulled and immobilized right in front of the Striker's L blade
            if (striker.IsPlayerPinned)
            {
                striker.UpdatePinnedPlayerPosition(deltaTime);
            }

            // Rotate smoothly toward player before the Left blade (L) pins
            if (!firstHitDone)
            {
                if (striker.Vision.PlayerTransform != null)
                {
                    striker.RotateTowards(striker.Vision.PlayerTransform.position, deltaTime);
                }

                float windupT = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, firstHitTime));
                striker.SetBladeTelegraph(windupT * 0.6f);

                if (elapsed >= firstHitTime)
                {
                    firstHitDone = true;
                    striker.ExecuteFirstPinHit();
                }
                return;
            }

            // Right blade (R) finishing blow while L blade holds the player
            if (!secondHitDone)
            {
                // Only keep rotating if the first hit did not pin the player (e.g. blocked or missed)
                if (!striker.IsPlayerPinned && striker.Vision.PlayerTransform != null)
                {
                    striker.RotateTowards(striker.Vision.PlayerTransform.position, deltaTime);
                }

                float secondT = Mathf.Clamp01((elapsed - firstHitTime) / Mathf.Max(0.05f, secondHitTime - firstHitTime));
                striker.SetBladeTelegraph(Mathf.Lerp(0.6f, 1f, secondT));

                if (elapsed >= secondHitTime)
                {
                    secondHitDone = true;
                    striker.ExecuteSecondHeavyHit();
                    striker.SetBladeTelegraph(0f);
                }
                return;
            }

            // Release player once the blades begin retracting after the R-blade finisher
            if (elapsed >= releaseTime)
            {
                striker.ReleasePinnedPlayer();
            }

            // Brief pause after animation ends before deciding next state
            if (elapsed >= duration + striker.PostAttackPause)
            {
                float dist = striker.Vision.GetDistanceToPlayer();
                if (dist <= striker.AttackRange * 1.05f && striker.Vision.HasLineOfSightToPlayer())
                {
                    Enter();
                }
                else
                {
                    striker.ChangeState(striker.ChargeState);
                }
            }
        }

        public void Exit()
        {
            striker.ReleasePinnedPlayer();
            striker.SetBladeTelegraph(0f);
        }

        public void InterruptAttack()
        {
            interrupted = true;
            firstHitDone = true;
            secondHitDone = true;
            striker.ReleasePinnedPlayer();
        }
    }
}
