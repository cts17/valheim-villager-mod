namespace Villagers
{
    /// <summary>
    /// 0.118.0: the Tanner works the workbench, as the Blacksmith works the forges: leather, troll and fur armor, capes,
    /// bows, clubs, wooden shields and the like, made, upgraded and recycled by the same rules (requests, the Armory list,
    /// gear for workers, upgrades). 0.120.0: the Tanner works from a Tannery of its own (its workbenches, its pickup chest and
    /// its Armory list of workbench gear), and from the Blacksmith's workbenches when there is none. Each crafter makes the
    /// items whose recipe is made at its own station, from both Armory lists. With no Blacksmith in the settlement the Tanner fills in at the forges and
    /// keeps the smelters fed; with no Tanner the Blacksmith fills in at the workbench.
    /// </summary>
    internal sealed class TannerJob : BlacksmithJob
    {
        public TannerJob(Villager v) : base(v) { }
        public override Villager.JobType Type => Villager.JobType.Tanner;
        protected override Villager.JobType Partner => Villager.JobType.Blacksmith;
        protected override bool Mine(Recipe r) => (r != null && AtBench(r)) || !PartnerHere;
        protected override bool Stokes => !PartnerHere;
    }
}
