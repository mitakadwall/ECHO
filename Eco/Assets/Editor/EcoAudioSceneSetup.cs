using System.IO;
using UnityEditor;
using UnityEngine;
using Eco.Audio;

namespace Eco.Editor.Audio
{
    /// <summary>
    /// Generates all 45 user-selected WAV files under Assets/Audio/, configures optimal
    /// AudioImporter settings (ADPCM for SFX, Vorbis for Music/Ambience), and creates/populates
    /// Assets/Resources/EcoSoundBank.asset so EcoAudioManager auto-loads every sound at runtime.
    /// </summary>
    public static class EcoAudioSceneSetup
    {
        private readonly struct Spec
        {
            public readonly EcoSoundId Id;
            public readonly string Subfolder;
            public readonly string FileName;
            public readonly int Variant; // 0=A, 1=B, 2=C
            public readonly EcoAudioCategory Category;
            public readonly float Volume;
            public readonly float PitchMin;
            public readonly float PitchMax;
            public readonly bool IsLoop;
            public readonly bool Spatial3D;
            public readonly float MinDist;
            public readonly float MaxDist;

            public Spec(EcoSoundId id, string folder, string file, int variant, EcoAudioCategory cat,
                float vol = 0.85f, float pMin = 0.95f, float pMax = 1.05f, bool loop = false,
                bool spatial3D = true, float minD = 2.5f, float maxD = 28f)
            {
                Id = id; Subfolder = folder; FileName = file; Variant = variant; Category = cat;
                Volume = vol; PitchMin = pMin; PitchMax = pMax; IsLoop = loop;
                Spatial3D = spatial3D; MinDist = minD; MaxDist = maxD;
            }
        }

        private static readonly Spec[] Specs =
        {
            // 01-14: Player & Combat
            new(EcoSoundId.PlayerFootstepConcrete, "SFX", "01_player_footstep_concrete", 2, EcoAudioCategory.SFX, 0.48f, 0.90f, 1.12f, false, false),
            new(EcoSoundId.PlayerFootstepMetal,    "SFX", "02_player_footstep_metal",    2, EcoAudioCategory.SFX, 0.52f, 0.90f, 1.12f, false, false),
            new(EcoSoundId.PlayerJumpDouble,       "SFX", "03_player_jump_double",       2, EcoAudioCategory.SFX, 0.65f, 0.94f, 1.08f, false, false),
            new(EcoSoundId.PlayerLand,             "SFX", "04_player_land",              0, EcoAudioCategory.SFX, 0.70f, 0.92f, 1.06f, false, false),
            new(EcoSoundId.PlayerDash,             "SFX", "05_player_dash",              2, EcoAudioCategory.SFX, 0.78f, 0.94f, 1.08f, false, false),
            new(EcoSoundId.PlayerWallrunLoop,      "SFX", "06_player_wallrun_loop",      2, EcoAudioCategory.SFX, 0.58f, 0.98f, 1.02f, true,  false),
            new(EcoSoundId.GrabhookFireLatch,      "SFX", "07_grabhook_fire_latch",      0, EcoAudioCategory.SFX, 0.82f, 0.95f, 1.06f, false, false),
            new(EcoSoundId.GrabhookPullLoop,       "SFX", "08_grabhook_pull_loop",       0, EcoAudioCategory.SFX, 0.62f, 0.98f, 1.02f, true,  false),
            new(EcoSoundId.MeleeSwing,             "SFX", "09_melee_swing",              0, EcoAudioCategory.SFX, 0.68f, 0.92f, 1.10f, false, false),
            new(EcoSoundId.MeleeHitMetal,          "SFX", "10_melee_hit_metal",          2, EcoAudioCategory.SFX, 0.88f, 0.92f, 1.08f, false, true, 2f, 22f),
            new(EcoSoundId.ImpactStrike,           "SFX", "11_impact_strike",            2, EcoAudioCategory.SFX, 0.95f, 0.94f, 1.04f, false, false),
            new(EcoSoundId.ShieldRaiseBlock,       "SFX", "12_shield_raise_block",       2, EcoAudioCategory.SFX, 0.88f, 0.94f, 1.06f, false, false),
            new(EcoSoundId.PlayerDamageHit,        "SFX", "13_player_damage_hit",        0, EcoAudioCategory.SFX, 0.90f, 0.94f, 1.06f, false, false),
            new(EcoSoundId.PlayerLowHpDeath,       "SFX", "14_player_low_hp_death",      2, EcoAudioCategory.SFX, 0.92f, 0.99f, 1.01f, false, false),

            // 15-26: Enemies & Boss Carcass-0
            new(EcoSoundId.EnemyAlertAlarm,        "SFX", "15_enemy_alert_alarm",        0, EcoAudioCategory.SFX, 0.85f, 0.96f, 1.04f, false, true, 3f, 32f),
            new(EcoSoundId.WatcherPulseShot,       "SFX", "16_watcher_pulse_shot",       1, EcoAudioCategory.SFX, 0.82f, 0.94f, 1.08f, false, true, 2.5f, 30f),
            new(EcoSoundId.PulseProjectileImpact,  "SFX", "17_pulse_projectile_impact",  1, EcoAudioCategory.SFX, 0.68f, 0.90f, 1.12f, false, true, 1.5f, 20f),
            new(EcoSoundId.StrikerBladeCharge,     "SFX", "18_striker_blade_charge",     0, EcoAudioCategory.SFX, 0.84f, 0.96f, 1.04f, false, true, 2.5f, 26f),
            new(EcoSoundId.StrikerHeavySlash,      "SFX", "19_striker_heavy_slash",      2, EcoAudioCategory.SFX, 0.92f, 0.94f, 1.06f, false, true, 2.5f, 26f),
            new(EcoSoundId.EnemyStaggerDeath,      "SFX", "20_enemy_stagger_death",      2, EcoAudioCategory.SFX, 0.88f, 0.95f, 1.05f, false, true, 3f, 30f),
            new(EcoSoundId.BossFootstepHeavy,      "SFX", "21_boss_footstep_heavy",      0, EcoAudioCategory.SFX, 0.85f, 0.92f, 1.06f, false, true, 4f, 38f),
            new(EcoSoundId.BossPistonSteamLoop,    "SFX", "22_boss_piston_steam_loop",   0, EcoAudioCategory.SFX, 0.55f, 0.98f, 1.02f, true,  true, 3f, 26f),
            new(EcoSoundId.BossSlamPrepareHit,     "SFX", "23_boss_slam_prepare_hit",    0, EcoAudioCategory.SFX, 1.00f, 0.95f, 1.05f, false, true, 5f, 45f),
            new(EcoSoundId.BossChargeColumnCrash,  "SFX", "24_boss_charge_column_crash", 2, EcoAudioCategory.SFX, 1.00f, 0.95f, 1.04f, false, true, 5f, 45f),
            new(EcoSoundId.BossPhase2Overheat,     "SFX", "25_boss_phase2_overheat",     2, EcoAudioCategory.SFX, 0.98f, 0.98f, 1.02f, false, true, 6f, 48f),
            new(EcoSoundId.BossDeathShutdown,      "SFX", "26_boss_death_shutdown",      2, EcoAudioCategory.SFX, 1.00f, 0.98f, 1.02f, false, true, 6f, 50f),

            // 27-33: Interactions & Puzzles
            new(EcoSoundId.PickupEquipment,        "SFX", "27_pickup_equipment",         2, EcoAudioCategory.SFX, 0.82f, 0.96f, 1.04f, false, false),
            new(EcoSoundId.EnergyCellAbsorb,       "SFX", "28_energy_cell_absorb",       2, EcoAudioCategory.SFX, 0.85f, 0.97f, 1.03f, false, false),
            new(EcoSoundId.FragileGrateBreak,      "SFX", "29_fragile_grate_break",      2, EcoAudioCategory.SFX, 0.95f, 0.94f, 1.06f, false, true, 3f, 28f),
            new(EcoSoundId.FragileGrateLocked,     "SFX", "30_fragile_grate_locked",     0, EcoAudioCategory.SFX, 0.78f, 0.96f, 1.04f, false, true, 2f, 18f),
            new(EcoSoundId.PuzzleToneNotes,        "SFX", "31_puzzle_tone_notes",        0, EcoAudioCategory.SFX, 0.80f, 1.00f, 1.00f, false, true, 3f, 24f),
            new(EcoSoundId.PuzzleLeverPull,        "SFX", "32_puzzle_lever_pull",        2, EcoAudioCategory.SFX, 0.85f, 0.95f, 1.05f, false, true, 2f, 20f),
            new(EcoSoundId.PuzzleErrorSolved,      "SFX", "33_puzzle_error_solved",      2, EcoAudioCategory.SFX, 0.88f, 0.99f, 1.01f, false, true, 3f, 26f),

            // 34-40: Terminals, Cutscenes & Tutorial
            new(EcoSoundId.TerminalSparksZap,      "SFX", "34_terminal_sparks_zap",      2, EcoAudioCategory.SFX, 0.42f, 0.85f, 1.18f, false, true, 1.5f, 14f),
            new(EcoSoundId.TerminalOpenSync,       "SFX", "35_terminal_open_sync",       2, EcoAudioCategory.UI,  0.80f, 0.98f, 1.02f, false, false),
            new(EcoSoundId.MemoryFragmentHum,      "SFX", "36_memory_fragment_hum",      0, EcoAudioCategory.SFX, 0.55f, 1.00f, 1.00f, true,  true, 1.8f, 14f),
            new(EcoSoundId.DoorHydraulicSlide,     "SFX", "37_door_hydraulic_slide",     0, EcoAudioCategory.SFX, 0.85f, 0.96f, 1.04f, false, true, 3.5f, 28f),
            new(EcoSoundId.CutsceneIntroBoot,      "SFX", "38_cutscene_intro_boot",      2, EcoAudioCategory.SFX, 0.88f, 1.00f, 1.00f, false, false),
            new(EcoSoundId.EndgameSyncErrorBlackout,"SFX","39_endgame_sync_error_blackout",2,EcoAudioCategory.SFX,0.95f, 1.00f, 1.00f, false, false),
            new(EcoSoundId.TutorialHazardRail,     "SFX", "40_tutorial_hazard_rail",     0, EcoAudioCategory.SFX, 0.52f, 0.98f, 1.02f, true,  true, 2.0f, 18f),

            // 41-45: UI, Ambience & Music
            new(EcoSoundId.UiHoverClickError,      "UI",       "41_ui_hover_click_error",    2, EcoAudioCategory.UI,       0.78f, 0.98f, 1.02f, false, false),
            new(EcoSoundId.AmbienceComplexLoop,    "Ambience", "42_ambience_complex_loop",   2, EcoAudioCategory.Ambience, 0.85f, 1.00f, 1.00f, true,  false),
            new(EcoSoundId.MusicMenuExploration,   "Music",    "43_music_menu_exploration",  2, EcoAudioCategory.Music,    0.85f, 1.00f, 1.00f, true,  false),
            new(EcoSoundId.MusicCombatBoss,        "Music",    "44_music_combat_boss",       2, EcoAudioCategory.Music,    0.92f, 1.00f, 1.00f, true,  false),
            new(EcoSoundId.MusicEndgameCredits,    "Music",    "45_music_endgame_credits",   2, EcoAudioCategory.Music,    0.90f, 1.00f, 1.00f, true,  false),
        };

        [MenuItem("Tools/ECHO/Setup Audio System (Generate 45 WAVs & SoundBank)")]
        public static void SetupAudioSystem()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            int generated = 0;

            foreach (Spec spec in Specs)
            {
                string relAssetPath = $"Assets/Audio/{spec.Subfolder}/{spec.FileName}.wav";
                string fullPath = Path.Combine(projectRoot, relAssetPath);
                EcoAudioDspSynth.GenerateChosenWav(spec.Id, spec.Variant, fullPath);
                generated++;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Configure AudioImporter settings cleanly
            foreach (Spec spec in Specs)
            {
                string relAssetPath = $"Assets/Audio/{spec.Subfolder}/{spec.FileName}.wav";
                if (AssetImporter.GetAtPath(relAssetPath) is AudioImporter importer)
                {
                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    bool isLong = spec.Category == EcoAudioCategory.Music || spec.Category == EcoAudioCategory.Ambience;
                    settings.loadType = isLong ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = isLong ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                    if (isLong) settings.quality = 0.72f;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = spec.Spatial3D;
                    importer.SaveAndReimport();
                }
            }

            // Create or update Assets/Resources/EcoSoundBank.asset
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            const string bankPath = "Assets/Resources/EcoSoundBank.asset";
            EcoSoundBank bank = AssetDatabase.LoadAssetAtPath<EcoSoundBank>(bankPath);
            if (bank == null)
            {
                bank = ScriptableObject.CreateInstance<EcoSoundBank>();
                AssetDatabase.CreateAsset(bank, bankPath);
            }

            bank.Entries.Clear();
            int missingClips = 0;
            foreach (Spec spec in Specs)
            {
                string relAssetPath = $"Assets/Audio/{spec.Subfolder}/{spec.FileName}.wav";
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(relAssetPath);
                if (clip == null) missingClips++;

                bank.Entries.Add(new EcoSoundEntry
                {
                    id = spec.Id,
                    clip = clip,
                    category = spec.Category,
                    volume = spec.Volume,
                    pitchMin = spec.PitchMin,
                    pitchMax = spec.PitchMax,
                    isLoop = spec.IsLoop,
                    spatial3D = spec.Spatial3D,
                    minDistance = spec.MinDist,
                    maxDistance = spec.MaxDist
                });
            }

            bank.RebuildLookup();
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();

            Debug.Log($"[EcoAudioSceneSetup] Concluído! {generated} WAVs gerados em Assets/Audio/ e EcoSoundBank.asset atualizado ({bank.Entries.Count} entradas, {missingClips} faltando).");
        }
    }
}
