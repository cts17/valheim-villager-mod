using System;

namespace Villagers
{
    /// <summary>What each job is called, the title a famed villager of it earns, the buildings it works in (the first is its own;
    /// its workers sleep in their beds first) and the code that runs it. One row per job, in JobType order.</summary>
    internal sealed class JobInfo
    {
        public readonly string Name, Title;
        public readonly RoleSign.Role[] WorkRoles;
        private readonly Func<Villager, VillagerJob> m_make;

        private JobInfo(string name, string title, Func<Villager, VillagerJob> make, params RoleSign.Role[] works)
        {
            Name = name; Title = title; WorkRoles = works; m_make = make;
        }

        private static readonly JobInfo[] s_all =
        {
            new JobInfo("Guard", "the Watchful", null, RoleSign.Role.Barracks), // the game's own patrol AI
            new JobInfo("Woodcutter", "the Woodsman", v => new WoodcutterJob(v), RoleSign.Role.Storehouse),
            new JobInfo("Miner", "the Delver", v => new MinerJob(v), RoleSign.Role.Blacksmith, RoleSign.Role.Storehouse),
            new JobInfo("Gatherer", "the Forager", v => new GathererJob(v), RoleSign.Role.Apothecary, RoleSign.Role.Storehouse),
            new JobInfo("Stoker", "the Watchful", v => new StokerJob(v), RoleSign.Role.Blacksmith),
            new JobInfo("Trader", "the Shrewd", v => new TraderJob(v), RoleSign.Role.Market, RoleSign.Role.Dock),
            new JobInfo("Farmer", "the Sower", v => new FarmerJob(v), RoleSign.Role.Farm),
            new JobInfo("Cook", "the Hearth-cook", v => new CookJob(v), RoleSign.Role.Tavern),
            new JobInfo("Bailiff", "the Just", v => new BailiffJob(v), RoleSign.Role.GreatHall), // 8, Spare: no job of its own
            new JobInfo("Blacksmith", "the Smith", v => new BlacksmithJob(v), RoleSign.Role.Blacksmith),
            new JobInfo("Hunter", "the Tracker", v => new HunterJob(v), RoleSign.Role.Tannery, RoleSign.Role.Storehouse),
            new JobInfo("Fisher", "the Netcaster", v => new FisherJob(v), RoleSign.Role.Dock),
            new JobInfo("Herder", "the Herdsman", v => new KeeperJob(v), RoleSign.Role.Farm),
            new JobInfo("Brewer", "the Mead-maker", v => new BrewerJob(v), RoleSign.Role.Apothecary, RoleSign.Role.Tavern),
            new JobInfo("Bailiff", "the Just", v => new BailiffJob(v), RoleSign.Role.GreatHall),
            new JobInfo("Apothecary", "the Mender", v => new ApothecaryJob(v), RoleSign.Role.Apothecary),
            new JobInfo("Tanner", "the Tanner", v => new TannerJob(v), RoleSign.Role.Tannery), // works the workbench in the Tannery
            new JobInfo("Priest", "the Rune-wise", v => new PriestJob(v), RoleSign.Role.ReligiousSite), // tends the Religious site
            new JobInfo("Bard", "the Skald", v => new BardJob(v), RoleSign.Role.Tavern), // runs errands by day, plays at night
        };

        public static JobInfo Of(Villager.JobType j)
        {
            int i = (int)j;
            return i >= 0 && i < s_all.Length ? s_all[i] : s_all[0];
        }

        public VillagerJob Make(Villager v) => m_make?.Invoke(v);
    }
}
