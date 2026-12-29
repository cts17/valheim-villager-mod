using System;
using System.Collections.Generic;
using UnityEngine;

namespace Villagers
{
    /// <summary>The Helm page, on both wheels, while you're aboard a ship: what a companion at the rudder is to do (see ShipCourse).</summary>
    internal partial class CompanionWheel
    {
        internal const string IcoHelm = "piece:VikingShip|piece:Karve|piece:Raft";
        private const string HelmTip = "A companion takes the rudder and holds the course you give";

        private class HelmAct { public string Label, Tip, Icon; public Action Run; public bool Dim, Now; }

        /// <summary>The ship you're aboard, when companions may steer; otherwise null (no Helm page).</summary>
        private static Ship HelmShip(Player p)
        {
            Ship ship = p != null && ShipCourse.On ? ShipSeats.LeaderShip(p) : null;
            return ship != null && ship.m_shipControlls != null && ShipCourse.ZdoOf(ship) != null && !ShipVoyage.Under(ShipCourse.ZdoOf(ship)) ? ship : null; // not one with a crew of her own
        }

        /// <summary>Hold, where I look, faster, stop, slower, leave, sail to, carry on: in the order of places N, NE, E, S, SE, SW, NW, W on our own wheel.</summary>
        private static List<HelmAct> HelmActs(Player p, Ship ship, Villager aimed)
        {
            ZDO z = ShipCourse.ZdoOf(ship);
            long me = p.GetPlayerID();
            bool mine = ShipCourse.Has(z) && ShipCourse.For(z) == me;
            int most = mine ? ShipCourse.Most(z) : HelmRules.Full;
            Villager who = ShipCourse.Choose(ship, me, aimed);
            string name = who != null ? who.VName : "";
            const string nobody = "None of your companions aboard can take the helm";
            int up = CourseRules.Step(most, true), down = CourseRules.Step(most, false);

            void Hold(Vector3 dir)
            {
                if (!ship) return;
                if (who == null || !who.IsValid) { Say(p, nobody); return; }
                float heading = ShipCourse.Heading(dir);
                ShipCourse.HoldCourse(p, ship, who, heading, most == HelmRules.Stop ? HelmRules.Full : most);
                Say(p, $"{name}: {CourseRules.Compass(heading)}");
            }
            void Sail(int to)
            {
                if (!ship) return;
                if (!mine) { Say(p, "Give a course first"); return; }
                ShipCourse.SetSail(p, ship, to);
                Say(p, "The helm: " + CourseRules.SailName(to));
            }

            int sail = most == HelmRules.Stop ? HelmRules.Full : most;
            void Ask(Action<Villager> then)
            {
                if (!ship) return;
                if (who == null || !who.IsValid) Say(p, nobody);
                else then(who);
            }

            string sails = mine ? $"Now: {CourseRules.SailName(most)}" : "Give a course first";
            var acts = new List<HelmAct>
            {
                new HelmAct { Label = "Hold this course", Icon = IcoHelm, Dim = who == null,
                    Tip = who == null ? nobody : $"{name} keeps the bow pointing where it points now",
                    Run = () => { if (ship) Hold(ship.transform.forward); } },
                new HelmAct { Label = "Sail where I look", Icon = "piece:sign|Torch", Dim = who == null,
                    Tip = who == null ? nobody : SeaTrip.On ? $"{name} finds a way to the spot you're looking at, round rocks, shallows or land" : $"{name} turns the bow to where you're looking and holds it",
                    Run = () =>
                    {
                        if (SeaTrip.On) Ask(v => SeaTrip.Look(p, ship, v, sail));
                        else Hold(GameCamera.instance != null ? GameCamera.instance.transform.forward : p.GetLookDir());
                    } },
                new HelmAct { Label = "Faster", Icon = "Feathers", Dim = !mine || up == most,
                    Tip = $"{sails}. Oars, half sail, full sail. They always row when the wind is against you", Run = () => Sail(up) },
                new HelmAct { Label = "Stop", Icon = IcoBreakOff, Dim = !mine, Now = mine && most == HelmRules.Stop,
                    Tip = "Sails down. They stay at the helm for your next course", Run = () => Sail(HelmRules.Stop) },
                new HelmAct { Label = "Slower", Icon = "Stone", Dim = !mine || down == most,
                    Tip = $"{sails}. Full sail, half sail, oars, stop", Run = () => Sail(down) },
                new HelmAct { Label = "Leave the helm", Icon = IcoWait, Dim = !mine,
                    Tip = mine ? "Sails down, and they go back to their seat" : "Nobody of yours is at the helm",
                    Run = () =>
                    {
                        if (!ship) return;
                        if (!mine) { Say(p, "Nobody of yours is at the helm"); return; }
                        ShipCourse.Leave(p, ship);
                    } }
            };
            if (!SeaTrip.On) return acts;
            acts.Add(new HelmAct { Label = "Sail to...", Icon = "piece:piece_cartographytable|piece:sign", Dim = who == null,
                Tip = who == null ? nobody : $"Opens the map. Click a pin or any spot, and {name} sails there through water you've explored",
                Run = () => Ask(v => SeaTrip.Pick(p, ship, v, sail)) });
            float near = SeaTrip.OfferShort(ship);
            string on = SeaTrip.CarryOnTo(ship);
            if (near >= 0f)
                acts.Add(new HelmAct { Label = "As near as you can", Icon = IcoHelm, Dim = who == null,
                    Tip = $"Sails as near as the ship gets to the place you picked: {SeaTrip.Far(near)} from it",
                    Run = () => Ask(v => SeaTrip.TakeOffer(p, ship, v)) });
            else if (on != null)
                acts.Add(new HelmAct { Label = "Carry on", Icon = IcoHelm, Dim = who == null, Tip = $"On to {on}, from here",
                    Run = () => Ask(v => SeaTrip.CarryOn(p, ship, v)) });
            return acts;
        }

        /// <summary>The Helm page, for either wheel.</summary>
        private static Order HelmOrder(Ship ship, Villager aimed, Func<OrderPage> back) =>
            new Order { Name = "Helm", Tip = HelmTip, Pic = VillagerIcons.Find(IcoHelm), Opens = () => HelmOrders(ship, aimed, back) };

        private static OrderPage HelmOrders(Ship ship, Villager aimed, Func<OrderPage> back)
        {
            int[] places = { N, NE, E, S, SE, SW, NW, W };
            var page = new OrderPage { Title = "Helm", Pic = VillagerIcons.Find(IcoHelm), Back = back };
            List<HelmAct> acts = HelmActs(Player.m_localPlayer, ship, aimed);
            for (int i = 0; i < acts.Count && i < places.Length; i++)
                page.At[places[i]] = new Order { Name = acts[i].Label, Tip = acts[i].Tip, Pic = VillagerIcons.Find(acts[i].Icon), Run = acts[i].Run, Dim = acts[i].Dim, Now = acts[i].Now };
            return page;
        }
    }
}
