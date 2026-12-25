using System;
using System.Collections.Generic;
using KingOfNothing.Utilities;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>The pictures inside a speech bubble (Game Assets/Speech Bubbles), chosen by the situation.</summary>
    public enum BubbleIcon
    {
        None,
        Agree,
        Angry,
        Annoyed,
        Book,
        Cloud,
        Exclamation,
        Happy,
        Heart,
        HeartBroken,
        Idea,
        LevelUp,
        Pen,
        Question,
        Star,
        Sleep,
        Sun,
        Waiting,
        Coin,
        Swords,
        /// <summary>Only the bard: one of the five notes.</summary>
        Note,
    }

    /// <summary>
    /// The speech bubble pictures (CharacterSettings): the human bubble with an icon inside, the two goblin bubbles
    /// with the "Gruk" word, the "You!" word, the bard's five notes. Filled by the asset builder; empty = the old drawn
    /// bubbles.
    /// </summary>
    [Serializable]
    public class SpeechBubbleArt
    {
        [Tooltip("Human_Speech_Bubble!: the bubble of people; an icon is drawn inside.")]
        public Sprite human;
        [Tooltip("Goblin_Speech_Bubble1 / 2: picked at random for a goblin's word.")]
        public Sprite[] goblin = new Sprite[0];
        [Tooltip("The goblin word Gruk, drawn inside a goblin bubble.")]
        public Sprite gruk;
        [Tooltip("\"You!\": the word of Silence (and of the Last Judgement when it wakes).")]
        public Sprite you;
        public Sprite agree, angry, annoyed, book, cloud, exclamation, happy, heart, heartBroken, idea, levelUp, pen, question, star, sleep, sun, waiting, coin, swords;
        [Tooltip("Note1..Note5: only the bard shows them.")]
        public Sprite[] notes = new Sprite[0];
        [Tooltip("Height of a bubble (world units).")]
        [Min(0.1f)] public float size = 0.75f;
        [Tooltip("The icon's longer side as a share of the bubble.")]
        [Range(0.2f, 0.95f)] public float iconShare = 0.5f;
        [Tooltip("A word picture (Gruk, You!) as a share of the bubble's width.")]
        [Range(0.2f, 1.5f)] public float wordShare = 0.8f;

        public bool Ready => human != null;

        public Sprite Icon(BubbleIcon icon)
        {
            switch (icon)
            {
                case BubbleIcon.Agree: return agree;
                case BubbleIcon.Angry: return angry;
                case BubbleIcon.Annoyed: return annoyed;
                case BubbleIcon.Book: return book;
                case BubbleIcon.Cloud: return cloud;
                case BubbleIcon.Exclamation: return exclamation;
                case BubbleIcon.Happy: return happy;
                case BubbleIcon.Heart: return heart;
                case BubbleIcon.HeartBroken: return heartBroken;
                case BubbleIcon.Idea: return idea;
                case BubbleIcon.LevelUp: return levelUp;
                case BubbleIcon.Pen: return pen;
                case BubbleIcon.Question: return question;
                case BubbleIcon.Star: return star;
                case BubbleIcon.Sleep: return sleep;
                case BubbleIcon.Sun: return sun;
                case BubbleIcon.Waiting: return waiting;
                case BubbleIcon.Coin: return coin;
                case BubbleIcon.Swords: return swords;
                case BubbleIcon.Note:
                    return notes != null && notes.Length > 0 ? notes[UnityEngine.Random.Range(0, notes.Length)] : null;
                default: return null;
            }
        }

        /// <summary>The icon that stands for an old symbol id (PH.Sym...).</summary>
        public static BubbleIcon ForSymbol(string placeholderId)
        {
            switch (placeholderId)
            {
                case PH.SymBook: return BubbleIcon.Book;
                case PH.SymBulb: return BubbleIcon.Idea;
                case PH.SymUp: return BubbleIcon.LevelUp;
                case PH.SymStar: return BubbleIcon.Star;
                case PH.SymPen: return BubbleIcon.Pen;
                case PH.SymSmile: return BubbleIcon.Happy;
                case PH.SymCloud: return BubbleIcon.Cloud;
                case PH.SymCheck: return BubbleIcon.Agree;
                case PH.SymZzz: return BubbleIcon.Sleep;
                case PH.SymAlert: return BubbleIcon.Exclamation;
                case PH.SymHeart: return BubbleIcon.Heart;
                case PH.SymBrokenHeart: return BubbleIcon.HeartBroken;
                case PH.SymSwords: return BubbleIcon.Swords;
                case PH.SymNote: return BubbleIcon.Note;
                case PH.SymCoin: return BubbleIcon.Coin;
                case PH.SymAngry: return BubbleIcon.Angry;
                case PH.SymQuestion: return BubbleIcon.Question;
                case PH.SymCross: return BubbleIcon.Annoyed;
                default: return BubbleIcon.None;
            }
        }
    }

    public enum BubbleStyle
    {
        /// <summary>White bubble with a thin dark frame; only a symbol or an item inside (humans never speak words).</summary>
        Human,
        /// <summary>Green bubble, white bold text: one Gruk word.</summary>
        Goblin,
        /// <summary>Poison green bubble, shaking blood-red word (Last Judgement's "You").</summary>
        LastJudgement,
        /// <summary>Human bubble with broken words (Silence of the Mercy of the God).</summary>
        Silence,
    }

    /// <summary>
    /// Speech bubbles at the upper right of the speaker, their tail pointing at his head (Köylüler 3.8): soft opening, 2.5 seconds, fading out, no sound, at most five on
    /// screen. Who may speak when (chances, 30-second rest per villager, never in combat) is decided by the caller.
    /// </summary>
    public class SpeechBubble : MonoBehaviour
    {
        public const int SortingOrder = short.MaxValue - 9;
        public const float Seconds = 2.5f;
        public const int MaxOnScreen = 5;

        static readonly List<SpeechBubble> active = new List<SpeechBubble>();

        Transform owner;
        /// <summary>Where the tail points: the upper right of the head, from the feet.</summary>
        Vector2 tip;
        float age;
        float life = Seconds;
        SpriteRenderer background, content;
        TextMesh text;
        BubbleStyle style;
        Color backgroundColor = Color.white;
        Vector3 textBase;
        Vector3? contentBase;

        public static int ActiveCount
        {
            get
            {
                active.RemoveAll(b => b == null);
                return active.Count;
            }
        }

        public static bool HasBubble(Transform who)
        {
            foreach (var b in active) if (b != null && b.owner == who) return true;
            return false;
        }

        static SpeechBubbleArt Art => KingOfNothing.Characters.CharacterSettings.Current.bubbleArt;

        /// <summary>A human bubble picture with an icon chosen by the situation (null if the pictures are missing).</summary>
        public static SpeechBubble ShowIcon(Transform owner, float headHeight, BubbleIcon icon)
        {
            var art = Art;
            if (art == null || !art.Ready) return null;
            var sprite = art.Icon(icon);
            if (sprite == null) return null;
            return ShowPicture(owner, headHeight, art.human, sprite, art.iconShare, false);
        }

        /// <summary>A bubble picture with a picture inside (an icon, an item or a word).</summary>
        static SpeechBubble ShowPicture(Transform owner, float headHeight, Sprite bubbleSprite, Sprite inside, float share, bool word)
        {
            var art = Art;
            if (bubbleSprite == null) return null;
            float size = art != null ? art.size : 0.75f;
            var bubble = Create(owner, headHeight, BubbleStyle.Human, 0f);
            if (bubble == null) return null;
            // the drawn bubble picture instead of the plain shape; its tail is the lower left corner of the picture
            bubble.background.sprite = bubbleSprite;
            bubble.backgroundColor = Color.white;
            bubble.background.color = Color.white;
            float bh = Mathf.Max(0.0001f, bubbleSprite.bounds.size.y);
            float k = size / bh;
            bubble.background.transform.localScale = new Vector3(k, k, 1f);
            var center = PictureCenter(bubbleSprite, size);
            bubble.background.transform.localPosition = center - (Vector3)(bubbleSprite.bounds.center * k);
            if (inside != null)
            {
                var go = new GameObject("Inside");
                go.transform.SetParent(bubble.transform, false);
                bubble.content = go.AddComponent<SpriteRenderer>();
                bubble.content.sprite = inside;
                bubble.content.sortingOrder = SortingOrder + 1;
                float bw = bubbleSprite.bounds.size.x * k;
                float longer = Mathf.Max(inside.bounds.size.x, inside.bounds.size.y);
                float want = word ? bw * share : size * share;
                float s = word ? want / Mathf.Max(0.0001f, inside.bounds.size.x) : want / Mathf.Max(0.0001f, longer);
                go.transform.localScale = new Vector3(s, s, 1f);
                go.transform.localPosition = center - (Vector3)(inside.bounds.center * s) + new Vector3(0f, size * 0.04f, 0f);
            }
            return bubble;
        }

        /// <summary>The middle of a bubble picture when the tip of its tail is at the origin.</summary>
        static Vector3 PictureCenter(Sprite bubbleSprite, float size)
        {
            var b = bubbleSprite.bounds.size;
            return new Vector3(size * b.x / Mathf.Max(0.0001f, b.y) * 0.5f - 0.03f, size * 0.5f, 0f);
        }

        /// <summary>The middle of the drawn bubble's body (its tail at the origin).</summary>
        static Vector3 BodyCenter(float width) => new Vector3(width * 0.5f, 0.37f, 0f);

        /// <summary>A symbol / item bubble (placeholder id of a symbol or an item; or a real item sprite).</summary>
        public static SpeechBubble ShowSymbol(Transform owner, float headHeight, string placeholderId, Sprite itemSprite = null)
        {
            // the bubble pictures: an icon for the situation, or the item's own picture
            var art = Art;
            if (art != null && art.Ready)
            {
                if (itemSprite != null) return ShowPicture(owner, headHeight, art.human, itemSprite, art.iconShare, false);
                var icon = SpeechBubbleArt.ForSymbol(placeholderId);
                if (icon != BubbleIcon.None && art.Icon(icon) != null) return ShowIcon(owner, headHeight, icon);
                var e = PlaceholderCatalog.Current.Get(placeholderId);
                if (e != null && e.HasAsset) return ShowPicture(owner, headHeight, art.human, e.sprite != null ? e.sprite : e.frames[0], art.iconShare, false);
            }
            var bubble = Create(owner, headHeight, BubbleStyle.Human, 0.62f);
            if (bubble == null) return null;
            var go = new GameObject("Symbol");
            go.transform.SetParent(bubble.transform, false);
            go.transform.localPosition = BodyCenter(0.62f);
            bubble.content = go.AddComponent<SpriteRenderer>();
            bubble.content.sortingOrder = SortingOrder + 1;
            var entry = PlaceholderCatalog.Current.Get(placeholderId);
            var sprite = itemSprite != null ? itemSprite : entry.HasAsset ? (entry.sprite != null ? entry.sprite : entry.frames[0]) : null;
            if (sprite != null)
            {
                bubble.content.sprite = sprite;
                float size = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                float s = size > 0f ? 0.3f / size : 1f;
                go.transform.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                // Placeholder symbol: its coloured square and its name under it
                bubble.content.sprite = ProceduralSprites.Square;
                bubble.content.color = entry.color;
                go.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
                var label = WorldText.Create(bubble.transform, "Symbol Label", entry.displayName, BodyCenter(0.62f) - new Vector3(0f, 0.17f, 0f), 0.02f,
                    new Color(0.15f, 0.12f, 0.1f), SortingOrder + 2, TextAnchor.MiddleCenter);
                bubble.text = label;
            }
            return bubble;
        }

        /// <summary>A villager's bubble: one short face (kaomoji) in dark ink on white.</summary>
        public static SpeechBubble ShowFace(Transform owner, float headHeight, string face)
        {
            float width = Mathf.Clamp(0.25f + 0.07f * (face != null ? face.Length : 1), 0.5f, 1.4f);
            var bubble = Create(owner, headHeight, BubbleStyle.Human, width);
            if (bubble == null) return null;
            bubble.text = WorldText.Create(bubble.transform, "Face", face, BodyCenter(width), 0.035f, new Color(0.15f, 0.12f, 0.1f),
                SortingOrder + 2, TextAnchor.MiddleCenter, FontStyle.Bold);
            bubble.textBase = bubble.text.transform.localPosition;
            return bubble;
        }

        /// <summary>A word bubble (goblins, Last Judgement, Silence).</summary>
        public static SpeechBubble ShowText(Transform owner, float headHeight, string word, BubbleStyle style)
        {
            var art = Art;
            if (art != null && art.Ready)
            {
                // goblins: one of the two goblin bubbles with Gruk in it (other words written on the goblin bubble)
                if (style == BubbleStyle.Goblin && art.goblin != null && art.goblin.Length > 0)
                {
                    var pic = art.goblin[UnityEngine.Random.Range(0, art.goblin.Length)];
                    string w = (word ?? "").ToLowerInvariant();
                    bool gruk = art.gruk != null && (w.Contains("gruk") || w.Contains("brak") || w.Contains("hrm") || w.Contains("hrr"));
                    var b = ShowPicture(owner, headHeight, pic, gruk ? art.gruk : null, art.wordShare * 0.85f, true);
                    if (b != null && !gruk)
                    {
                        b.text = WorldText.Create(b.transform, "Word", word, PictureCenter(pic, art.size), 0.035f, Color.white, SortingOrder + 2,
                            TextAnchor.MiddleCenter, FontStyle.Bold);
                        b.textBase = b.text.transform.localPosition;
                    }
                    if (b != null) return b;
                }
                // "You!": Silence, and the Last Judgement when it wakes
                if ((style == BubbleStyle.Silence || style == BubbleStyle.LastJudgement) && art.you != null &&
                    (word ?? "").Trim().TrimEnd('!').Equals("You", StringComparison.OrdinalIgnoreCase))
                {
                    var b = ShowPicture(owner, headHeight, art.human, art.you, art.wordShare, true);
                    if (b != null)
                    {
                        b.style = BubbleStyle.LastJudgement;
                        return b;
                    }
                }
            }
            float width = Mathf.Clamp(0.3f + 0.075f * (word != null ? word.Length : 1), 0.5f, 2.2f);
            var bubble = Create(owner, headHeight, style, width);
            if (bubble == null) return null;
            Color textColor = Color.white;
            if (style == BubbleStyle.LastJudgement) textColor = new Color(0.541f, 0.012f, 0.012f);
            if (style == BubbleStyle.Silence) textColor = new Color(0.12f, 0.1f, 0.09f);
            if (style == BubbleStyle.Silence) word = BreakWord(word);
            bubble.text = WorldText.Create(bubble.transform, "Word", word, BodyCenter(width), 0.04f, textColor, SortingOrder + 2,
                TextAnchor.MiddleCenter, FontStyle.Bold);
            bubble.textBase = bubble.text.transform.localPosition;
            return bubble;
        }

        static string BreakWord(string word)
        {
            if (string.IsNullOrEmpty(word)) return word;
            var sb = new System.Text.StringBuilder();
            foreach (char ch in word)
            {
                sb.Append(ch);
                if (UnityEngine.Random.value < 0.35f) sb.Append(UnityEngine.Random.value < 0.5f ? " " : "-");
            }
            return sb.ToString();
        }

        static SpeechBubble Create(Transform owner, float headHeight, BubbleStyle style, float width)
        {
            if (owner == null) return null;
            active.RemoveAll(b => b == null);
            // One bubble per owner; at most five on screen
            foreach (var b in active)
                if (b != null && b.owner == owner) Destroy(b.gameObject);
            active.RemoveAll(b => b == null || b.owner == owner);
            if (active.Count >= MaxOnScreen) return null;
            var go = new GameObject("Bubble");
            var bubble = go.AddComponent<SpeechBubble>();
            bubble.owner = owner;
            bubble.tip = TipFor(owner, headHeight);
            bubble.style = style;
            var bg = new GameObject("Background");
            bg.transform.SetParent(go.transform, false);
            bubble.background = bg.AddComponent<SpriteRenderer>();
            bubble.background.sprite = ProceduralSprites.Bubble;
            bubble.background.sortingOrder = SortingOrder;
            bg.transform.localScale = new Vector3(width, 0.62f, 1f);
            bg.transform.localPosition = new Vector3(width * 0.5f, 0f, 0f);
            switch (style)
            {
                case BubbleStyle.Goblin: bubble.backgroundColor = new Color(0.243f, 0.49f, 0.227f); break;
                case BubbleStyle.LastJudgement: bubble.backgroundColor = new Color(0.486f, 0.988f, 0f); break;
                default: bubble.backgroundColor = Color.white; break;
            }
            bubble.background.color = bubble.backgroundColor;
            active.Add(bubble);
            bubble.Place();
            go.transform.localScale = Vector3.one * 0.01f;
            return bubble;
        }

        /// <summary>The upper right of the speaker's head, from his feet (a watcher on a tower speaks from the deck).</summary>
        static Vector2 TipFor(Transform owner, float headHeight)
        {
            // every pawn, soldier and goblin of the packs is drawn about one cell tall
            if (owner.GetComponent<KingOfNothing.Goblins.Goblin>() is KingOfNothing.Goblins.Goblin goblin)
                return new Vector2(0.38f, 0.84f) * goblin.BodyScale + new Vector2(0f, goblin.PerchHeight);
            var villager = owner.GetComponent<KingOfNothing.Characters.Villager>();
            if (villager != null) return new Vector2(0.36f, 0.84f) * Mathf.Max(0.5f, villager.Identity.height);
            var body = owner.GetComponent<KingOfNothing.Units.ICombatTarget>();
            if (body == null) return new Vector2(0.36f, Mathf.Max(0.3f, headHeight - 0.5f));
            var box = body.Hitbox;
            return new Vector2(box.xMax - owner.position.x, box.yMax - owner.position.y - 0.1f);
        }

        void Place()
        {
            if (owner == null) return;
            transform.position = owner.position + (Vector3)tip;
        }

        void LateUpdate()
        {
            if (owner == null)
            {
                Destroy(gameObject);
                return;
            }
            // Real seconds, frozen while the game is paused
            if (Time.timeScale > 0f) age += Time.unscaledDeltaTime;
            Place();
            // Soft opening, then fading out
            float open = Mathf.Clamp01(age / 0.2f);
            float fade = Mathf.Clamp01((life - age) / 0.5f);
            float s = Mathf.SmoothStep(0.2f, 1f, open);
            transform.localScale = new Vector3(s, s, 1f);
            float a = fade;
            if (background != null)
            {
                var c = backgroundColor;
                c.a = a;
                background.color = c;
            }
            if (content != null)
            {
                var c = content.color;
                c.a = a;
                content.color = c;
            }
            if (text != null)
            {
                WorldText.SetAlpha(text, a);
                if (style == BubbleStyle.LastJudgement)
                    text.transform.localPosition = textBase + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.025f);
            }
            else if (content != null && style == BubbleStyle.LastJudgement)
            {
                if (contentBase == null) contentBase = content.transform.localPosition;
                content.transform.localPosition = contentBase.Value + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.02f);
            }
            if (age >= life) Destroy(gameObject);
        }

        void OnDestroy() => active.Remove(this);
    }
}
