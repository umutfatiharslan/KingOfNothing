using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// Starts every system of the game once the scene is loaded (before the villagers are spawned or loaded, so each
    /// system hears the load of its saved part): clock, calendar, fog, screen brightness, fire, spoilage, goblins, the
    /// special characters, the economy and the screens. Add new systems here.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameSystems : MonoBehaviour
    {
        /// <summary>Other assemblies of systems add their start-up here (called once, in order).</summary>
        public static readonly List<Action> Starters = new List<Action>();

        static bool started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => started = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<GameSystems>() != null) return;
            new GameObject("Game Systems").AddComponent<GameSystems>();
        }

        void Awake() => StartAll();

        public static void StartAll()
        {
            if (started) return;
            started = true;
            GameClock.Ensure();
            GameCalendar.Ensure();
            FogOfWar.Ensure();
            ScreenBrightness.Ensure();
            ShoreLife.Ensure();
            FireSystem.Ensure();
            Spoilage.Ensure();
            WoodcuttingRewards.Ensure();
            GameSession.Init();
            WorldStateSave.Ensure();
            GoblinKnowledge.Ensure();
            GoblinDirector.Ensure();
            GoblinCamps.Ensure();
            // Lore and the places of the world
            KingOfNothing.Lore.Archive.Ensure();
            KingOfNothing.World.Features.WorldFeatures.Ensure();
            WorldFeatureGenerator.Ensure();
            AbandonedKingdoms.Ensure();
            KingOfNothing.Special.ZoneSystem.Ensure();
            KingOfNothing.Special.SpecialSheep.Ensure();
            // Economy
            KingOfNothing.Economy.Reputation.Ensure();
            KingOfNothing.Economy.RedMerchant.Ensure();
            KingOfNothing.Economy.RoadsideTrust.Ensure();
            KingOfNothing.Economy.Mercenaries.Ensure();
            // Characters from outside the kingdom
            KingOfNothing.Special.Ozan.Ensure();
            KingOfNothing.Special.OldestTale.Ensure();
            KingOfNothing.Special.SmilingKnight.Ensure();
            KingOfNothing.Special.StrayWarriors.Ensure();
            KingOfNothing.Special.Migration.Ensure();
            // The calendar of events and the start of a new game
            EventCalendar.Ensure();
            KingOfNothing.Interaction.NewGameFlow.Ensure();
            // Screens that listen to clicks
            KingOfNothing.Interaction.Hud.Ensure();
            KingOfNothing.Interaction.BookSetup.Ensure();
            KingOfNothing.Interaction.SpecialBookWindow.Ensure();
            KingOfNothing.Interaction.GoblinCardWindow.Ensure();
            KingOfNothing.Interaction.ShopWindow.Ensure();
            KingOfNothing.Interaction.ScrollReaderWindow.Ensure();
            KingOfNothing.Interaction.ArchiveWindow.Ensure();
            foreach (var s in Starters)
            {
                try { s?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
    }

    /// <summary>The saved fog of war (the calendar comes from the clock).</summary>
    public static class WorldStateSave
    {
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hooked = false;

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += OnSaving;
            CharacterSave.Loaded += OnLoaded;
            CharacterSave.NewGameStarted += OnNewGame;
        }

        static void OnSaving(CharacterSave.Data data)
        {
            data.Set("fog", FogOfWar.Save());
        }

        static void OnLoaded(CharacterSave.Data data)
        {
            GameCalendar.Ensure().ResetSeason();
            var fog = data.Get("fog");
            if (!string.IsNullOrEmpty(fog)) FogOfWar.Load(fog);
        }

        static void OnNewGame()
        {
            GameCalendar.Ensure().ResetSeason();
            FogOfWar.ResetAll();
        }
    }
}
