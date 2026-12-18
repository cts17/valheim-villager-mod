using System;

namespace Villagers
{
    /// <summary>What each job is called, the title a famed villager of it earns, the building it works in (whose beds
    /// its workers sleep in first) and the code that runs it. One row per job, in JobType order.</summary>
    internal sealed class JobInfo
    {
        public readonly string Name, Title;
        public readonly RoleSign.Role? WorkRole;
        private readonly Func<Villager, VillagerJob> m_make;

        private JobInfo(string name, string title, RoleSign.Role? workRole, Func<Villager, VillagerJob> make)
        {
            Name = name; Title = title; WorkRole = workRole; m_make = make;
        }

        private static readonly JobInfo[] s_all =
        {
            new JobInfo("Guard", "the Watchful", RoleSign.Role.Guardhouse, null), // the game's own patrol AI
            new JobInfo("Woodcutter", "the Woodsman", null, v => new WoodcutterJob(v)),
            new JobInfo("Miner", "the Delver", null, v => new MinerJob(v)),
            new JobInfo("Gatherer", "the Forager", null, v => new GathererJob(v)),
            new JobInfo("Stoker", "the Watchful", null, v => new StokerJob(v)),
            new JobInfo("Trader", "the Shrewd", RoleSign.Role.Market, v => new TraderJob(v)),
            new JobInfo("Farmer", "the Sower", RoleSign.Role.Farm, v => new FarmerJob(v)),
            new JobInfo("Cook", "the Hearth-cook", RoleSign.Role.Tavern, v => new CookJob(v)),
            new JobInfo("Steward", "the Steward", RoleSign.Role.Market, v => new StewardJob(v)), // 8, Spare: no job of its own
            new JobInfo("Blacksmith", "the Smith", RoleSign.Role.Blacksmith, v => new BlacksmithJob(v)),
            new JobInfo("Hunter", "the Tracker", null, v => new HunterJob(v)),
            new JobInfo("Fisher", "the Netcaster", null, v => new FisherJob(v)),
            new JobInfo("Herder", "the Herdsman", RoleSign.Role.Farm, v => new KeeperJob(v)),
            new JobInfo("Brewer", "the Mead-maker", RoleSign.Role.Brewery, v => new BrewerJob(v)),
            new JobInfo("Steward", "the Steward", RoleSign.Role.Market, v => new StewardJob(v)),
            new JobInfo("Healer", "the Watchful", null, v => new StewardJob(v)), // the steward heals
            new JobInfo("Tanner", "the Tanner", RoleSign.Role.Tannery, v => new TannerJob(v)), // works the workbench in the Tannery
            new JobInfo("Priest", "the Rune-wise", RoleSign.Role.ReligiousSite, v => new PriestJob(v)), // tends the Religious site
            new JobInfo("Bard", "the Skald", RoleSign.Role.Tavern, v => new BardJob(v)), // runs errands by day, plays at night
        };

        public static JobInfo Of(Villager.JobType j)
        {
            int i = (int)j;
            return i >= 0 && i < s_all.Length ? s_all[i] : s_all[0];
        }

        public VillagerJob Make(Villager v) => m_make?.Invoke(v);
    }
}
