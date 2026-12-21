using System;
using UnityEngine;

namespace KingOfNothing.Characters
{
    /// <summary>
    /// The pictures of a character's book (Humble Gift - Paper UI System, copied to Assets/Paper UI): the desk it lies
    /// on (one per character, picked by name), the two pages (nine-sliced), the name ribbon, the bookmarks of the pages
    /// and the frames of the portrait and the inventory slots. Empty fields fall back to plain paper colours.
    /// </summary>
    [Serializable]
    public class BookSkin
    {
        [Tooltip("Desks under the open book; each character always gets the same one.")]
        public Texture2D[] desks;
        [Tooltip("One page (its border is kept, the middle stretches).")]
        public Texture2D page;
        [Tooltip("Border of the page picture in texels (the corner ornaments).")]
        public int pageBorder = 30;
        [Tooltip("Ribbon with the character's name over the left page.")]
        public Texture2D ribbon;
        [Tooltip("Bookmark of a page / of the open page.")]
        public Texture2D tab, tabActive;
        [Tooltip("Round frames: the portrait and an inventory slot.")]
        public Texture2D portraitFrame, slotFrame;
        [Tooltip("Small tick next to a scroll that has been read.")]
        public Texture2D check;
        [Tooltip("Size of one texel of the desk and the pages in book units (the book is 768 x 560 texels of desk).")]
        public float pixelScale = 1.75f;
        [Tooltip("How much bigger the writing, bars and buttons on the pages are drawn (1 = the old small writing).")]
        [Range(1f, 2.5f)] public float contentZoom = 1.4f;

        public bool Ready => page != null && desks != null && desks.Length > 0;
    }
}
