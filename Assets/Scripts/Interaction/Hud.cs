using KingOfNothing.Core;
using KingOfNothing.Special;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World.Weather;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The top of the screen: date and clock ("Kış, Gün 4 · 2. Yıl", 14:30), the weather in words, game speed (x1, x2,
    /// x10; keys 1 / 2 / 3; Space pauses), the Archive and the settings (brightness; in Developer mode the fog of war
    /// switch). The settings pause the game, except while a being of the Mercy of the God is being fought.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        const int SettingsId = 0x485544;
        static Hud instance;
        bool settingsOpen;
        bool wasReading;
        Rect settingsRect;
        GUIStyle bar, label, small;

        public static bool SettingsOpen => instance != null && instance.settingsOpen;

        public static Hud Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<Hud>();
            if (instance == null) instance = new GameObject("HUD").AddComponent<Hud>();
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void OnDestroy() => TimeControl.Resume(this);

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || NewGameFlow.IsOpen) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) TimeControl.SetSpeed(0);
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) TimeControl.SetSpeed(1);
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) TimeControl.SetSpeed(2);
            // Space pauses (a reading screen closes with Space itself: that press does not pause)
            bool reading = TimeControl.IsReading;
            if (kb.spaceKey.wasPressedThisFrame && !reading && !wasReading) TimeControl.TogglePlayerPause();
            wasReading = reading;
            if (settingsOpen && kb.escapeKey.wasPressedThisFrame) SetSettings(false);
            // The settings do not hold the game while the Mercy of the God is fought
            if (settingsOpen)
            {
                if (MercyBeing.AnyFighting) TimeControl.Resume(this);
                else TimeControl.Pause(this);
            }
        }

        void SetSettings(bool open)
        {
            settingsOpen = open;
            if (!open) TimeControl.Resume(this);
            settingsRect = new Rect(Screen.width - 340f, 52f, 320f, 10f);
        }

        void Styles()
        {
            if (bar != null) return;
            bar = new GUIStyle(GUI.skin.box);
            label = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            KingOfNothing.Utilities.UiText.Fix(label);
            label.normal.textColor = Color.white;
            KingOfNothing.Utilities.UiText.Fix(label);
            small = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
            KingOfNothing.Utilities.UiText.Fix(small);
            small.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            KingOfNothing.Utilities.UiText.Fix(small);
        }

        void OnGUI()
        {
            if (NewGameFlow.IsOpen) return;
            Styles();
            GUI.depth = 10;
            float w = 520f;
            var r = new Rect((Screen.width - w) * 0.5f, 6f, w, 40f);
            GUI.Box(r, GUIContent.none, bar);
            GUI.Label(new Rect(r.x + 10f, r.y + 2f, 230f, 20f), GameCalendar.DateText, label);
            GUI.Label(new Rect(r.x + 10f, r.y + 20f, 230f, 18f), $"{GameCalendar.ClockText} · {WeatherWords()}", small);
            float x = r.x + 250f;
            for (int i = 0; i < TimeControl.Speeds.Length; i++)
            {
                bool on = TimeControl.SpeedIndex == i && !TimeControl.PlayerPaused;
                string text = (on ? "▶ " : "") + "x" + TimeControl.Speeds[i];
                if (GUI.Toggle(new Rect(x, r.y + 8f, 56f, 24f), on, text, GUI.skin.button) && !on) TimeControl.SetSpeed(i);
                x += 60f;
            }
            bool paused = TimeControl.PlayerPaused;
            if (GUI.Toggle(new Rect(x, r.y + 8f, 80f, 24f), paused, paused ? "Devam" : "Duraklat", GUI.skin.button) != paused) TimeControl.TogglePlayerPause();
            ScreenUi.Block(r);

            // Archive and settings at the top right
            var right = new Rect(Screen.width - 220f, 8f, 210f, 32f);
            if (GUI.Button(new Rect(right.x, right.y, 100f, 30f), "Arşiv")) ArchiveWindow.Toggle();
            if (GUI.Button(new Rect(right.x + 106f, right.y, 100f, 30f), "Ayarlar")) SetSettings(!settingsOpen);
            ScreenUi.Block(right);
            if (TimeControl.IsPaused && !TimeControl.IsHeld)
            {
                var p = new Rect((Screen.width - 160f) * 0.5f, 50f, 160f, 24f);
                GUI.Box(p, TimeControl.IsGameOver ? "Krallık düştü" : "Duraklatıldı");
            }
            if (settingsOpen)
            {
                settingsRect = GUILayout.Window(SettingsId, settingsRect, DrawSettings, "Ayarlar", UiStyle.Window, GUILayout.Width(320f));
                ScreenUi.Block(settingsRect);
            }
        }

        static string WeatherWords()
        {
            var w = WeatherSystem.Instance;
            string sky = w == null ? "" : w.IsRaining ? (GameCalendar.IsWinterLike ? "kar yağıyor" : "yağmur yağıyor") : w.IsSnowyDay ? "karlı" : "açık";
            string phase;
            switch (GameCalendar.Phase)
            {
                case DayPhase.Dawn: phase = "şafak"; break;
                case DayPhase.Day: phase = "gündüz"; break;
                case DayPhase.Dusk: phase = "alacakaranlık"; break;
                default: phase = "gece"; break;
            }
            return string.IsNullOrEmpty(sky) ? phase : $"{phase}, {sky}";
        }

        void DrawSettings(int id)
        {
            GUILayout.Label($"Parlaklık: %{Mathf.RoundToInt(LightingOverlay.Brightness * 100f)}");
            float b = GUILayout.HorizontalSlider(LightingOverlay.Brightness, 0f, 1f);
            if (!Mathf.Approximately(b, LightingOverlay.Brightness)) LightingOverlay.Brightness = Mathf.Round(b * 20f) / 20f;
            if (GUILayout.Button("Parlaklık %100")) LightingOverlay.Brightness = 1f;
            if (MercyBeing.AnyFighting) GUILayout.Label("Savaş sürüyor: oyun durmuyor.");
            if (GameModeManager.IsDeveloperMode)
            {
                GUILayout.Space(6f);
                bool hide = FogOfWar.HiddenByDeveloper;
                bool next = GUILayout.Toggle(hide, " Savaş sisini gizle (geliştirici)");
                if (next != hide) FogOfWar.HiddenByDeveloper = next;
            }
            GUILayout.Space(6f);
            GUILayout.Label("Hız: 1 / 2 / 3 · Duraklat: Boşluk · İnşa: B");
            if (GUILayout.Button("Kapat")) SetSettings(false);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }
    }
}
