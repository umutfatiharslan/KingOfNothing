using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Game;
using KingOfNothing.Utilities;
using KingOfNothing.Visuals;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Interaction
{
    /// <summary>
    /// The start of a new game (agreed flow): the player chooses the kingdom's colour (Blue, Red, Purple, Yellow or
    /// Black: villagers and buildings take that palette), then picks 3 villagers out of 6 candidates whose stats and
    /// aptitudes are shown, then the Start Letter (scroll No.1) opens. The world features are rolled from a new seed
    /// and the Event Calendar rolls its first arrivals. The game waits (paused) until the choices are made.
    /// </summary>
    public class NewGameFlow : MonoBehaviour
    {
        enum Step
        {
            None,
            Color,
            Party,
        }

        static NewGameFlow instance;
        Step step;
        PlayerColor color = PlayerColor.Blue;
        List<CharacterSave.VillagerSave> candidates = new List<CharacterSave.VillagerSave>();
        readonly List<int> chosen = new List<int>();
        StartingPartySpawner spawner;
        Vector2 scroll;

        public static bool IsOpen => instance != null && instance.step != Step.None;

        public static void Ensure()
        {
            StartingPartySpawner.NewGameRequested -= OnRequested;
            StartingPartySpawner.NewGameRequested += OnRequested;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        static void OnRequested(StartingPartySpawner sp)
        {
            if (instance == null) instance = new GameObject("New Game Flow").AddComponent<NewGameFlow>();
            instance.Begin(sp);
        }

        void Begin(StartingPartySpawner sp)
        {
            spawner = sp;
            candidates = sp.RollCandidates(sp.CandidateCount);
            chosen.Clear();
            step = Step.Color;
            TimeControl.Pause(this);
        }

        void OnDestroy() => TimeControl.Resume(this);

        void Finish()
        {
            var list = new List<CharacterSave.VillagerSave>();
            foreach (int i in chosen) list.Add(candidates[i]);
            int seed = Random.Range(1, int.MaxValue);
            step = Step.None;
            // the new world starts on the first day of Autumn at the start hour, not where the old one stopped
            GameClock.Ensure().StartNewGame();
            GameSession.BeginNew(color, seed);
            CharacterSave.RaiseNewGame();
            // The Castle stands at a new fair place every world; the villagers and the camera start at its door
            var at = StartSite.PlaceCastle(seed);
            spawner.StartNewGame(list, at);
            var camera = Camera.main != null ? Camera.main.GetComponent<KingOfNothing.CameraControl.RTSCameraController>() : null;
            if (camera != null) camera.FocusOn(at, true);
            Building.RefreshAllLooks();
            WorldFeatureGenerator.Generate(seed);
            EventCalendar.StartNew();
            FogOfWar.Reveal(Settlement.Center, 24f);
            // the camera opens on the Castle (also after everything above has run)
            KingOfNothing.Game.CastleCameraFocus.Schedule();
            TimeControl.Resume(this);
            ScrollReaderWindow.Open(1, null, null);
            CharacterSave.Save();
        }

        // ------------------------------------------------------------------ screens

        void OnGUI()
        {
            if (step == Step.None) return;
            GUI.depth = -80;
            PaperUi.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
            if (step == Step.Color) DrawColor();
            else DrawParty();
            ScreenUi.Block(new Rect(0f, 0f, Screen.width, Screen.height));
        }

        void DrawColor()
        {
            float w = 560f, h = 250f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(rect, GUIContent.none, PaperUi.PaperWindow);
            GUILayout.BeginArea(new Rect(rect.x + 20f, rect.y + 16f, rect.width - 40f, rect.height - 32f));
            GUILayout.Label("Krallığının rengini seç", PaperUi.InkTitle);
            GUILayout.Label("Köylülerin ve binaların bu renkte olacak. Rakip krallıklar daha sonra gelecek.", PaperUi.InkItalic);
            GUILayout.Space(14f);
            GUILayout.BeginHorizontal();
            foreach (var c in PlayerColors.All)
            {
                var r = GUILayoutUtility.GetRect(96f, 96f, GUILayout.Width(96f), GUILayout.Height(96f));
                PaperUi.Fill(r, c == color ? PaperUi.InkColor : PaperUi.PaperDark);
                var inner = new Rect(r.x + 4f, r.y + 4f, r.width - 8f, r.height - 30f);
                PaperUi.Fill(inner, PlayerColors.Swatch(c));
                GUI.Label(new Rect(r.x, r.yMax - 24f, r.width, 22f), PlayerColors.Name(c), c == color ? WhiteCentered : PaperUi.InkBold);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) color = c;
            }
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Devam", PaperUi.Button, GUILayout.Width(140f), GUILayout.Height(30f))) step = Step.Party;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static GUIStyle whiteCentered;
        static GUIStyle WhiteCentered
        {
            get
            {
                if (whiteCentered == null)
                {
                    whiteCentered = new GUIStyle(PaperUi.InkBold) { alignment = TextAnchor.MiddleCenter };
                    KingOfNothing.Utilities.UiText.Fix(whiteCentered);
                    whiteCentered.normal.textColor = PaperUi.Paper;
                    KingOfNothing.Utilities.UiText.Fix(whiteCentered);
                }
                return whiteCentered;
            }
        }

        void DrawParty()
        {
            float w = Mathf.Min(1040f, Screen.width - 40f), h = Mathf.Min(640f, Screen.height - 40f);
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(rect, GUIContent.none, PaperUi.PaperWindow);
            GUILayout.BeginArea(new Rect(rect.x + 18f, rect.y + 14f, rect.width - 36f, rect.height - 28f));
            GUILayout.Label("Yanına alacağın üç köylüyü seç", PaperUi.InkTitle);
            GUILayout.Label($"Seçilen: {chosen.Count} / {spawner.PartySize}. Yatkın oldukları işler + ile işaretli.", PaperUi.InkItalic);
            GUILayout.Space(6f);
            scroll = GUILayout.BeginScrollView(scroll);
            int perRow = w > 900f ? 3 : 2;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                DrawCandidate(i, (w - 60f) / perRow);
                if (i % perRow == perRow - 1 || i == candidates.Count - 1) GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Geri", PaperUi.Button, GUILayout.Width(110f), GUILayout.Height(30f))) step = Step.Color;
            GUILayout.FlexibleSpace();
            GUI.enabled = chosen.Count == spawner.PartySize;
            if (GUILayout.Button("Krallığı Kur", PaperUi.Button, GUILayout.Width(160f), GUILayout.Height(30f))) Finish();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawCandidate(int index, float width)
        {
            var c = candidates[index];
            bool picked = chosen.Contains(index);
            GUILayout.BeginVertical(PaperUi.CardWindow, GUILayout.Width(width));
            GUILayout.Label($"{c.name} · {c.age} yaşında", PaperUi.InkBold);
            var values = new Dictionary<StatType, int>();
            foreach (var p in c.stats) if (p != null) values[p.type] = p.level;
            StatList(values, c.aptitudes);
            GUILayout.Space(4f);
            string label = picked ? "Seçildi ✓" : "Seç";
            if (GUILayout.Button(label, PaperUi.Button, GUILayout.Height(26f)))
            {
                if (picked) chosen.Remove(index);
                else if (chosen.Count < spawner.PartySize) chosen.Add(index);
            }
            GUILayout.EndVertical();
        }

        /// <summary>All stats in one ordered list (Stat Table order), aptitudes marked with "+".</summary>
        static void StatList(Dictionary<StatType, int> values, List<StatType> aptitudes)
        {
            foreach (var s in StatInfo.All)
            {
                if (s == StatType.Healing || s == StatType.MusicMastery) continue;
                values.TryGetValue(s, out int v);
                bool apt = aptitudes != null && aptitudes.Contains(s);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{StatInfo.Name(s)}{(apt ? " +" : "")}", PaperUi.InkSmall);
                GUILayout.FlexibleSpace();
                GUILayout.Label(v.ToString(), PaperUi.InkSmall, GUILayout.Width(24f));
                GUILayout.EndHorizontal();
            }
        }
    }
}
