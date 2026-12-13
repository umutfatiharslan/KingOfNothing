using System;
using System.Collections.Generic;
using UnityEngine;

namespace KingOfNothing.Special
{
    /// <summary>
    /// Something outside the kingdom that has a book of its own (the Smiling Knight, the Oldest Tale, the Mercy of the
    /// God, a Stray Warrior camp): clicking it opens its book; the game pauses while it is open.
    /// </summary>
    public interface IBookSubject
    {
        string BookTitle { get; }
        List<string> BookLines();
        /// <summary>Buttons of the book (they run with the book still open; the book closes after one is used).</summary>
        List<(string label, Action action)> BookActions();
        void OnBookOpened();
        /// <summary>Does a click at this world point open the book?</summary>
        bool BookHit(Vector2 world);
        /// <summary>Only opens when a villager stands next to it (the Oldest Tale).</summary>
        bool NeedsVisitor { get; }
        Vector2 BookAnchor { get; }
        /// <summary>Placeholder id of its picture in the book.</summary>
        string BookPicture { get; }
    }

    /// <summary>A small book (a sheep, a passer-by): opened only when no other book is under the click.</summary>
    public interface ILowBookPriority
    {
        /// <summary>Its own picture (a sprite of the map) when it has no placeholder picture.</summary>
        Sprite BookSprite { get; }
    }

    public static class BookSubjects
    {
        public static readonly List<IBookSubject> All = new List<IBookSubject>();

        public static void Add(IBookSubject s)
        {
            if (s != null && !All.Contains(s)) All.Add(s);
        }

        public static void Remove(IBookSubject s) => All.Remove(s);

        /// <summary>The subject under a world point (the fog of war hides them).</summary>
        public static IBookSubject At(Vector2 world)
        {
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var s = All[i];
                if (s == null || (s is UnityEngine.Object o && o == null))
                {
                    All.RemoveAt(i);
                    continue;
                }
                if (s is ILowBookPriority) continue;
                if (KingOfNothing.Visuals.FogOfWar.IsHidden(s.BookAnchor)) continue;
                if (s.BookHit(world)) return s;
            }
            for (int i = All.Count - 1; i >= 0; i--)
            {
                var s = All[i];
                if (!(s is ILowBookPriority) || (s is UnityEngine.Object o && o == null)) continue;
                if (KingOfNothing.Visuals.FogOfWar.IsHidden(s.BookAnchor)) continue;
                if (s.BookHit(world)) return s;
            }
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();
    }
}
