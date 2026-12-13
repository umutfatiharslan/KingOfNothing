using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Goblins;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using KingOfNothing.World.Fire;
using KingOfNothing.World.Nature;
using KingOfNothing.World.Weather;
using UnityEngine;

namespace KingOfNothing.Game
{
    /// <summary>
    /// Starts every system of the game once the scene is loaded (before the villagers are spawned or loaded, so each
    /// system hears the load of its saved part): clock, calendar, weather, light, fog, fire, spoilage, goblins, the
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
            WeatherSystem.Ensure();
            FogOfWar.Ensure();
            LightingOverlay.Ensure();
            WeatherVisuals.Ensure();
            ShoreLife.Ensure();
            FireSystem.Ensure();
            Spoilage.Ensure();
            WhiteWinterEffects.Ensure();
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

    /// <summary>The saved parts of the calendar (White Winter years), the weather and the fog of war.</summary>
    public static class WorldStateSave
    {
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => hooked = false;

        [Serializable]
        class CalendarState
        {
            public List<int> whiteWinters = new List<int>();
        }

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
            var calendar = GameCalendar.Instance;
            if (calendar != null) data.Set("calendar", JsonUtility.ToJson(new CalendarState { whiteWinters = calendar.SavedWhiteWinters() }));
            var weather = WeatherSystem.Instance;
            if (weather != null) data.Set("weather", JsonUtility.ToJson(weather.Save()));
            data.Set("fog", FogOfWar.Save());
        }

        static void OnLoaded(CharacterSave.Data data)
        {
            var calendar = GameCalendar.Ensure();
            var cj = data.Get("calendar");
            calendar.Load(string.IsNullOrEmpty(cj) ? null : JsonUtility.FromJson<CalendarState>(cj)?.whiteWinters);
            var weather = WeatherSystem.Ensure();
            var wj = data.Get("weather");
            weather.Load(string.IsNullOrEmpty(wj) ? null : JsonUtility.FromJson<WeatherSystem.State>(wj));
            var fog = data.Get("fog");
            if (!string.IsNullOrEmpty(fog)) FogOfWar.Load(fog);
        }

        static void OnNewGame()
        {
            GameCalendar.Ensure().Load(null);
            WeatherSystem.Ensure().Load(null);
            FogOfWar.ResetAll();
        }
    }
}
