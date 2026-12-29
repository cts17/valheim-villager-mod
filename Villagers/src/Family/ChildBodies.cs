using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // part of Families: the children you see (ChildBodies). On the server, which makes and removes them.
    //
    // A child's life is in the family book; the body is only there to be seen, so it can go and come back at any time. It's a
    // villager's own body with a mark (Villager.IsChild): unhired, never hurt, noticed by no enemy, and run by ChildLayer alone.
    // Babies have none. With ChildBodies off a child is only in the windows until they're grown.
    internal static partial class Families
    {
        internal static readonly int K_Child = "vlg_child".GetStableHashCode(); // on the body of a child

        private static readonly Dictionary<long, float> s_madeAt = new Dictionary<long, float>();
        private static bool s_cleared;

        private static void ResetBodies() { s_madeAt.Clear(); s_cleared = false; }

        private static bool Wanted(FamilyPerson p) =>
            p != null && p.Young && VillagerConfig.ChildBodies.Value && FamilyRules.StageOf(p.Age, ChildDays) != FamilyRules.Stage.Baby;

        private static IEnumerable<ZDO> AllBodies()
        {
            int prefab = VillagerPrefab.PrefabName.GetStableHashCode();
            foreach (ZDO z in Ownership.AllVillagers)
                if (z != null && z.IsValid() && z.GetPrefab() == prefab && z.GetBool(K_Child, false) && ZDOMan.instance.GetZDO(z.m_uid) == z) yield return z;
        }

        private static void Bodies()
        {
            s_cleared = false;
            var had = new HashSet<long>();
            foreach (ZDO z in AllBodies().ToList())
            {
                long id = z.GetLong(TombReclaim.K_Uid, 0L);
                FamilyPerson p = Book.Find(id);
                ZDO stone = StoneOf(p?.Home);
                // grown, gone with their parents, moved to another settlement, or here twice
                if (!Wanted(p) || had.Contains(id) || (stone != null && Vector3.Distance(stone.GetPosition(), z.GetVec3(Villager.K_Home, Vector3.zero)) > 3f)) { Remove(z); continue; }
                had.Add(id);
                Dress(z, p);
            }
            foreach (FamilyPerson p in Book.People.Values)
            {
                if (!Wanted(p) || had.Contains(p.Id) || (s_madeAt.TryGetValue(p.Id, out float at) && Time.time < at + 60f)) continue; // the list of villagers is a few seconds old
                ZDO stone = StoneOf(p.Home);
                if (stone == null || !Players.AnyWithin(stone.GetPosition(), 80f)) continue;
                s_madeAt[p.Id] = Time.time;
                Make(p, stone.GetPosition());
                return; // one at a time
            }
        }

        private static void Make(FamilyPerson p, Vector3 home)
        {
            GameObject prefab = ZNetScene.instance.GetPrefab(VillagerPrefab.PrefabName);
            if (prefab == null) return;
            Vector3 at = new[] { p.Mother, p.Father }.Select(x => ZdoOf(x)).Where(z => z != null && Vector3.Distance(z.GetPosition(), home) < 60f).Select(z => z.GetPosition()).DefaultIfEmpty(home).First();
            GameObject go = Object.Instantiate(prefab, at + new Vector3(0.6f, 0.3f, 0.6f), Quaternion.identity);
            Villager v = go.GetComponent<Villager>();
            if (v == null || !v.IsValid) { ZNetScene.instance.Destroy(go); return; }
            ZDO z2 = v.Zdo; // before their Start, which goes by these
            z2.Set(Villager.K_Init, true);
            z2.Set(K_Child, true);
            z2.Set(TombReclaim.K_Uid, p.Id);
            z2.Set(Villager.K_Mode, (int)Villager.Mode.Wild);
            z2.Set(Villager.K_HasHome, true);
            z2.Set(Villager.K_Home, home);
            z2.Set(Villager.K_Model, p.Male ? 0 : 1);
            z2.Set(Villager.K_Hair, p.Hair);
            z2.Set(Villager.K_Beard, "");
            z2.Set(Villager.K_Skin, Vec(p.Skin));
            z2.Set(Villager.K_HairColor, Vec(p.HairColor));
            z2.Set(Villager.K_Name, p.Name);
            Dress(z2, p);
        }

        /// <summary>Their name and size, as the book has them. The size is kept on them too, for a game that has no book yet.</summary>
        private static void Dress(ZDO z, FamilyPerson p)
        {
            float size = FamilyRules.Size(p.Age, ChildDays);
            bool name = z.GetString(Villager.K_Name, "") != p.Name, tall = Mathf.Abs(z.GetFloat(ChildLook.K_Size, 0f) - size) > 0.004f;
            if (!name && !tall) return;
            if (z.GetOwner() == 0L) z.SetOwner(Net.MyUid);
            if (z.GetOwner() == Net.MyUid)
            {
                if (name) z.Set(Villager.K_Name, p.Name);
                if (tall) z.Set(ChildLook.K_Size, size);
            }
            // another game runs them: it takes both from the book (ChildLook.RunnerTick)
        }

        private static void RemoveBody(long id)
        {
            foreach (ZDO z in AllBodies().Where(z => z.GetLong(TombReclaim.K_Uid, 0L) == id).ToList()) Remove(z);
        }

        private static void ClearBodies()
        {
            if (s_cleared) return;
            List<ZDO> all = AllBodies().ToList();
            foreach (ZDO z in all) Remove(z);
            s_cleared = all.Count == 0;
        }

        private static void Remove(ZDO z)
        {
            if (z == null || !z.IsValid() || !z.GetBool(K_Child, false)) return; // only ever a child's body
            z.SetOwner(Net.MyUid);
            GameObject inst = ZNetScene.instance.FindInstance(z.m_uid);
            if (inst) ZNetScene.instance.Destroy(inst);
            else ZDOMan.instance.DestroyZDO(z);
        }
    }
}
