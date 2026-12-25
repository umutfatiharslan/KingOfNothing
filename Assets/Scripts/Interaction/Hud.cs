using KingOfNothing.Core;
using KingOfNothing.Special;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The top of the screen: date and clock ("Kış, Gün 4 · 2. Yıl", 14:30), the part of the day, game speed (x1, x2,
    /// x10, x24; keys 1 / 2 / 3 / 4; Space pauses), the Archive and the settings (brightness; in Developer mode the fog of war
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
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) TimeControl.SetSpeed(3);
            // Space pauses (a reading screen closes with Space itself: that press does not pause)
            bool reading = TimeControl.IsReading;
            if (kb.spaceKey.wasPressedThisFrame && !reading && !wasReading) TimeControl.TogglePlayerPause();
            wasReading = reading;
            if (settingsOpen && kb.escapeKey.wasPressedThisFrame) SetSettings(false);
            // The settings window does not hold the game any more (switching the developer fog on and off there left
            // the game standing still): the player pauses with Space / the pause button when he wants.
            if (TimeControl.IsPausedBy(this)) TimeControl.Resume(this);
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var p = mouse.position.ReadValue();
                var gui = new Vector2(p.x, Screen.height - p.y);
                if (archiveButton.Contains(gui)) ArchiveWindow.Toggle();
                else if (settingsButton.Contains(gui)) SetSettings(!settingsOpen);
            }
        }

        Rect archiveButton, settingsButton;

        void SetSettings(bool open)
        {
            settingsOpen = open;
            if (!open) TimeControl.Resume(this);
            settingsRect = new Rect(Screen.width - 340f, 96f, 320f, 10f);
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
            float w = 580f;
            // centred, but never under the resource bar on the left (narrow screens)
            var r = new Rect(Mathf.Max((Screen.width - w) * 0.5f, BuildMenuController.ResourceBarRight + 8f), 6f, w, 40f);
            // too narrow for one row (the Archive and Settings buttons are at the top right): a second row
            if (r.xMax > Screen.width - 228f) r = new Rect(Screen.width - w - 10f, 48f, w, 40f);
            GUI.Box(r, GUIContent.none, bar);
            GUI.Label(new Rect(r.x + 10f, r.y + 2f, 230f, 20f), GameCalendar.DateText, label);
            GUI.Label(new Rect(r.x + 10f, r.y + 20f, 230f, 18f), $"{GameCalendar.ClockText} · {Tr.Phase(GameCalendar.Phase).ToLowerInvariant()}", small);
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
            // drawn here, pressed in Update (the Input System's press): an IMGUI button at the screen's edge could lose
            // its press when other scripts' controls changed between the press and the release
            archiveButton = new Rect(right.x, right.y, 100f, 30f);
            settingsButton = new Rect(right.x + 106f, right.y, 100f, 30f);
            GUI.Box(archiveButton, ArchiveWindow.IsOpen ? "Arşiv ✓" : "Arşiv", GUI.skin.button);
            GUI.Box(settingsButton, settingsOpen ? "Ayarlar ✓" : "Ayarlar", GUI.skin.button);
            ScreenUi.Block(right);
            if (TimeControl.IsPaused && !TimeControl.IsHeld)
            {
                var p = new Rect((Screen.width - 160f) * 0.5f, r.yMax + 4f, 160f, 24f);
                GUI.Box(p, TimeControl.IsGameOver ? "Krallık düştü" : "Duraklatıldı");
            }
            if (settingsOpen)
            {
                settingsRect = GUILayout.Window(SettingsId, settingsRect, DrawSettings, "Ayarlar", UiStyle.Window, GUILayout.Width(320f));
                ScreenUi.Block(settingsRect);
            }
        }

        void DrawSettings(int id)
        {
            GUILayout.Label($"Parlaklık: %{Mathf.RoundToInt(ScreenBrightness.Brightness * 100f)}");
            float b = GUILayout.HorizontalSlider(ScreenBrightness.Brightness, 0f, 1f);
            if (!Mathf.Approximately(b, ScreenBrightness.Brightness)) ScreenBrightness.Brightness = Mathf.Round(b * 20f) / 20f;
            if (GUILayout.Button("Parlaklık %100")) ScreenBrightness.Brightness = 1f;
            if (GameModeManager.IsDeveloperMode)
            {
                GUILayout.Space(6f);
                bool hide = FogOfWar.HiddenByDeveloper;
                bool next = GUILayout.Toggle(hide, " Savaş sisini gizle (geliştirici)");
                if (next != hide) FogOfWar.HiddenByDeveloper = next;
            }
            GUILayout.Space(6f);
            GUILayout.Label("Hız: 1 / 2 / 3 / 4 · Duraklat: Boşluk · İnşa: B");
            if (GUILayout.Button("Kapat")) SetSettings(false);
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
        }
    }
}
