using System;
using UnityEngine;

namespace Roll4d4.Klep.Unity
{
    /// <summary>
    /// Scene-local identity used by Unity observation/effect adapters. Core Keys
    /// carry StableEntityId and TeamId text, never this component reference.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KLEPEntityIdentity : MonoBehaviour
    {
        [SerializeField]
        private string stableEntityId = string.Empty;

        [SerializeField]
        private string teamId = string.Empty;

        [SerializeField, Min(0.0001f)]
        private float maxHealth = 1f;

        private bool healthInitialized;
        private float currentHealth;

        public string StableEntityId => stableEntityId;
        public string TeamId => teamId;
        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public bool IsAlive => healthInitialized && currentHealth > 0f;

        public event Action<KLEPEntityIdentity> Died;

        private void Awake()
        {
            ValidateDefinition();
            if (!healthInitialized)
            {
                currentHealth = maxHealth;
                healthInitialized = true;
            }
        }

        /// <summary>
        /// Configures a runtime-created test entity before its GameObject is
        /// activated. Scene-authored entities normally use Inspector fields.
        /// </summary>
        public void Configure(
            string entityId,
            string entityTeamId,
            float health)
        {
            if (isActiveAndEnabled)
            {
                throw new InvalidOperationException(
                    "Configure a KLEP entity before activating its GameObject.");
            }

            stableEntityId = entityId;
            teamId = entityTeamId;
            maxHealth = health;
            ValidateDefinition();
            currentHealth = maxHealth;
            healthInitialized = true;
        }

        /// <summary>
        /// Applies one Unity-side attack effect. Returns true only for the hit
        /// that transitions this entity from alive to dead.
        /// </summary>
        public bool ApplyDamage(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(amount), "Damage must be finite and greater than zero.");
            }

            if (!IsAlive)
            {
                return false;
            }

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            if (currentHealth > 0f)
            {
                return false;
            }

            Died?.Invoke(this);
            return true;
        }

        private void ValidateDefinition()
        {
            if (string.IsNullOrWhiteSpace(stableEntityId))
            {
                throw new InvalidOperationException(
                    $"KLEP entity '{name}' requires a stable entity ID.");
            }

            if (string.IsNullOrWhiteSpace(teamId))
            {
                throw new InvalidOperationException(
                    $"KLEP entity '{stableEntityId}' requires a team ID.");
            }

            if (float.IsNaN(maxHealth) ||
                float.IsInfinity(maxHealth) ||
                maxHealth <= 0f)
            {
                throw new InvalidOperationException(
                    $"KLEP entity '{stableEntityId}' requires finite positive health.");
            }
        }
    }
}
