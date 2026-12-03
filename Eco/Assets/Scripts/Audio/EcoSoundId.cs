namespace Eco.Audio
{
    public enum EcoAudioCategory
    {
        SFX,
        Ambience,
        Music,
        UI
    }

    public enum EcoMusicState
    {
        None,
        MenuExploration,
        CombatBoss,
        EndgameCredits
    }

    /// <summary>
    /// Strongly-typed identifiers for all 45 game audio slots (excluding voice/dialogues).
    /// </summary>
    public enum EcoSoundId
    {
        None = 0,

        // 01-14: Player & Combat
        PlayerFootstepConcrete = 1,
        PlayerFootstepMetal = 2,
        PlayerJumpDouble = 3,
        PlayerLand = 4,
        PlayerDash = 5,
        PlayerWallrunLoop = 6,
        GrabhookFireLatch = 7,
        GrabhookPullLoop = 8,
        MeleeSwing = 9,
        MeleeHitMetal = 10,
        ImpactStrike = 11,
        ShieldRaiseBlock = 12,
        PlayerDamageHit = 13,
        PlayerLowHpDeath = 14,

        // 15-26: Enemies & Boss Carcass-0
        EnemyAlertAlarm = 15,
        WatcherPulseShot = 16,
        PulseProjectileImpact = 17,
        StrikerBladeCharge = 18,
        StrikerHeavySlash = 19,
        EnemyStaggerDeath = 20,
        BossFootstepHeavy = 21,
        BossPistonSteamLoop = 22,
        BossSlamPrepareHit = 23,
        BossChargeColumnCrash = 24,
        BossPhase2Overheat = 25,
        BossDeathShutdown = 26,

        // 27-33: Interactions & Puzzles
        PickupEquipment = 27,
        EnergyCellAbsorb = 28,
        FragileGrateBreak = 29,
        FragileGrateLocked = 30,
        PuzzleToneNotes = 31,
        PuzzleLeverPull = 32,
        PuzzleErrorSolved = 33,

        // 34-40: Terminals, Cutscenes & Tutorial
        TerminalSparksZap = 34,
        TerminalOpenSync = 35,
        MemoryFragmentHum = 36,
        DoorHydraulicSlide = 37,
        CutsceneIntroBoot = 38,
        EndgameSyncErrorBlackout = 39,
        TutorialHazardRail = 40,

        // 41-45: UI, Ambience & Music
        UiHoverClickError = 41,
        AmbienceComplexLoop = 42,
        MusicMenuExploration = 43,
        MusicCombatBoss = 44,
        MusicEndgameCredits = 45
    }
}
