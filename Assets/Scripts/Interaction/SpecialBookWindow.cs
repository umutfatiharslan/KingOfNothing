using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Special;
using KingOfNothing.Utilities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The book of a character or place from outside the kingdom (Smiling Knight, Oldest Tale, Mercy of the God, a
    /// Stray Warrior camp, a jar, a ruin): a left click on it opens it and the game pauses; its buttons give the
    /// orders it allows (duel, invite, break...). The Oldest Tale opens only when a villager stands next to it.
    /// </summary>
    public class SpecialBookWindow : MonoBehaviour
    {
        const int WindowId = 0x53424B;
        static SpecialBookWindow instance;
        IBookSubject shown;
        Rect rect = new Rect(0f, 0f, 420f, 10f);
        Vector2 scroll;
        string note;
        float noteUntil;
        Camera cam;

        public static bool IsOpen => instance != null && instance.shown != null;

        public static SpecialBookWindow Ensure()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<SpecialBookWindow>();
            if (instance == null) instance = new GameObject("Special Book").AddComponent<SpecialBookWindow>();
            return instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public static void Open(IBookSubject s)
        {
            var w = Ensure();
            if (s == null) return;
            if (s.NeedsVisitor && !VisitorNear(s))
            {
                w.note = "Kıpırdamıyor. Kitabı açmak için bir köylü yanına gitmeli.";
                w.noteUntil = Time.unscaledTime + 3f;
                return;
            }
            w.shown = s;
            w.scroll = Vector2.zero;
            w.rect = new Rect((Screen.width - 420f) * 0.5f, Mathf.Max(20f, Screen.height * 0.18f), 420f, 10f);
            s.OnBookOpened();
            TimeControl.OpenReading(w);
        }

        static bool VisitorNear(IBookSubject s)
        {
            foreach (var v in Villager.All)
                if (v != null && v.IsAlive && (v.GroundPoint - s.BookAnchor).sqrMagnitude <= 4f) return true;
            return false;
        }

        void Close()
        {
            shown = null;
            TimeControl.CloseReading(this);
        }

        void OnDestroy() => TimeControl.CloseReading(this);

        void Update()
        {
            if (shown != null)
            {
                if (shown is UnityEngine.Object o && o == null) Close();
                else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (BuildMenuController.CapturesMouse || ObjectCommandController.CapturesMouse || NewGameFlow.IsOpen) return;
            Vector2 screen = mouse.position.ReadValue();
            if (ScreenUi.IsPointerOver(screen)) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
            Vector2 world = cam.ScreenToWorldPoint(screen);
            var s = BookSubjects.At(world);
            if (s != null) Open(s);
        }

        void OnGUI()
        {
            if (shown == null)
            {
                if (note != null && Time.unscaledTime < noteUntil)
                {
                    var r = new Rect((Screen.width - 420f) * 0.5f, 60f, 420f, 30f);
                    GUI.Box(r, GUIContent.none, PaperUi.PaperWindow);
                    GUI.Label(new Rect(r.x + 10f, r.y + 5f, r.width - 20f, 22f), note, PaperUi.InkItalic);
                }
                return;
            }
            GUI.depth = -40;
            rect = GUILayout.Window(WindowId, rect, Draw, shown.BookTitle, PaperUi.PaperWindow, GUILayout.Width(420f));
            ScreenUi.Block(rect);
        }

        void Draw(int id)
        {
            var s = shown;
            if (s == null) return;
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            var pic = GUILayoutUtility.GetRect(72f, 72f, GUILayout.Width(72f), GUILayout.Height(72f));
            PaperUi.Fill(pic, PaperUi.PaperDark);
            CharacterWindows.DrawPlaceholder(new Rect(pic.x + 6f, pic.y + 6f, pic.width - 12f, pic.height - 12f), s.BookPicture,
                s is ILowBookPriority low ? low.BookSprite : null);
            GUILayout.BeginVertical();
            GUILayout.Label(s.BookTitle, PaperUi.InkTitle);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.MaxHeight(280f));
            foreach (var line in s.BookLines()) GUILayout.Label(line, PaperUi.Ink);
            GUILayout.EndScrollView();
            GUILayout.Space(6f);
            Action run = null;
            foreach (var (label, action) in s.BookActions())
                if (GUILayout.Button(label, PaperUi.Button)) run = action;
            if (GUILayout.Button("Kapat", PaperUi.Button)) Close();
            GUI.DragWindow(new Rect(0f, 0f, 10000f, 24f));
            if (run != null)
            {
                Close();
                run();
            }
        }
    }
}
