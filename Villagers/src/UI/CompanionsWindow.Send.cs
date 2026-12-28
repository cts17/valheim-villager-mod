using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// The Send them tab: what's around you that your companions can see to, as a list. The point key does the same for
    /// what you look at.
    /// </summary>
    internal partial class CompanionsWindow
    {
        private enum Sort { Foe, Tree, Rock, Pick, Seat, Chest, Place }
        private static readonly string[] SortIds = { "foe", "tree", "rock", "pick", "seat", "chest", "place" };
        private static readonly string[] SortNames = { "Foes", "Trees", "Rocks", "To pick", "Seats", "Chests", "Places" };

        /// <summary>One thing they can be sent to: the nearest of its name.</summary>
        private class Goal
        {
            public Sort Sort;
            public string Id, Name, Sub = "";
            public Sprite Icon;
            public Component Target;
            public Vector3 At;
            public float Dist;
            public int More;
        }

        private List<Goal> m_goals = new List<Goal>();
        private float m_lookAt;
        private string m_chosenFor;
        private HashSet<ZDOID> m_chosen;   // who goes, once you've changed it
        private ZDOID m_only = ZDOID.None; // opened from this one's window: they alone go, until you change it

        private void SendTab(Page page, List<Villager> with)
        {
            page.Find = "Find";
            List<Villager> group = with.Where(v => Pointing.Takes(v, Me) && !v.IsDown).ToList();
            if (Time.unscaledTime >= m_lookAt) { m_lookAt = Time.unscaledTime + 2f; m_goals = Look(); }
            List<Goal> goals = m_goals.Where(g => g.Target != null || g.Sort == Sort.Place).ToList();
            Tag(page, "all", "All", N(goals.Count));
            page.Left.Line();
            for (int i = 0; i < SortIds.Length; i++) { int k = i, n = goals.Count(g => (int)g.Sort == k); Tag(page, SortIds[i], SortNames[i], N(n), i == 0 && n > 0); }

            int sort = Array.IndexOf(SortIds, Group);
            List<Goal> shown = goals.Where(g => (sort < 0 || (int)g.Sort == sort) && Finds(g.Name)).ToList();
            if (sort < 0 && Find.Length == 0) shown = shown.GroupBy(g => g.Sort).SelectMany(g => g.Take(4)).ToList();
            Goal at = shown.Find(g => g.Id == Pick) ?? shown.Find(g => g.Name + g.Sort == m_name) ?? shown.FirstOrDefault();
            Pick = at?.Id;
            m_name = at != null ? at.Name + at.Sort : null;
            if (shown.Count == 0) page.Mid.Text(Find.Length > 0 ? "No match" : $"Nothing within {VillagerConfig.PointRange.Value:0} m", true);
            int last = -1;
            foreach (Goal g0 in shown)
            {
                Goal g = g0;
                if ((int)g.Sort != last && sort < 0) page.Mid.Cap(SortNames[(int)g.Sort]);
                last = (int)g.Sort;
                page.Mid.Row(g.Icon, g.Name, g.More > 0 ? $"Nearest of {g.More + 1}" : g.Sub, $"{Distance(g):0} m", g == at, () => Pick = g.Id);
            }
            if (at != null) GoalPane(page.Body, page.Foot, at, group);
        }

        private string m_name;

        private static float Distance(Goal g) => Me != null ? Vector3.Distance(Me.transform.position, g.Target != null ? g.Target.transform.position : g.At) : g.Dist;

        // ---------- the picked one ----------

        private static readonly string[] What =
        {
            "Attack, return", "Chop, bring the wood (needs an axe)", "Mine, bring the ore (needs a pickaxe)",
            "One picks it, returns", "One sits until called", "Stores what they gathered",
            "Go, wait"
        };

        private void GoalPane(Parts b, Parts f, Goal g, List<Villager> group)
        {
            b.Head(g.Icon, g.Name, $"{Distance(g):0} m");
            b.More(What[(int)g.Sort]);
            if (group.Count == 0) { b.Text(UiKit.Col(KitLook.HexBad, "Nobody with you")); return; }
            if (m_chosenFor != g.Id) { m_chosenFor = g.Id; m_chosen = null; }
            Vector3 at = g.Target != null ? g.Target.transform.position : g.At;
            bool one = g.Sort == Sort.Seat || g.Sort == Sort.Pick;
            var can = group.OrderBy(v => Vector3.Distance(v.transform.position, at)).Where(v => Lacks(v, g).Length == 0).ToList();
            int usual = one ? 1 : g.Sort == Sort.Tree || g.Sort == Sort.Rock ? Mathf.Max(1, VillagerConfig.PointWorkers.Value) : group.Count;
            HashSet<ZDOID> going = m_chosen ?? (!m_only.IsNone() ? new HashSet<ZDOID> { m_only } : new HashSet<ZDOID>(can.Take(usual).Select(v => v.Zdo.m_uid)));
            b.Cap(one ? "Pick one" : "Who goes");
            foreach (Villager x in group)
            {
                Villager v = x;
                ZDOID id = v.Zdo.m_uid;
                string lacks = Lacks(v, g);
                bool on = going.Contains(id) && lacks.Length == 0;
                Row r = b.Row(VillagerIcons.For(v), v.VName, lacks.Length > 0 ? lacks : Mode(v, Villager.Mode.Wait) ? "Waiting" : "Following", on ? "Goes" : "", on, () =>
                {
                    if (lacks.Length > 0) return;
                    if (one) m_chosen = new HashSet<ZDOID> { id };
                    else { m_chosen = new HashSet<ZDOID>(going); if (!m_chosen.Remove(id)) m_chosen.Add(id); }
                });
                r.Grey = lacks.Length > 0;
            }
            List<Villager> send = can.Where(v => going.Contains(v.Zdo.m_uid)).ToList();
            f.Big(send.Count == 1 ? $"Send {send[0].VName}" : $"Send {send.Count}", () => Send(g, send), send.Count > 0);
        }

        /// <summary>Why this one can't, or "".</summary>
        private static string Lacks(Villager v, Goal g)
        {
            if (g.Sort != Sort.Tree && g.Sort != Sort.Rock || g.Target == null) return "";
            Inventory inv = v.PackToRead;
            if (inv == null) return "";
            bool chop = Pointing.Chopped(g.Target);
            int tier = Pointing.TierOf(g.Target);
            bool any = false;
            foreach (ItemDrop.ItemData it in inv.GetAllItems().Concat(v.m_humanoid.GetInventory().GetAllItems()))
            {
                if ((chop ? it.m_shared.m_damages.m_chop : it.m_shared.m_damages.m_pickaxe) <= 0f) continue;
                if (it.m_shared.m_toolTier >= tier) return "";
                any = true;
            }
            return any ? chop ? "Needs a better axe" : "Needs a better pickaxe" : chop ? "Has no axe" : "Has no pickaxe";
        }

        private void Send(Goal g, List<Villager> who)
        {
            if (Me == null || who.Count == 0) return;
            m_lookAt = Time.unscaledTime + 1f;
            if (g.Sort == Sort.Place) { Pointing.GoTo(Me, who, g.At); return; }
            if (g.Target == null) { Say("That's gone"); return; }
            switch (g.Sort)
            {
                case Sort.Foe: Pointing.Attack(Me, who, (Character)g.Target); break;
                case Sort.Seat: Pointing.Sit(Me, who, who[0], (Chair)g.Target); break;
                case Sort.Chest: Pointing.Store(Me, who, (Container)g.Target); break;
                case Sort.Pick:
                    if (Wards.Blocks(g.Target.transform.position, Me.GetPlayerID())) { Say("Warded"); return; }
                    // one who waits is asked to follow first: picking is for followers, who then come back
                    if (Mode(who[0], Villager.Mode.Wait)) { who[0].RequestMode(Me, Villager.Mode.Follow, true); }
                    if (Orders.Send(Me, who[0], Orders.Cmd.CopyPick, g.Target.transform.position, Pointing.IdOf(g.Target))) Say($"{who[0].VName} picks it");
                    break;
                default: Pointing.Work(Me, who, who[0], g.Target); break;
            }
        }

        // ---------- looking around ----------

        private static List<Goal> Look()
        {
            var all = new List<Goal>();
            if (Me == null) return all;
            Vector3 me = Me.transform.position;
            float range = Mathf.Max(2f, VillagerConfig.PointRange.Value);
            foreach (Character c in Character.GetAllCharacters())
            {
                if (c == null || c.IsDead() || c is Player || c.IsTamed() || c.GetComponent<Villager>() != null || !BaseAI.IsEnemy(Me, c)) continue;
                if (Vector3.Distance(me, c.transform.position) > Mathf.Max(range, VillagerConfig.WheelAttackRange.Value)) continue;
                BaseAI ai = c.GetBaseAI();
                string stars = c.GetLevel() > 1 ? $"{c.GetLevel() - 1} star, " : "";
                all.Add(new Goal { Sort = Sort.Foe, Name = Loc.Of(c.m_name), Sub = VillagerPanel.Sure(stars + (ai != null && ai.IsAlerted() ? "Hunting" : "Unaware")), Icon = TrophyOf(c), Target = c });
            }
            var seen = new HashSet<Component>();
            foreach (Collider col in Scan.Shared(me, range))
            {
                if (col == null) continue;
                Goal g = Of(col, seen);
                if (g != null) all.Add(g);
            }
            foreach (Goal g in all) { g.At = g.Target.transform.position; g.Dist = Vector3.Distance(me, g.At); g.Id = g.Target.GetInstanceID().ToString(); }
            // the nearest of each name; a foe, a seat and a chest each count for themselves
            var list = new List<Goal>();
            foreach (Goal g in all.OrderBy(g => g.Dist))
            {
                Goal same = g.Sort == Sort.Tree || g.Sort == Sort.Rock || g.Sort == Sort.Pick ? list.Find(x => x.Sort == g.Sort && x.Name == g.Name) : null;
                if (same != null) same.More++;
                else list.Add(g);
            }
            if (Pointing.Aim(Me, out RaycastHit hit) && hit.normal.y >= 0.5f)
                list.Add(new Goal { Sort = Sort.Place, Id = "look", Name = "Where I look", Icon = VillagerIcons.Find("ui:mapicon_pin|Torch"), At = hit.point });
            list.Add(new Goal { Sort = Sort.Place, Id = "here", Name = "Where I stand", Icon = VillagerIcons.Find("ui:mapicon_player_32|Torch"), At = me });
            return list.OrderBy(g => (int)g.Sort).ThenBy(g => g.Dist).ToList();
        }

        private static Goal Of(Collider col, HashSet<Component> seen)
        {
            Chair chair = col.GetComponentInParent<Chair>();
            if (chair != null)
            {
                if (!seen.Add(chair) || Pointing.IdOf(chair).IsNone()) return null;
                RoleSign at = RoleSign.Owning(chair.transform.position);
                return new Goal { Sort = Sort.Seat, Name = Loc.Of(chair.m_name), Sub = Pose.Taken(chair, null) ? "Taken" : at != null ? SettlementPanel.NameOf(at) : "Free", Icon = PieceIcon(chair), Target = chair };
            }
            Container chest = col.GetComponentInParent<Container>();
            if (chest != null)
            {
                if (!seen.Add(chest) || !ChestUtil.IsUsableChest(chest) || !chest.CheckAccess(Me.GetPlayerID())) return null;
                Inventory inv = chest.GetInventory();
                return new Goal { Sort = Sort.Chest, Name = Loc.Of(chest.m_name), Sub = inv.HaveEmptySlot() ? "Has room" : "Full", Icon = PieceIcon(chest), Target = chest };
            }
            Pickable pick = col.GetComponentInParent<Pickable>();
            if (pick != null)
            {
                if (!seen.Add(pick) || pick.m_picked || pick.m_itemPrefab == null || Pointing.IdOf(pick).IsNone()) return null;
                return new Goal { Sort = Sort.Pick, Name = Loc.Of(pick.GetHoverName()), Icon = UiKit.ItemIcon(pick.m_itemPrefab.name), Target = pick };
            }
            Component work = Pointing.Workable(col);
            if (work == null || !seen.Add(work)) return null;
            bool tree = Pointing.Chopped(work);
            DropTable drops = Drops(work);
            if (!tree && (drops == null || drops.m_drops.Count == 0)) return null; // a pot or a bush gives nothing to send for
            return new Goal { Sort = tree ? Sort.Tree : Sort.Rock, Name = NameOf(work), Icon = DropIcon(drops) ?? VillagerIcons.Find(tree ? "Wood" : "Stone"), Target = work };
        }

        private static Sprite PieceIcon(Component c)
        {
            Piece p = c.GetComponentInParent<Piece>();
            return p != null ? p.m_icon : null;
        }

        private static DropTable Drops(Component c)
        {
            switch (c)
            {
                case TreeBase t: return t.m_dropWhenDestroyed;
                case TreeLog l: return l.m_dropWhenDestroyed;
                case MineRock5 r5: return r5.m_dropItems;
                case MineRock r: return r.m_dropItems;
                default:
                    DropOnDestroyed d = c.GetComponent<DropOnDestroyed>();
                    return d != null ? d.m_dropWhenDestroyed : null;
            }
        }

        private static readonly string[] Plain = { "Stone", "Wood", "Feathers", "Resin" };

        /// <summary>The picture of what's worth having in it: ore before stone, seeds before wood.</summary>
        private static Sprite DropIcon(DropTable t)
        {
            if (t == null || t.m_drops == null) return null;
            List<GameObject> items = t.m_drops.Where(d => d.m_item != null).Select(d => d.m_item).ToList();
            GameObject best = items.Find(i => Array.IndexOf(Plain, i.name) < 0) ?? items.FirstOrDefault();
            return best != null ? UiKit.ItemIcon(best.name) : null;
        }

        /// <summary>What the game calls it when you look at it, else its own name tidied up.</summary>
        private static string NameOf(Component c)
        {
            string s = c is MineRock5 r5 ? r5.m_name : c is MineRock r ? r.m_name : "";
            if (string.IsNullOrEmpty(s))
            {
                HoverText h = c.GetComponentInParent<HoverText>();
                if (h == null) h = c.GetComponentInChildren<HoverText>();
                if (h != null) s = h.m_text;
            }
            s = Loc.Of(s);
            if (!string.IsNullOrEmpty(s)) return s;
            s = Utils.GetPrefabName(c.gameObject);
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s.Split('_')[0])
            {
                if (char.IsDigit(ch)) continue;
                if (sb.Length > 0 && char.IsUpper(ch) && !char.IsUpper(sb[sb.Length - 1])) sb.Append(' ').Append(char.ToLowerInvariant(ch));
                else sb.Append(ch);
            }
            return VillagerPanel.Sure(sb.ToString());
        }

        private static Sprite TrophyOf(Character c)
        {
            CharacterDrop d = c.GetComponent<CharacterDrop>();
            if (d == null) return VillagerIcons.Find("SwordIron|Club");
            foreach (CharacterDrop.Drop x in d.m_drops)
                if (x.m_prefab != null && x.m_prefab.name.StartsWith("Trophy", StringComparison.Ordinal)) return UiKit.ItemIcon(x.m_prefab.name);
            return VillagerIcons.Find("SwordIron|Club");
        }
    }
}
