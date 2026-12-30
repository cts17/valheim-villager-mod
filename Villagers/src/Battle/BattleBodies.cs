using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Villagers
{
    /// <summary>
    /// The two bodies of the battle test (vlg_battle), both made from the villager's:
    ///   a raider: the villager's body without the Villager part, so the game's own creature AI runs it and everyone sees an enemy;
    ///   a stand-in for your side: a villager nobody hired, who can't be hired, thinks for itself or uses the game's AI as told, and
    ///   dies when beaten instead of lying knocked out.
    /// Neither is ever saved with the world, and nothing makes one but the command.
    /// </summary>
    internal static class BattleBodies
    {
        public const string RaiderName = "VLG_Raider", FighterName = "VLG_TestFighter";
        internal static readonly int FighterHash = FighterName.GetStableHashCode();
        internal static readonly int K_FullBrain = "vlg_battle_full".GetStableHashCode();

        /// <summary>After the villager's own prefab is made.</summary>
        public static void Register()
        {
            GameObject villager = PrefabManager.Instance.GetPrefab(VillagerPrefab.PrefabName);
            if (villager == null) { Plugin.Log.LogWarning("Villagers: no villager prefab to make the battle test's bodies from; vlg_battle won't work"); return; }

            GameObject fighter = PrefabManager.Instance.CreateClonedPrefab(FighterName, villager);
            fighter.GetComponent<ZNetView>().m_persistent = false; // never saved, and gone once nobody is near
            PrefabManager.Instance.AddPrefab(new CustomPrefab(fighter, false));

            GameObject raider = PrefabManager.Instance.CreateClonedPrefab(RaiderName, villager);
            Object.DestroyImmediate(raider.GetComponent<Villager>());
            foreach (Container pack in raider.GetComponentsInChildren<Container>(true)) Object.DestroyImmediate(pack.gameObject);
            raider.GetComponent<ZNetView>().m_persistent = false;
            Humanoid h = raider.GetComponent<Humanoid>();
            h.m_name = "Raider";
            h.m_group = "vlg_raiders";                        // friends of each other
            h.m_faction = Character.Faction.SeaMonsters;      // and of nobody else on land
            MonsterAI ai = raider.GetComponent<MonsterAI>();
            ai.m_fleeIfHurtWhenTargetCantBeReached = false;
            ai.m_maxChaseDistance = 200f;
            ai.m_viewAngle = 180f;
            raider.AddComponent<Raider>();
            PrefabManager.Instance.AddPrefab(new CustomPrefab(raider, false));
        }

        /// <summary>Takes one of them out of the world, whoever runs it.</summary>
        internal static void Remove(GameObject go)
        {
            if (go == null) return;
            ZNetView nv = go.GetComponent<ZNetView>();
            if (nv == null || !nv.IsValid() || ZNetScene.instance == null) { Object.Destroy(go); return; }
            if (!nv.IsOwner()) nv.ClaimOwnership();
            ZNetScene.instance.Destroy(go);
        }
    }

    /// <summary>On a raider's body: marks it as one, holds it until the battle starts, and counts its swings.</summary>
    internal class Raider : MonoBehaviour
    {
        internal static readonly List<Raider> All = new List<Raider>();

        internal Humanoid H;
        internal MonsterAI Ai;
        internal ZNetView View;
        internal bool Archer;
        internal bool Swinging;
        internal float LastSwing = -100f, BesideSince = -1f;
        private bool m_noted;

        /// <summary>Nothing is looked up while there are no raiders at all.</summary>
        internal static bool Is(Character c) => All.Count > 0 && c != null && c.GetComponent<Raider>() != null;

        internal bool Up => H != null && !H.IsDead();

        private void Awake()
        {
            H = GetComponent<Humanoid>();
            Ai = GetComponent<MonsterAI>();
            View = GetComponent<ZNetView>();
            if (View == null || View.GetZDO() == null) return;
            All.Add(this);
            m_noted = true;
            Hold();
        }

        private void OnDestroy() { if (m_noted) All.Remove(this); }

        /// <summary>Sees and hears nobody, and stays where it is.</summary>
        internal void Hold()
        {
            Ai.m_viewRange = 0f;
            Ai.m_hearRange = 0f;
            Ai.m_randomMoveRange = 0f;
        }

        /// <summary>The battle is over: it leaves everyone be until it's taken away.</summary>
        internal void Rest()
        {
            Hold();
            Ai.m_targetCreature = null;
            Ai.SetAlerted(false);
        }

        /// <summary>The battle starts: it sees all of the field, and goes where the others are when it doesn't.</summary>
        internal void Go(Vector3 to)
        {
            Ai.m_viewRange = 60f;
            Ai.m_hearRange = 60f;
            Ai.m_alertRange = 60f;
            Ai.m_randomMoveRange = 6f;
            Ai.m_randomMoveInterval = 2f;
            Ai.SetPatrolPoint(to);
            Ai.SetAlerted(true);
        }

        /// <summary>Their looks, gear and health, on the game that made them, once the body has started.</summary>
        internal void Dress(BattleKit kit, float hitFactor, float health)
        {
            Archer = kit.Archer;
            VisEquipment vis = GetComponent<VisEquipment>();
            int model = Random.Range(0, 2);
            H.m_hairItem = ItemUtil.RandomCustomization("Hair");
            H.m_beardItem = model == 0 ? ItemUtil.RandomCustomization("Beard") : "";
            if (vis != null)
            {
                vis.SetModel(model);
                vis.SetHairItem(string.IsNullOrEmpty(H.m_hairItem) ? 0 : H.m_hairItem.GetStableHashCode());
                vis.SetBeardItem(string.IsNullOrEmpty(H.m_beardItem) ? 0 : H.m_beardItem.GetStableHashCode());
                vis.SetSkinColor(Vector3.Lerp(Vector3.one, new Vector3(0.55f, 0.42f, 0.33f), Random.value));
                vis.SetHairColor(Villager.HairColors[Random.Range(0, Villager.HairColors.Length)]);
            }
            // red clothes, to tell them from your side (Tints lays the colour on)
            int red = Looks.Pack(new Color(0.55f, 0.08f, 0.08f));
            foreach (int slot in new[] { 1, 2, 3 }) View.GetZDO().Set(Looks.K_Tint[slot], red);

            Inventory inv = H.GetInventory();
            foreach (string piece in kit.Wear) ItemUtil.Add(inv, piece, 1);
            ItemUtil.Add(inv, kit.Weapon, 1);
            if (kit.Shield.Length > 0 && !BattleGear.TakesBothHands(kit.Weapon)) ItemUtil.Add(inv, kit.Shield, 1);
            foreach (ItemDrop.ItemData it in inv.GetAllItems().ToList())
            {
                if (it.IsWeapon()) BattleGear.ForGameAi(it, kit.Arrow, hitFactor);
                H.EquipItem(it, false);
            }
            H.SetMaxHealth(health);
            H.SetHealth(health);
        }
    }

    /// <summary>
    /// Weapons for whoever the game's own AI runs. It reads its distances from the item, and a player's weapons have none to
    /// speak of: a bow is shot from arm's length, and without a draw, since only players draw one. So each of them gets a copy
    /// of the weapon with distances the AI can use. A bow's copy needs no draw and no arrows: it shoots the arrow at the speed and with the
    /// damage of a full draw. The game's own item is never changed, and the copy goes with whoever holds it.
    /// </summary>
    internal static class BattleGear
    {
        private static readonly HashSet<ItemDrop.ItemData.SharedData> s_ours = new HashSet<ItemDrop.ItemData.SharedData>();
        private static readonly Dictionary<string, ItemDrop.ItemData.SharedData> s_made = new Dictionary<string, ItemDrop.ItemData.SharedData>();

        internal static void Forget() { s_ours.Clear(); s_made.Clear(); }

        internal static void ForGameAi(ItemDrop.ItemData it, string arrow, float hitFactor)
        {
            if (it?.m_shared?.m_attack == null || s_ours.Contains(it.m_shared)) return;
            string key = ItemUtil.PrefabName(it) + "|" + arrow + "|" + hitFactor.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            if (!s_made.TryGetValue(key, out ItemDrop.ItemData.SharedData copy))
            {
                copy = Copy(it.m_shared, arrow, hitFactor);
                if (copy == null) return;
                s_made[key] = copy;
                s_ours.Add(copy);
            }
            it.m_shared = copy;
        }

        private static ItemDrop.ItemData.SharedData Copy(ItemDrop.ItemData.SharedData from, string arrow, float hitFactor)
        {
            var s = (ItemDrop.ItemData.SharedData)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(from, null);
            Attack a = from.m_attack.Clone();
            s.m_attack = a;
            s.m_aiTargetType = ItemDrop.ItemData.AiTarget.Enemy;
            s.m_aiAttackRangeMin = 0f;
            s.m_aiWhenWalking = true;
            if (from.m_itemType == ItemDrop.ItemData.ItemType.Bow)
            {
                GameObject prefab = ObjectDB.instance != null && !string.IsNullOrEmpty(arrow) ? ObjectDB.instance.GetItemPrefab(arrow) : null;
                ItemDrop.ItemData.SharedData shot = prefab != null ? prefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared : null;
                if (shot?.m_attack?.m_attackProjectile == null) { VLog.Once("battle-arrow-" + arrow, $"Battle test: no arrow '{arrow}' to shoot"); return null; }
                a.m_attackProjectile = shot.m_attack.m_attackProjectile;
                a.m_projectileVel += shot.m_attack.m_projectileVel;
                a.m_projectileVelMin = a.m_projectileVel;
                a.m_projectileAccuracy = a.m_projectileAccuracyMin = 2.5f;
                a.m_bowDraw = false;
                if (string.IsNullOrEmpty(a.m_chargeAnimationBool)) a.m_chargeAnimationBool = a.m_drawAnimationState; // the draw's pose while it gets ready
                s.m_damages.Add(shot.m_damages);
                s.m_ammoType = "";
                s.m_aiAttackRange = 25f;
                s.m_aiAttackInterval = 4f;
                s.m_aiAttackMaxAngle = 10f;
            }
            else
            {
                s.m_aiAttackRange = Mathf.Clamp(a.m_attackRange, 1.5f, 3f);
                s.m_aiAttackInterval = 1.5f;
                s.m_aiAttackMaxAngle = 25f;
            }
            if (!Mathf.Approximately(hitFactor, 1f)) s.m_damages.Modify(hitFactor);
            return s;
        }

        internal static bool TakesBothHands(string weapon)
        {
            GameObject go = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(weapon) : null;
            ItemDrop d = go != null ? go.GetComponent<ItemDrop>() : null;
            return d != null && WeaponKind.TwoHanded(d.m_itemData);
        }

        /// <summary>The health of someone who has eaten a biome's food: the best three kinds.</summary>
        internal static float Health(IEnumerable<KeyValuePair<string, int>> foods)
        {
            float food = foods.Select(f => ObjectDB.instance.GetItemPrefab(f.Key)).Where(go => go != null).Select(go => go.GetComponent<ItemDrop>())
                .Where(d => d != null).Select(d => d.m_itemData.m_shared.m_food).OrderByDescending(f => f).Take(3).Sum();
            return VillagerConfig.BaseHealth.Value + food * VillagerConfig.FoodHealthMultiplier.Value;
        }
    }

    /// <summary>A stand-in for your side in the battle test.</summary>
    public partial class Villager
    {
        private int m_isFighter = -1, m_fullBrain = -1;
        internal BattleKit BattleKit;                 // set by the test before the first-time setup
        internal int BattleLevel = 1;
        internal IList<KeyValuePair<string, int>> BattleFood;

        /// <summary>A stand-in from vlg_battle, not one of anybody's villagers.</summary>
        internal bool IsTestFighter
        {
            get
            {
                if (m_isFighter < 0 && IsValid) m_isFighter = Zdo.GetPrefab() == BattleBodies.FighterHash ? 1 : 0;
                return m_isFighter == 1;
            }
        }

        /// <summary>For a stand-in: thinks for itself, as a companion does. Otherwise the game's AI fights for it, as for a villager far from any player.</summary>
        internal bool TestFullBrain
        {
            get
            {
                if (m_fullBrain < 0 && IsValid) m_fullBrain = Zdo.GetInt(BattleBodies.K_FullBrain, 0);
                return m_fullBrain == 1;
            }
        }

        /// <summary>In place of a wanderer's things and errand.</summary>
        private void DressForBattle()
        {
            BattleKit k = BattleKit;
            Zdo.Set(Leveling.K_Level, Mathf.Clamp(BattleLevel, 1, Leveling.MaxLevel));
            if (k == null) return; // made by some other command: no gear
            Inventory inv = m_legacyPack.GetInventory();
            foreach (string piece in k.Wear) ItemUtil.Add(inv, piece, 1);
            ItemUtil.Add(inv, k.Weapon, 1);
            if (k.Shield.Length > 0 && !BattleGear.TakesBothHands(k.Weapon)) ItemUtil.Add(inv, k.Shield, 1);
            if (k.Archer) ItemUtil.Add(inv, k.Arrow, k.Arrows);
            if (k.Side.Length > 0 && TestFullBrain) ItemUtil.Add(inv, k.Side, 1); // the game's AI would run in with the knife
            if (BattleFood != null) foreach (KeyValuePair<string, int> f in BattleFood) ItemUtil.Add(inv, f.Key, f.Value);
            FitForGameAi();
        }

        /// <summary>
        /// One the game's AI fights for needs weapons it can use (BattleGear). Looked at again during the battle: a pack read anew
        /// from its saved data holds the game's own weapons again.
        /// </summary>
        internal void FitForGameAi()
        {
            if (TestFullBrain || BattleKit == null) return;
            foreach (ItemDrop.ItemData it in m_legacyPack.GetInventory().GetAllItems())
                if (it.IsWeapon()) BattleGear.ForGameAi(it, BattleKit.Arrow, 1f);
        }
    }

    /// <summary>A stand-in with nobody to fight: waits for the start, then goes toward the raiders.</summary>
    internal class BattleLayer : BrainLayer
    {
        private readonly bool m_hold;
        public BattleLayer(Villager v, bool hold) : base(v) { m_hold = hold; }
        public override string Name => m_hold ? "battle test: waiting" : "battle test";

        public override bool Wants() => V.IsTestFighter && (!m_hold || BattleTest.Holding);

        public override bool Tick(float dt)
        {
            if (m_hold || !BattleTest.EnemyAt(out Vector3 to)) { V.StopMoving(); return false; }
            V.m_mover.Hurry = true;
            try { V.MoveTo(to, 3f, dt); }
            finally { V.m_mover.Hurry = false; }
            return false;
        }

        public override void Leave() => V.StopMoving();
    }
}
