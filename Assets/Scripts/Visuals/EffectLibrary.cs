using System.Collections.Generic;
using KingOfNothing.Utilities;
using KingOfNothing.World;
using UnityEngine;

namespace KingOfNothing.Visuals
{
    /// <summary>The existing effect sheets of the packs (Assets/Data/Visuals/EffectLibrary.asset, filled by the asset builder).</summary>
    [CreateAssetMenu(fileName = "EffectLibrary", menuName = "King of Nothing/Visuals/Effect Library")]
    public class EffectLibrary : ScriptableObject
    {
        public const string DefaultPath = "Assets/Data/Visuals/EffectLibrary.asset";

        [Tooltip("Particle FX/Dust_01 (small dust, smoke puffs).")]
        public Sprite[] dust = new Sprite[0];
        [Tooltip("Particle FX/Dust_02 (bigger dust).")]
        public Sprite[] dustBig = new Sprite[0];
        public Sprite[] explosion = new Sprite[0];
        public Sprite[] explosionBig = new Sprite[0];
        [Tooltip("Particle FX/Fire_01..03.")]
        public Sprite[] fire = new Sprite[0];
        public Sprite[] fireSmall = new Sprite[0];
        public Sprite[] fireBig = new Sprite[0];
        [Tooltip("Particle FX/Water Splash (shore water life, things falling in water).")]
        public Sprite[] waterSplash = new Sprite[0];
        [Tooltip("Units/Extra/Heal Effect (priest healing).")]
        public Sprite[] heal = new Sprite[0];
        [Tooltip("How far (world units at scale 1) the heal ring sits below the middle of its frame: the ring is centred on the feet with this.")]
        public float healRingDrop = 0.5f;
        [Tooltip("UI swords (broken weapons stuck in the ground at duel spots).")]
        public Sprite[] brokenWeapons = new Sprite[0];
        [Tooltip("Old pack dynamite stick (thrown by dynamite goblins).")]
        public Sprite dynamite;
        [Tooltip("Small bone sprites (Bone1, Bone2) of the old pack.")]
        public Sprite[] bones = new Sprite[0];
        [Tooltip("Terrain/Decorations/Clouds/Clouds_01..08: the clouds over unexplored land (fog of war).")]
        public Sprite[] clouds = new Sprite[0];
        [Tooltip("Old pack Dead.png, 14 frames: a skull pops up, falls, lies (frame 7) and sinks into the ground.")]
        public Sprite[] death = new Sprite[0];

        static EffectLibrary fallback;

        public static EffectLibrary Current
        {
            get
            {
                var map = MapData.Instance;
                var s = map != null ? map.Gameplay.effects : null;
                if (s != null) return s;
                if (fallback == null)
                {
                    fallback = CreateInstance<EffectLibrary>();
                    fallback.hideFlags = HideFlags.DontSave;
                }
                return fallback;
            }
        }

        public Sprite[] Frames(FxKind kind)
        {
            switch (kind)
            {
                case FxKind.Dust: return dust;
                case FxKind.DustBig: return dustBig.Length > 0 ? dustBig : dust;
                case FxKind.Explosion: return explosion;
                case FxKind.ExplosionBig: return explosionBig.Length > 0 ? explosionBig : explosion;
                case FxKind.Fire: return fire;
                case FxKind.FireSmall: return fireSmall.Length > 0 ? fireSmall : fire;
                case FxKind.FireBig: return fireBig.Length > 0 ? fireBig : fire;
                case FxKind.WaterSplash: return waterSplash;
                default: return heal;
            }
        }
    }
}
