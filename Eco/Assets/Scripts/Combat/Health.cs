using System;
using UnityEngine;

namespace Eco.Combat
{
    /// <summary>
    /// Reusable health component with blocking support and decoupled combat events.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField] private float maxHealth = 100f;

        private float currentHealth;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public bool IsDead => currentHealth <= 0f;

        /// <summary>
        /// When true, incoming damage is completely negated and triggers OnBlockedHit instead.
        /// </summary>
        public bool IsBlocking { get; set; }

        public event Action<float, float> OnHealthChanged;
        public event Action<float> OnDamaged;
        public event Action OnBlockedHit;
        public event Action OnDied;

        private void Awake()
        {
            currentHealth = maxHealth;
        }

        public void ResetHealth()
        {
            currentHealth = maxHealth;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>
        /// Restores health to an exact saved value (low, medium, or high) without refilling to max.
        /// </summary>
        public void SetHealth(float value)
        {
            currentHealth = Mathf.Clamp(value, 0f, maxHealth);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        /// <summary>
        /// Heals by a positive amount (e.g. +25% from an Energy Cell), clamped to MaxHealth,
        /// firing OnHealthChanged so ArmHealthLight updates immediately.
        /// </summary>
        public float Heal(float amount)
        {
            if (amount <= 0f || IsDead) return 0f;
            float before = currentHealth;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            float healed = currentHealth - before;
            if (healed > 0f)
            {
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
            }
            return healed;
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || IsDead) return;

            if (IsBlocking)
            {
                OnBlockedHit?.Invoke();
                return;
            }

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamaged?.Invoke(amount);

            if (currentHealth <= 0f)
            {
                OnDied?.Invoke();
            }
        }

        /// <summary>
        /// Applies damage that cannot kill the entity (used in tutorial hazards).
        /// Clamps remaining health to at least minimumHealth and still fires OnHealthChanged and OnDamaged.
        /// </summary>
        public void TakeNonLethalDamage(float amount, float minimumHealth = 10f)
        {
            if (amount <= 0f || IsDead) return;

            float floor = Mathf.Clamp(minimumHealth, 1f, maxHealth);
            currentHealth = Mathf.Max(floor, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamaged?.Invoke(amount);
        }
    }
}
