using System;
using System.Collections.Generic;
using System.Text;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.World.Buildings;
using UnityEngine;

namespace KingOfNothing.Goblins
{
    /// <summary>
    /// The Gruk language (Goblinler 7.2): a consistent cipher (the same word always becomes the same Gruk word). 24 core
    /// words; every other word becomes a fixed 2-3 syllable Gruk string derived from it. Cards are decoded in layers:
    /// nothing (only numbers, badges, level and exclamations are readable), one Gruk scroll (name band, type line,
    /// about a third of the words), two (two thirds), three (everything).
    /// </summary>
    public static class GrukCipher
    {
        static readonly Dictionary<string, string> Core = new Dictionary<string, string>
        {
            { "ben", "gruk" }, { "goblin", "gruk" }, { "sen", "grok" }, { "insan", "grok" }, { "kardeş", "gruk-gruk" }, { "grup", "gruk-gruk" },
            { "ana", "ma-ma" }, { "vur", "brak" }, { "vurur", "brak" }, { "kır", "brak" }, { "öldür", "brak-brak" }, { "ye", "ukk" }, { "aç", "ukk" },
            { "ateş", "zag" }, { "patlama", "bum" }, { "patlar", "bum" }, { "ev", "gnar" }, { "bina", "gnar" }, { "oba", "gnar" }, { "karanlık", "krr" },
            { "gece", "krr" }, { "güzel", "hrm" }, { "iyi", "hrm" }, { "korku", "skrit" }, { "kâğıt", "dorr" }, { "ferman", "dorr" }, { "zincir", "zink" },
            { "fitil", "tiss" }, { "taş", "dum" }, { "kalın", "dum" }, { "can", "ruk" }, { "hız", "tak-tak" }, { "zırh", "krang" }, { "şef", "ma" },
            { "kral", "ma-ma-ma" }, { "yok", "hiç-gruk" }, { "ölü", "hiç-gruk" }, { "çok", "çok" },
        };

        static readonly string[] Onsets = { "gr", "br", "kr", "z", "sk", "t", "gn", "dr", "r", "b", "g", "k", "u" };
        static readonly string[] Vowels = { "a", "u", "o", "a", "u" };
        static readonly string[] Codas = { "k", "g", "r", "z", "kk", "rr", "t", "" };

        static int Hash(string s)
        {
            unchecked
            {
                int h = 23;
                foreach (char c in s) h = h * 31 + c;
                return h & 0x7fffffff;
            }
        }

        /// <summary>The Gruk word of a human word (always the same).</summary>
        public static string Word(string human)
        {
            if (string.IsNullOrEmpty(human)) return human;
            string lower = human.ToLowerInvariant();
            if (Core.TryGetValue(lower, out var known)) return MatchCase(human, known);
            int h = Hash(lower);
            int syllables = lower.Length > 6 ? 3 : 2;
            var sb = new StringBuilder();
            for (int i = 0; i < syllables; i++)
            {
                sb.Append(Onsets[(h >> (i * 4)) % Onsets.Length]);
                sb.Append(Vowels[(h >> (i * 3 + 1)) % Vowels.Length]);
                if (i == syllables - 1) sb.Append(Codas[(h >> 7) % Codas.Length]);
            }
            return MatchCase(human, sb.ToString());
        }

        static string MatchCase(string model, string word)
        {
            if (string.IsNullOrEmpty(word)) return word;
            if (model.ToUpperInvariant() == model && model.Length > 1) return word.ToUpperInvariant();
            if (char.IsUpper(model[0])) return char.ToUpperInvariant(word[0]) + word.Substring(1);
            return word;
        }

        /// <summary>
        /// A sentence as the village can read it now: each word is human or Gruk by a fixed rule per word (the share of
        /// human words grows with the decoding layer). Punctuation and numbers stay.
        /// </summary>
        public static string Render(string sentence, float humanShare)
        {
            if (string.IsNullOrEmpty(sentence)) return sentence;
            if (humanShare >= 0.999f) return sentence;
            var sb = new StringBuilder();
            var word = new StringBuilder();
            foreach (char c in sentence)
            {
                if (char.IsLetter(c) || c == '-' || c == '\'')
                {
                    word.Append(c);
                    continue;
                }
                Flush(sb, word, humanShare);
                sb.Append(c);
            }
            Flush(sb, word, humanShare);
            return sb.ToString();
        }

        static void Flush(StringBuilder sb, StringBuilder word, float humanShare)
        {
            if (word.Length == 0) return;
            string w = word.ToString();
            word.Clear();
            bool human = (Hash(w.ToLowerInvariant()) % 100) < humanShare * 100f;
            sb.Append(human ? w : Word(w));
        }

        static readonly string[] NameStarts = { "Br", "Gr", "Kr", "Zag", "Uk", "Gn", "Ruk", "Bum", "Sk", "Dr", "Tak", "Gor", "Mag" };
        static readonly string[] NameEnds = { "akk", "ok", "arl", "ra", "zag", "ruk", "uk", "agg", "orr", "ash", "ug" };

        public static string NewName(GoblinType type)
        {
            if (type == GoblinType.LastJudgement) return "Son Yargı";
            if (type == GoblinType.Mother) return "Ana";
            return NameStarts[Dice.Range(0, NameStarts.Length - 1)] + NameEnds[Dice.Range(0, NameEnds.Length - 1)];
        }

        /// <summary>The name shown when the goblin is pointed at (the card's name band).</summary>
        public static string CardName(Goblin g)
        {
            if (g == null) return "";
            int layer = GoblinKnowledge.ShownLayer;
            string title = g.Type == GoblinType.CampChief ? "Oba Başı" : g.Type == GoblinType.GreatChief ? "Büyük Şef" : null;
            if (title == null) return g.GoblinName;
            return layer >= 1 ? $"{title} {g.GoblinName}" : $"{Word(title.Split(' ')[0])} {g.GoblinName}";
        }

        /// <summary>The type line of the card (human from the first Gruk scroll on).</summary>
        public static string TypeLine(Goblin g) => g == null ? "" : GoblinKnowledge.ShownLayer >= 1 ? g.Block.typeName : Render(g.Block.typeName, 0f);

        /// <summary>Up to three short odd lines of the goblin's journal (hints of its type, level and Gifts).</summary>
        public static List<string> Journal(Goblin g)
        {
            var lines = new List<string>();
            if (g == null) return lines;
            switch (g.Type)
            {
                case GoblinType.Normal: lines.Add("Gruk vurur. Gruk yine vurur. Yumruk taştan sert."); break;
                case GoblinType.Torch: lines.Add("Zag sever. Ev yanar, gruk güler."); break;
                case GoblinType.Dynamite: lines.Add("Tiss... tiss... bum! Gruk uzaktan sever."); break;
                case GoblinType.TNT: lines.Add("Gruk bum olur. Gruk kalkar. Gruk yine bum."); break;
                case GoblinType.Baby: lines.Add("Gruk küçük. Gruk ma-ma."); break;
                case GoblinType.HalfTransformed: lines.Add("Adım vardı... gruk. Ellerim taş taşır, kalbim değil."); break;
                case GoblinType.CampChief: lines.Add("Ma ben. Kardeşler dinler. Gnar benim."); break;
                case GoblinType.GreatChief: lines.Add("Ma ben, büyük ma. Çok gnar, çok gruk-gruk."); break;
                case GoblinType.ChainGuard: lines.Add("Zink kopmaz. Biz dört, o bir."); break;
                case GoblinType.Mother: lines.Add("Ukk. Ukk. Bütün ruk ma-ma'nın."); break;
                case GoblinType.LastJudgement:
                    var lj = g.GetComponent<LastJudgement>();
                    lines.Add(lj != null && lj.Awakened ? "Enough... I have endured... more than enough... I ask you to forgive me, O Oldest Tale..." : "Dorr ağır. Zink ağır. Ma-ma-ma yürür.");
                    break;
            }
            if (g.MotherChild) lines.Add("Ma-ma çağırır. Gruk gider.");
            else if (g.Level > 0) lines.Add(g.Level >= 5 ? "Gruk çok kış gördü." : g.Level >= 3 ? "Gruk kışı bilir." : "Gruk genç, kan sıcak.");
            if (g.Carried.Count > 0 && lines.Count < 3)
            {
                var gift = g.Carried[0];
                var info = Gifts.Info(gift);
                if (info != null) lines.Add(GoblinKnowledge.ShowsGift(gift) ? info.Card : "Gruk grok. Gruk.");
            }
            float share = GoblinKnowledge.ShownHumanShare;
            for (int i = 0; i < lines.Count; i++)
            {
                // the Last Judgement's words are never translated; the half-transformed keep some human words
                if (g.Type == GoblinType.LastJudgement) continue;
                float s = g.Type == GoblinType.HalfTransformed ? Mathf.Max(share, 0.5f) : share;
                lines[i] = Render(lines[i], s);
            }
            return lines;
        }
    }

    /// <summary>
    /// What the village knows about goblins: the Gruk scrolls read (No.10 Dictionary, No.11 Hierarchy, No.12 Last King)
    /// open the decoding layers for the whole village; a Gift is learned from its scroll (No.42-73) or by killing ten
    /// of its carriers (the village counts, the game never says how many).
    /// </summary>
    public static class GoblinKnowledge
    {
        [Serializable]
        class State
        {
            public List<int> grukScrolls = new List<int>();
            public List<int> learned = new List<int>();
            public List<int> killGifts = new List<int>();
            public List<int> killCounts = new List<int>();
            public List<int> seenTypes = new List<int>();
        }

        static State st = new State();
        static bool hooked;
        public static event Action Changed;

        public static int Layer => Mathf.Clamp(st.grukScrolls.Count, 0, 3);
        public static float HumanShare => Layer == 0 ? 0f : Layer == 1 ? 0.34f : Layer == 2 ? 0.67f : 1f;
        public static bool Knows(Gift g) => st.learned.Contains((int)g);
        public static IEnumerable<Gift> Learned { get { foreach (var g in st.learned) yield return (Gift)g; } }
        public static bool HasSeen(GoblinType t) => st.seenTypes.Contains((int)t);

        // What the screens show. Developer mode reads everything (names, types, journals, Gifts) without changing
        // what the village knows: the scrolls and the kills still teach as before, and normal mode hides it again.
        public static bool Revealed => KingOfNothing.Core.GameModeManager.IsDeveloperMode;
        public static int ShownLayer => Revealed ? 3 : Layer;
        public static float ShownHumanShare => Revealed ? 1f : HumanShare;
        public static bool ShowsGift(Gift g) => Revealed || Knows(g);
        public static bool ShowsType(GoblinType t) => Revealed || HasSeen(t);

        public static void Ensure()
        {
            if (hooked) return;
            hooked = true;
            CharacterSave.Saving += data => data.Set("goblinKnowledge", JsonUtility.ToJson(st));
            CharacterSave.Loaded += data =>
            {
                var json = data.Get("goblinKnowledge");
                st = string.IsNullOrEmpty(json) ? new State() : JsonUtility.FromJson<State>(json) ?? new State();
                Changed?.Invoke();
            };
            CharacterSave.NewGameStarted += () =>
            {
                st = new State();
                Changed?.Invoke();
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            st = new State();
            hooked = false;
            Changed = null;
        }

        /// <summary>A scroll was read: a Gruk scroll opens a layer, a Gift scroll teaches its Gift.</summary>
        public static void ReadScroll(int number)
        {
            if ((number == 10 || number == 11 || number == 12) && !st.grukScrolls.Contains(number)) st.grukScrolls.Add(number);
            var gift = Gifts.ByScroll(number);
            if (number >= 42 && number <= 73 && gift != Gift.None) Learn(gift);
            Changed?.Invoke();
        }

        public static void Learn(Gift g)
        {
            if (g == Gift.None || st.learned.Contains((int)g)) return;
            st.learned.Add((int)g);
            Changed?.Invoke();
        }

        public static void Seen(GoblinType t)
        {
            if (!st.seenTypes.Contains((int)t)) st.seenTypes.Add((int)t);
        }

        /// <summary>A carrier died: after ten carriers of a Gift the village knows it.</summary>
        public static void CountKill(Goblin g)
        {
            if (g == null) return;
            Seen(g.Type);
            foreach (var gift in g.Carried)
            {
                int i = st.killGifts.IndexOf((int)gift);
                if (i < 0)
                {
                    st.killGifts.Add((int)gift);
                    st.killCounts.Add(0);
                    i = st.killGifts.Count - 1;
                }
                st.killCounts[i]++;
                if (st.killCounts[i] >= 10) Learn(gift);
            }
        }
    }

    /// <summary>Cards of dead goblins stay readable for one game hour (where they fell).</summary>
    public static class GoblinCards
    {
        public sealed class DeadCard
        {
            public GoblinSave Data;
            public Vector2 Where;
            public float DiedAt;
            public string Name, TypeName;
            public List<Gift> Gifts = new List<Gift>();
            public List<string> Journal = new List<string>();
            public int Armor, Hit;
            public float Range, Interval;
            public GoblinType Type;
            public string Camp;
        }

        static readonly List<DeadCard> dead = new List<DeadCard>();

        public static IReadOnlyList<DeadCard> Dead
        {
            get
            {
                float hours = GoblinSettings.Current.deadCardHours;
                dead.RemoveAll(d => GameClock.Now - d.DiedAt > hours);
                return dead;
            }
        }

        public static void Remember(Goblin g)
        {
            if (g == null) return;
            var card = new DeadCard
            {
                Data = g.Capture(), Where = g.GroundPoint, DiedAt = GameClock.Now, Name = GrukCipher.CardName(g), TypeName = GrukCipher.TypeLine(g),
                Journal = GrukCipher.Journal(g), Armor = g.ArmorClass, Hit = g.HitBonus, Range = g.Range > 0f ? g.Range : g.Reach, Interval = g.Interval,
                Type = g.Type, Camp = CampLine(g),
            };
            card.Gifts.AddRange(g.Carried);
            dead.Add(card);
            if (dead.Count > 40) dead.RemoveAt(0);
        }

        /// <summary>The group / camp line of the card ("Kara Tepe Obası"), Gruk until decoded.</summary>
        public static string CampLine(Goblin g)
        {
            string line;
            var camp = g.Camp >= 0 ? GoblinCamps.Get(g.Camp) : null;
            if (camp != null) line = camp.FullName;
            else if (g.MotherChild || g.Type == GoblinType.Mother) line = "Kızıl Göl";
            else if (g.Type == GoblinType.LastJudgement || g.Type == GoblinType.ChainGuard) line = "Zincirli Kafile";
            else line = "Başıboş Sürü";
            return GoblinKnowledge.ShownLayer >= 1 ? line : GrukCipher.Render(line, 0f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => dead.Clear();
    }
}
