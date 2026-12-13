using System;
using System.Collections.Generic;
using KingOfNothing.Characters;
using KingOfNothing.Core;
using KingOfNothing.Visuals;
using KingOfNothing.World.Objects;
using UnityEngine;

namespace KingOfNothing.World.Nature
{
    /// <summary>
    /// A bone on the ground (Harita ve Dünya: bones and giant skulls): a small bone or skull (from goblins, the depth of
    /// the gold mine, fishing, merchants; carried in the inventory, put down and broken) or a giant skull / giant bone
    /// pile placed with the world (never carried, broken where it lies). Anyone can hit it, with a pickaxe or a weapon:
    /// every point of damage teaches Health, the one who hit most gets the bone's health as Health experience, and
    /// everyone who helped to break a giant one learns Health faster for good (+0.20, at most three times) and gets
    /// much more experience than from a small bone. The first villager at a giant skull may find a scroll inside.
    /// </summary>
    public class BoneObject : ResourceNode
    {
        [Serializable]
        class State
        {
            public bool searched;
        }

        State st = new State();

        public bool IsGiant => Definition != null && Definition.Footprint.x * Definition.Footprint.y > 1 && !Definition.MovableByCharacters;
        public bool IsSkull => Definition != null && Definition.Kind == WorldObjectKind.Skull;

        /// <summary>The first villager at a giant skull looks inside (Lore: a scroll on 11+).</summary>
        public void Search(Villager v)
        {
            if (st.searched || !IsGiant || !IsSkull || v == null) return;
            st.searched = true;
            RaiseKeptStateChanged();
            KingOfNothing.Lore.ScrollDrops.Roll(KingOfNothing.Lore.ScrollSpot.GiantSkull, GroundPoint, 1f, v);
        }

        protected override void OnDepleted(GameObject instigator)
        {
            var map = MapData.Instance;
            var cell = Cell;
            var parent = transform.parent;
            bool giant = IsGiant;
            var contributors = WorkCredit.Contributors(this);
            var top = WorkCredit.Take(this);
            var ss = StatSettings.Current;
            float xp = MaxHealth * (giant ? ss.giantBoneXpMultiplier : 1f);
            if (top != null) top.GainXp(StatType.Health, xp);
            if (giant)
                foreach (var v in contributors)
                {
                    if (v == null) continue;
                    if (v != top) v.GainXp(StatType.Health, xp * ss.giantBoneHelperShare);
                    if (v.Memory.giantBones < ss.giantBoneMax)
                    {
                        v.Memory.giantBones++;
                        v.Say(PH.SymHeart, 0.5f);
                    }
                }
            foreach (var v in contributors)
                if (v != null && !KingOfNothing.Game.GameSession.Flag("bone_journal_" + v.Id))
                {
                    KingOfNothing.Game.GameSession.SetFlag("bone_journal_" + v.Id, true);
                    v.AddJournal(JournalLines.BoneBroken);
                }
            Effects.Play(giant ? FxKind.DustBig : FxKind.Dust, GroundPoint, giant ? 2f : 1f, new Color(0.9f, 0.88f, 0.8f, 0.95f));
            Remove();
        }

        public override string SaveKeptState() => st.searched ? JsonUtility.ToJson(st) : null;

        public override void LoadKeptState(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { st = JsonUtility.FromJson<State>(json) ?? new State(); }
            catch (Exception) { st = new State(); }
        }
    }

    /// <summary>What happens at every blow on a bone.</summary>
    public static class Bones
    {
        public static void OnHit(ResourceNode node, Villager v)
        {
            if (node == null) return;
            Effects.Play(FxKind.Dust, node.GroundPoint + new Vector2(UnityEngine.Random.Range(-0.2f, 0.2f), 0.2f), 0.5f, new Color(0.92f, 0.9f, 0.82f, 0.9f));
            if (node is BoneObject bone) bone.Search(v);
            // a deep breath now and then
            if (v != null && Dice.Chance(0.08f)) BodyLanguage.Play(v, BodyCue.LookAround, 1.2f);
        }

        /// <summary>A small bone or skull carried in the inventory is put down at the villager's feet (to be broken).</summary>
        public static bool PutDown(Villager v, InventoryItem item)
        {
            var def = item != null ? ItemNames.Definition(item.id) : null;
            var map = MapData.Instance;
            if (v == null || def == null || map == null) return false;
            var cell = MapData.WorldToCell(v.transform.position);
            if (map.IsAreaBlocked(new RectInt(cell, Vector2Int.one)))
                ItemDropper.FindFreeCell(map, new RectInt(cell, Vector2Int.one), 3, out cell);
            if (v.TakeFrom(item, 1) == 0) return false;
            WorldObjectFactory.Create(def, cell, Vector2.zero, null, map);
            return true;
        }
    }
}
