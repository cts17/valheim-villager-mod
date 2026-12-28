using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Villagers
{
    // Who works in the building, each with a way to their own window.
    internal partial class BuildingWindow
    {
        /// <summary>The jobs done in this building. None for a House; a Guardhouse's guards are listed with their rounds.</summary>
        private static List<Villager.JobType> JobsAt(RoleSign s)
        {
            RoleSign.Role role = s.CurrentRole;
            var jobs = new List<Villager.JobType>();
            if (role == RoleSign.Role.Guardhouse) return jobs;
            for (int i = 0; i < Villager.JobCount; i++)
            {
                var j = (Villager.JobType)i;
                if (j != Villager.JobType.Spare && Houses.WorkRole(j) == role) jobs.Add(j);
            }
            if (role == RoleSign.Role.Smelter) { jobs.Add(Villager.JobType.Blacksmith); jobs.Add(Villager.JobType.Stoker); }
            if (role == RoleSign.Role.Storehouse) jobs.Add(Villager.JobType.Steward);
            if (role == RoleSign.Role.Dock) { jobs.Add(Villager.JobType.Fisher); jobs.Add(Villager.JobType.Miner); }
            if (s.HoldsMeads) jobs.Add(Villager.JobType.Brewer);
            return jobs;
        }

        /// <summary>Everyone near enough to see who holds one of its jobs and lives in this settlement.</summary>
        internal static List<Villager> Workers(RoleSign s)
        {
            List<Villager.JobType> jobs = JobsAt(s);
            SettlementBanner stone = SettlementBanner.FindCovering(s.transform.position);
            return Villager.Instances.Where(v => v && v.IsValid && v.HasHome && jobs.Any(v.Holds)
                    && (stone != null ? SettlementBanner.FindAtHome(v.HomePos) == stone : Vector3.Distance(v.HomePos, s.transform.position) <= 60f))
                .OrderBy(v => v.VName).ToList();
        }

        /// <summary>What they do here: "Cook", or "Cook, Bard".</summary>
        private static string JobsHere(RoleSign s, Villager v) => string.Join(", ", JobsAt(s).Where(v.Holds).Select(Villager.JobName).Distinct());

        private void WorkerRows(Page page, List<Villager> workers)
        {
            if (JobsAt(m_sign).Count == 0) return;
            page.Left.Cap("Workers");
            foreach (Villager v in workers)
                Line(page, "w" + v.Zdo.m_uid, VillagerIcons.For(v), v.VName, v.IsDown ? "Down" : JobsHere(m_sign, v), v.IsDown ? KitLook.Bad : (Color?)null);
            if (workers.Count == 0) Line(page, "nowork", VillagerIcons.Find("Hammer"), "Nobody yet", "");
        }

        private void NobodyBody(Parts b)
        {
            b.Head(VillagerIcons.Find("Hammer"), "Nobody yet", "");
            b.Fact("Jobs", string.Join(", ", JobsAt(m_sign).Select(Villager.JobName).Distinct()));
        }

        private void WorkerBody(Parts b, Parts f, Villager v)
        {
            b.Head(VillagerIcons.For(v), v.FullName, Leveling.On ? $"{JobsHere(m_sign, v)} {Leveling.Level(v)}" : JobsHere(m_sign, v));
            b.Fact("Now", SettlementPanel.Now(new SettlementPanel.Person { V = v }, out Color? c), c);
            foreach (Villager.Slot x in new[] { Villager.Slot.Day, Villager.Slot.Evening, Villager.Slot.Night }) b.Fact(ShiftUi.Name(x), v.SlotText(x));
            b.Fact("Bed", VillagerPanel.SleepsAt(v));
            if (!v.IsMine(Me)) { b.Text($"Owner: {v.OwnerName}", true); return; }
            f.Big($"Open\nOpen {v.VName}'s window", () => Away(() => SettlementPanel.OpenVillager(v)));
        }
    }
}
