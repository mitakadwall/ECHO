using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Eco.Core
{
    /// <summary>
    /// Reference-counted world pause coordinator (Time.timeScale = 0f) used while the player is
    /// receiving NEXUS instructions, inspecting Memory Fragments, or using Save Terminals.
    /// Freezes all enemies, projectiles, physics, and scaled timers while keeping Cinemachine
    /// camera look and terminal camera blends responsive via CinemachineBrain.IgnoreTimeScale.
    /// </summary>
    public static class GamePauseManager
    {
        private static readonly HashSet<object> activePauseOwners = new HashSet<object>();

        private static bool isInitialized;
        private static float savedTimeScale = 1f;
        private static CinemachineBrain cachedBrain;
        private static bool savedBrainIgnoreTimeScale;

        public static bool IsPaused => activePauseOwners.Count > 0;
        public static int ActivePauseCount => activePauseOwners.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            activePauseOwners.Clear();
            savedTimeScale = 1f;
            cachedBrain = null;
            savedBrainIgnoreTimeScale = false;
            isInitialized = false;
        }

        private static void EnsureInitialized()
        {
            if (isInitialized) return;
            isInitialized = true;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private static void HandleSceneUnloaded(Scene _)
        {
            ForceResumeAll();
        }

        public static void AcquirePause(object owner)
        {
            if (owner == null) return;
            EnsureInitialized();

            bool wasEmpty = activePauseOwners.Count == 0;
            if (!activePauseOwners.Add(owner)) return;

            if (wasEmpty)
            {
                savedTimeScale = Time.timeScale > 0.001f ? Time.timeScale : 1f;
                Time.timeScale = 0f;

                cachedBrain = Object.FindAnyObjectByType<CinemachineBrain>();
                if (cachedBrain != null)
                {
                    savedBrainIgnoreTimeScale = cachedBrain.IgnoreTimeScale;
                    cachedBrain.IgnoreTimeScale = true;
                }
            }
        }

        public static void ReleasePause(object owner)
        {
            if (owner == null) return;
            if (!activePauseOwners.Remove(owner)) return;

            if (activePauseOwners.Count == 0)
            {
                RestoreTimeAndCamera();
            }
        }

        public static void ForceResumeAll()
        {
            bool hadOwners = activePauseOwners.Count > 0;
            activePauseOwners.Clear();

            if (hadOwners || Time.timeScale == 0f)
            {
                RestoreTimeAndCamera();
            }
        }

        private static void RestoreTimeAndCamera()
        {
            Time.timeScale = savedTimeScale > 0.001f ? savedTimeScale : 1f;

            if (cachedBrain != null)
            {
                cachedBrain.IgnoreTimeScale = savedBrainIgnoreTimeScale;
                cachedBrain = null;
            }
        }
    }
}
