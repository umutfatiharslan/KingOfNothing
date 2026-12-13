using System;
using System.Collections.Generic;
using KingOfNothing.Visuals;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>What a villager's speech bubble shows: one short face (kaomoji), never words.</summary>
    public enum Feel
    {
        Happy,
        Sad,
        Grief,
        Annoyed,
        Surprised,
        Confused,
        Pain,
        Determined,
        Sleepy,
        Hungry,
        Tired,
        Idea,
        Money,
        Love,
        Music,
        Cold,
        Hot,
    }

    /// <summary>The faces of one feeling (one is picked at random).</summary>
    [Serializable]
    public class FaceSet
    {
        public Feel feel;
        [Tooltip("Short faces, picked at random. Keep them short (no long ones like table flips).")]
        public string[] faces;
        [TextArea, Tooltip("When it is shown (for the designer; the game decides in code).")]
        public string when;
    }

    /// <summary>
    /// Speech bubble faces and the table of when they are shown. The faces come from CharacterSettings.faces;
    /// an empty list uses the defaults below.
    ///
    /// Conditions (chance per event; a villager shows at most one bubble every bubbleCooldown seconds, never in
    /// combat, at most five on screen):
    ///   Confused   (・_・?)  an order he cannot carry out, a place he cannot reach, a strange thing (always / 50%)
    ///   Surprised  (⊙_⊙)   fire nearby, a scroll found, something new seen (40%)
    ///   Annoyed    (¬_¬)   a bad bargain, a refused deal, a full inventory (30-50%)
    ///   Sad        (._.)   mood low, every half hour or so (8%)
    ///   Grief      (T_T)   someone close died nearby (50%)
    ///   Pain       (>_<)   health under a quarter (8%)
    ///   Cold       (>_<)   starts shivering or freezing (30%)
    ///   Hot        (-_-;)  starts sweltering (30%)
    ///   Hungry     (-_-)   empty belly, or asking for food (8-30%)
    ///   Tired      (=_=)   working while worn out (5%)
    ///   Sleepy     Zzz     asleep in the open (10%)
    ///   Determined (ง'̀-'́)ง  training, called to arms, a knight's duel nearby (40-50%)
    ///   Happy      (^_^)   work done, a harvest, a good place, mood high (30-60%)
    ///   Idea       (o_o)!  a scroll read, something learned, a flower understood (50-80%)
    ///   Money      ($_$)   gold received or paid (40-100%)
    ///   Love       (^.^)   a kind moment, a bone found of someone dear (50%)
    ///   Music      ♪(^_^)  Ozan plays nearby (10%)
    /// </summary>
    public static class Faces
    {
        static readonly FaceSet[] Defaults =
        {
            new FaceSet { feel = Feel.Happy, faces = new[] { "(^_^)", "(^o^)", "(^-^)" } },
            new FaceSet { feel = Feel.Sad, faces = new[] { "(._.)", "(-_-)", "(._. )" } },
            new FaceSet { feel = Feel.Grief, faces = new[] { "(T_T)", "(;_;)" } },
            new FaceSet { feel = Feel.Annoyed, faces = new[] { "(¬_¬)", "(-_-)", "(>.<)" } },
            new FaceSet { feel = Feel.Surprised, faces = new[] { "(⊙_⊙)", "(O_O)", "(o_o)" } },
            new FaceSet { feel = Feel.Confused, faces = new[] { "(・_・?)", "(?_?)", "(o_O)" } },
            new FaceSet { feel = Feel.Pain, faces = new[] { "(>_<)", "(x_x)" } },
            new FaceSet { feel = Feel.Determined, faces = new[] { "(ง'̀-'́)ง", "(•̀_•́)", "(>_>)" } },
            new FaceSet { feel = Feel.Sleepy, faces = new[] { "Zzz", "(-_-) zz" } },
            new FaceSet { feel = Feel.Hungry, faces = new[] { "(-_-)", "(._.)~" } },
            new FaceSet { feel = Feel.Tired, faces = new[] { "(=_=)", "(-_-;)" } },
            new FaceSet { feel = Feel.Idea, faces = new[] { "(o_o)!", "(°o°)", "(._.)!" } },
            new FaceSet { feel = Feel.Money, faces = new[] { "($_$)" } },
            new FaceSet { feel = Feel.Love, faces = new[] { "(^.^)", "(*^_^*)" } },
            new FaceSet { feel = Feel.Music, faces = new[] { "♪(^_^)", "(^o^)♪" } },
            new FaceSet { feel = Feel.Cold, faces = new[] { "(>_<)", "(>﹏<)" } },
            new FaceSet { feel = Feel.Hot, faces = new[] { "(-_-;)", "(=_=;)" } },
        };

        /// <summary>One face of the feeling (settings first, then the defaults).</summary>
        public static string Pick(Feel feel)
        {
            var list = CharacterSettings.Current != null ? CharacterSettings.Current.faces : null;
            if (list != null)
                foreach (var set in list)
                    if (set != null && set.feel == feel && set.faces != null && set.faces.Length > 0)
                        return set.faces[UnityEngine.Random.Range(0, set.faces.Length)];
            foreach (var set in Defaults)
                if (set.feel == feel) return set.faces[UnityEngine.Random.Range(0, set.faces.Length)];
            return "(._.)";
        }

        /// <summary>The default table (the asset builder copies it into the settings).</summary>
        public static List<FaceSet> DefaultTable()
        {
            var list = new List<FaceSet>();
            foreach (var d in Defaults) list.Add(new FaceSet { feel = d.feel, faces = (string[])d.faces.Clone() });
            return list;
        }

        /// <summary>The old symbol ids (callers that still pass a symbol) as feelings.</summary>
        public static Feel FromSymbol(string id)
        {
            switch (id)
            {
                case PH.SymQuestion: return Feel.Confused;
                case PH.SymAlert: return Feel.Surprised;
                case PH.SymAngry: return Feel.Annoyed;
                case PH.SymCross: return Feel.Annoyed;
                case PH.SymCloud: return Feel.Sad;
                case PH.SymBrokenHeart: return Feel.Grief;
                case PH.SymSwords: return Feel.Determined;
                case PH.SymZzz: return Feel.Sleepy;
                case PH.SymSnow: return Feel.Cold;
                case PH.SymSun: return Feel.Hot;
                case PH.SymRain: return Feel.Sad;
                case PH.SymBulb:
                case PH.SymBook:
                case PH.SymPen: return Feel.Idea;
                case PH.SymCoin: return Feel.Money;
                case PH.SymHeart: return Feel.Love;
                case PH.SymNote: return Feel.Music;
                case PH.SymStar:
                case PH.SymUp:
                case PH.SymCheck:
                case PH.SymSmile: return Feel.Happy;
                case PH.Bread: return Feel.Hungry;
                default: return Feel.Confused;
            }
        }
    }
}
