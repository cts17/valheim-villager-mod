using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// Tools from the settlement's chests. A worker whose pack has no tool for the job (or only a broken one) takes
    /// the best one from a settlement chest, works with it, and puts it back once it has had nothing to do for a while
    /// (ToolReturnSeconds), in the chest it came from if that still has room, else any settlement chest with room.
    /// What was borrowed is kept on the villager (vlg_loans: prefab@x,y,z separated by ;) so it survives a restart.
    /// Idea from Offline Companions Reborn's tool keeper (MIT, Maddhattr); our own code.
    /// </summary>
    internal abstract partial class VillagerJob
    {
        internal static readonly int K_Loans = "vlg_loans".GetStableHashCode();

        protected enum ToolState { Have, Fetching, None }

        private Container m_toolChest;
        private float m_toolSearchAt;
        private Container m_returnChest;

        private struct Loan { public string Prefab; public Vector3 From; }

        private List<Loan> Loans()
        {
            var list = new List<Loan>();
            if (!V.IsValid) return list;
            string s = V.Zdo.GetString(K_Loans, "");
            foreach (string part in s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int at = part.IndexOf('@');
                if (at <= 0) continue;
                string[] xyz = part.Substring(at + 1).Split(',');
                Vector3 p = Vector3.zero;
                if (xyz.Length == 3)
                {
                    float.TryParse(xyz[0], NumberStyles.Float, CultureInfo.InvariantCulture, out p.x);
                    float.TryParse(xyz[1], NumberStyles.Float, CultureInfo.InvariantCulture, out p.y);
                    float.TryParse(xyz[2], NumberStyles.Float, CultureInfo.InvariantCulture, out p.z);
                }
                list.Add(new Loan { Prefab = part.Substring(0, at), From = p });
            }
            return list;
        }

        private void SaveLoans(List<Loan> list)
        {
            if (!V.IsValid || !V.m_nview.IsOwner()) return;
            string F(float f) => f.ToString("0.0", CultureInfo.InvariantCulture);
            V.Zdo.Set(K_Loans, string.Join(";", list.Select(l => $"{l.Prefab}@{F(l.From.x)},{F(l.From.y)},{F(l.From.z)}")));
        }

        /// <summary>
        /// Equips the best tool in the pack that scores above zero. When there is none, walks to a settlement chest that has
        /// one and takes it. Have = equipped; Fetching = on the way (the caller does nothing else this frame); None = no tool
        /// in the pack or any chest.
        /// </summary>
        protected ToolState EnsureTool(float dt, Func<ItemDrop.ItemData, float> score, string toolName)
        {
            if (V.EquipTool(score)) { m_toolChest = null; return ToolState.Have; }
            if (!VillagerConfig.ToolsFromChests.Value) return ToolState.None;

            bool Fits(ItemDrop.ItemData it) => !(it.m_shared.m_useDurability && it.m_durability <= 0f) && score(it) > 0f;
            if (m_toolChest == null || !ChestUtil.IsUsableChest(m_toolChest) || !m_toolChest.GetInventory().GetAllItems().Any(Fits))
            {
                m_toolChest = null;
                if (Time.time < m_toolSearchAt) return ToolState.None;
                m_toolSearchAt = Time.time + 10f;
                m_toolChest = ChestUtil.FindChestWith(V.Center, V.Radius, Fits, V.transform.position, IsIgnored);
                if (m_toolChest == null) return ToolState.None;
            }
            if (GearSlots.EmptySlots(V.Pack) <= 0)
            {
                JobReport.Problem(V, $"a chest has {toolName}, but the pack has no free slot to carry it");
                m_toolChest = null;
                return ToolState.None;
            }
            V.SetStatus($"fetching {toolName} from a chest");
            Go g = GoTo(m_toolChest, m_toolChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_toolChest = null; return ToolState.None; }
            if (g != Go.Arrived) return ToolState.Fetching;
            if (!ChestUtil.Claim(m_toolChest)) return ToolState.Fetching; // another game is using it: a moment

            ItemDrop.ItemData best = m_toolChest.GetInventory().GetAllItems().Where(Fits).OrderByDescending(score).FirstOrDefault();
            if (best != null)
            {
                string prefab = ItemUtil.PrefabName(best);
                if (ChestUtil.Take(m_toolChest, V.Pack, it => it == best, 1) > 0)
                {
                    List<Loan> loans = Loans();
                    loans.Add(new Loan { Prefab = prefab, From = m_toolChest.transform.position });
                    SaveLoans(loans);
                    Progress();
                    JobReport.Problem(V, $"took {Loc.Of(best.m_shared.m_name)} from a chest for the job (goes back when there's nothing to do)");
                }
            }
            m_toolChest = null;
            return V.EquipTool(score) ? ToolState.Have : ToolState.Fetching;
        }

        private Container m_bringChest;

        /// <summary>
        /// Something to bring along on a trip (a wishbone, say), kept in the pack and not held. When it isn't there, it's
        /// borrowed from a settlement chest the way a tool is, and goes back the same way. None = there's none to be had.
        /// </summary>
        protected ToolState EnsureCarried(float dt, string prefab)
        {
            if (V.HasInPack(prefab)) { m_bringChest = null; return ToolState.Have; }
            if (!VillagerConfig.ToolsFromChests.Value) return ToolState.None;
            bool Is(ItemDrop.ItemData it) => ItemUtil.PrefabName(it) == prefab;
            if (m_bringChest == null || !ChestUtil.IsUsableChest(m_bringChest) || !m_bringChest.GetInventory().GetAllItems().Any(Is))
            {
                m_bringChest = ChestUtil.FindChestWith(V.Center, V.Radius, Is, V.transform.position, IsIgnored);
                if (m_bringChest == null) return ToolState.None;
            }
            string name = UiKit.ItemName(prefab);
            if (GearSlots.EmptySlots(V.Pack) <= 0)
            {
                JobReport.Problem(V, $"a chest has the {name} for the trip, but the pack has no free slot to carry it");
                m_bringChest = null;
                return ToolState.None;
            }
            V.SetStatus($"fetching the {name} for the trip from a chest");
            Go g = GoTo(m_bringChest, m_bringChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_bringChest = null; return ToolState.None; }
            if (g != Go.Arrived) return ToolState.Fetching;
            if (!ChestUtil.Claim(m_bringChest)) return ToolState.Fetching; // another game is using it: a moment
            if (ChestUtil.Take(m_bringChest, V.Pack, Is, 1) > 0)
            {
                List<Loan> loans = Loans();
                loans.Add(new Loan { Prefab = prefab, From = m_bringChest.transform.position });
                SaveLoans(loans);
                Progress();
                JobReport.Problem(V, $"took the {name} from a chest for a trip (goes back when there's nothing to do)");
            }
            m_bringChest = null;
            return V.HasInPack(prefab) ? ToolState.Have : ToolState.None;
        }

        /// <summary>
        /// Called while idling: after ToolReturnSeconds with nothing to do, takes each borrowed tool back. True while busy.
        /// A borrowed tool that's no longer in the pack (broken and dropped, given away) is just forgotten.
        /// </summary>
        private bool ReturnLoans(float dt)
        {
            if (!VillagerConfig.ToolsFromChests.Value || V.IdleSince < 0f || Time.time - V.IdleSince < VillagerConfig.ToolReturnSeconds.Value) return false;
            List<Loan> loans = Loans();
            if (loans.Count == 0) return false;
            Loan loan = loans[0];
            ItemDrop.ItemData item = V.Pack.GetAllItems().FirstOrDefault(it => ItemUtil.PrefabName(it) == loan.Prefab);
            if (item == null) { loans.RemoveAt(0); SaveLoans(loans); return true; }

            if (m_returnChest == null || !ChestUtil.IsUsableChest(m_returnChest))
            {
                List<Container> chests = Here.Chests().Where(c => !IsIgnored(c) && !ChestLabels.IsDropOff(c)).ToList();
                m_returnChest = chests.Where(c => Vector3.Distance(c.transform.position, loan.From) < 0.5f && c.GetInventory().CanAddItem(item)).FirstOrDefault()
                    ?? chests.Where(c => c.GetInventory().CanAddItem(item)).OrderBy(c => Vector3.Distance(c.transform.position, V.transform.position)).FirstOrDefault();
                if (m_returnChest == null) return false; // nowhere to put it: keep it for now
            }
            V.SetStatus($"putting {Loc.Of(item.m_shared.m_name)} back in a chest");
            Go g = GoTo(m_returnChest, m_returnChest.transform.position, 2f, dt);
            if (g == Go.GaveUp) { m_returnChest = null; return false; }
            if (g != Go.Arrived) return true;
            if (item.m_equipped) V.m_humanoid.UnequipItem(item, false);
            // crossed off only once it's really in: it stays borrowed when the chest was full or busy after all
            if (ChestUtil.Deposit(m_returnChest, V.Pack, it => it == item) > 0)
            {
                loans.RemoveAt(0);
                SaveLoans(loans);
            }
            m_returnChest = null;
            return true;
        }
    }
}
