using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Villagers
{
    // 0.106.0: part of Villager, split out of Villager.cs unchanged: falling, the once-a-second slow tick and its chores.
    public partial class Villager
    {
        // ---------- falling (0.26.0) ----------
        // The game only gives players fall damage. Same rule here: from the highest point of a fall, every metre past 4
        // takes a sixteenth of 100 damage (20 m or more: 100). A jump of more than 30 m in one frame is a teleport, a
        // portal or a carry, not a fall, so it starts the count again, as do water and being knocked out.

        private float m_fallTop = float.NaN;
        private Vector3 m_lastPos;

        private void TrackFall()
        {
            Vector3 p = transform.position;
            bool jumped = (p - m_lastPos).sqrMagnitude > 900f;
            m_lastPos = p;
            if (!VillagerConfig.FallDamage.Value || jumped || m_humanoid.InWater() || KnockOut.IsDown(this) || m_pose.Active)
            {
                m_fallTop = float.NaN;
                return;
            }
            if (!m_humanoid.IsOnGround())
            {
                if (float.IsNaN(m_fallTop) || p.y > m_fallTop) m_fallTop = p.y;
                return;
            }
            if (float.IsNaN(m_fallTop)) return;
            float fall = m_fallTop - p.y;
            m_fallTop = float.NaN;
            if (fall <= 4f) return;
            var hit = new HitData();
            hit.m_damage.m_damage = Mathf.Clamp01((fall - 4f) / 16f) * 100f * LevelPerks.FallFactor(this); // 0.122.0: half from level 10
            hit.m_hitType = HitData.HitType.Fall;
            hit.m_point = p;
            hit.m_dir = Vector3.down;
            m_humanoid.Damage(hit);
            if (VLog.On) VLog.Job(this, "combat", $"fell {fall:0.0} m, {hit.m_damage.m_damage:0} damage", 1f);
        }

        private void SlowTick()
        {
            m_food.Tick(1f);
            Leveling.Tick(this); // 0.20.0: writes experience that has waited
            long tq = PerfMeter.Begin();
            Requests.OwnerTick(this); // 0.29.0: posts what it needs, every 20 s
            PerfMeter.End(PerfMeter.Slot.Requests, tq);

            m_houseTimer -= 1f;
            if (m_houseTimer <= 0f)
            {
                m_houseTimer = 10f;
                long th = PerfMeter.Begin();
                Houses.Tick(this);
                PerfMeter.End(PerfMeter.Slot.Houses, th);
            }

            long te = PerfMeter.Begin();
            long tr = PerfMeter.Begin();
            if (m_packDirty && PackReady)
            {
                m_packDirty = false;
                // 0.99.0: the pack changes on every fetch and store; dress again only when its gear changed (or something
                // worn left it, or a new role or lock asked for it).
                int sig = GearSig();
                bool missing = !m_gearForce && sig == m_gearSig && WornMissing();
                // 0.124.4: the pack read again from its saved data holds new copies of the same items, so what they wear
                // looked "gone" and they dressed from scratch several times a second (villager_perf: 274 a minute). Point
                // what they wear at its copy instead, which costs next to nothing.
                if (missing && RepointWorn()) missing = WornMissing();
                if (m_gearForce || sig != m_gearSig || missing)
                {
                    PerfMeter.Redressed(m_gearForce ? 0 : sig != m_gearSig ? 1 : 2); // 0.120.1: why, for villager_perf
                    m_gearForce = false;
                    m_gearSig = sig;
                    ValidateEquipment();
                    EquipBest();
                }
            }

            m_equipTimer += 1f;
            if (m_equipTimer >= 10f && !InCombat && PackReady)
            {
                m_equipTimer = 0f;
                // 0.118.0: only when something they dress by changed since the last dressing (their gear, what they
                // wear after a fight, day or night for a light, a job tool, their role). Otherwise it would change nothing.
                if (!m_dressKeySet || DressKey() != m_dressKey) { PerfMeter.Redressed(3); EquipBest(); }
            }
            PerfMeter.End(PerfMeter.Slot.EquipRedress, tr);
            if (PackReady)
            {
                long tf = PerfMeter.Begin();
                // 0.118.0: file only when the pack changed or what they wear did (weapons swap in fights).
                int worn = WornKey();
                if (m_fileDirty || worn != m_wornKey)
                {
                    m_fileDirty = false;
                    FileGear();     // 0.113.0: worn gear in its gear cells
                }
                PerfMeter.End(PerfMeter.Slot.EquipFile, tf);
                long tx = PerfMeter.Begin();
                UpkeepExtras(); // 0.113.0: what the trinket, ring and belt slots do
                PerfMeter.End(PerfMeter.Slot.EquipExtras, tx);
            }
            PerfMeter.End(PerfMeter.Slot.Equip, te);

            // 0.32.0: what they have equipped shows on their body, for everyone. Only with the pack ready
            // (before that they hold nothing and would show bare).
            m_looksTimer += 1f;
            if (PackReady && !m_packDirty && m_vis != null && (m_looksDirty || m_looksTimer >= 5f))
            {
                m_looksTimer = 0f;
                if (m_looksDirty || GearLooks.OutOfStep(m_vis, Zdo)) GearLooks.Force(m_humanoid, m_vis);
                m_looksDirty = false;
            }
            if (PackReady && !m_packDirty && m_vis != null) Looks.OwnerTick(this, m_humanoid, m_vis); // 0.126.0: job looks
            // 0.33.0: time at work, the work log and wages.
            if (CurrentMode == Mode.Work && m_brain != null && m_brain.ActiveName == "work") WorkLog.Add(this, "#worksec", 1);
            m_logTimer += 1f;
            if (m_logTimer >= 10f)
            {
                m_logTimer = 0f;
                WorkLog.Flush(this);
                Wages.Tick(this);
                Needs.Tick(this); // 0.58.0
                Bynames.Tick(this, m_brain != null && m_brain.ActiveName == "work", 10f); // 0.70.0
            }
            // 0.32.0: the pack carries the villager's id, so a tombstone it turns into later is still theirs.
            if (PackReady && m_packObj != null) m_packObj.SetVillagerUid(TombReclaim.EnsureUid(Zdo));

            if (CurrentMode == Mode.Follow)
            {
                Player owner = FindOwnerPlayer();
                GameObject want = owner ? owner.gameObject : null;
                if (m_ai.GetFollowTarget() != want) m_ai.SetFollowTarget(want);
                CatchUpSprint.Upkeep(this); // 0.111.0: a sprint that started while another game ran them, or nobody had them loaded
            }
        }
    }
}
