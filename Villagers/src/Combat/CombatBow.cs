using HarmonyLib;
using UnityEngine;

namespace Villagers
{
    /// <summary>
    /// 0.37.0: archers draw a bow like a player holding the attack button. Ideas from Offline Companions Reborn by Maddhattr
    /// (MIT), written fresh for this mod.
    ///
    /// Before this, a villager's arrow went off at once with no draw, which the game shoots as a weak, wide arrow. Now:
    /// - The draw: Attack.StartDraw, then the game's own draw timer (Humanoid.m_attackDrawTime) counts up every frame with the
    ///   draw pose, and the arrow is let go with StartAttack, so the game sets the spread, speed and damage from the draw.
    ///   Their Levels skill shortens the draw.
    /// - How far to draw: a full draw at range; close in, just enough that the spread still lands; when the enemy is rushing
    ///   in, or stamina is low and the enemy is close, the least draw (`BowMinDraw`).
    /// - Stamina: drawing costs stamina each second (half once fully drawn). A villager that can't afford the draw waits for
    ///   half its stamina back first; running dry mid-draw lets the arrow go if it's drawn enough, otherwise drops it.
    /// - Aim: only lets go when facing the enemy and nothing solid is between its eyes or bow hand and the enemy; aims ahead
    ///   of a moving enemy and a little high for a long shot.
    /// - A clear shot: blocked by a tree or rock, it steps to the side (up to 6 m, over safe ground) to find a clear line.
    /// </summary>
    internal partial class CombatDriver
    {
        private static readonly AccessTools.FieldRef<Humanoid, float> s_drawTime = DrawTimeRef();
        private static AccessTools.FieldRef<Humanoid, float> DrawTimeRef()
        {
            try { return AccessTools.FieldRefAccess<Humanoid, float>("m_attackDrawTime"); }
            catch { return null; }
        }

        private bool m_drawing;
        private float m_drawWantAt;
        private float m_drawStartedAt;
        private float m_drawJitter = 1f;
        private bool m_looseNow;
        private bool m_bowResting;
        private Vector3 m_shotSpot;
        private float m_shotSpotUntil;
        private float m_shotSpotNextTry;

        private static bool BowOn => VillagerConfig.BowDraw.Value && s_drawTime != null;
        private static float MinDraw => Mathf.Clamp(VillagerConfig.BowMinDraw.Value, 0.2f, 1f);

        private static bool NeedsDraw(ItemDrop.ItemData w) => w?.m_shared?.m_attack != null && w.m_shared.m_attack.m_bowDraw;

        private float StamShare => V.m_food.MaxStamina > 0f ? V.m_food.Stamina / V.m_food.MaxStamina : 1f;

        /// <summary>Seconds to a full draw: the bow's own time, shortened up to 60 % by their skill (with `Levels` on).</summary>
        private float FullDrawSeconds(ItemDrop.ItemData w) => Mathf.Max(0.1f, w.m_shared.m_attack.m_drawDurationMin) *
            (Leveling.On ? Mathf.Lerp(1f, 0.4f, Leveling.Factor(V)) : 1f);

        private float DrawDrain(ItemDrop.ItemData w)
        {
            if (!VillagerConfig.Stamina.Value) return 0f;
            float drain = w.m_shared.m_attack.m_drawStaminaDrain;
            if (drain <= 0f) return 0f;
            return drain * (1f - 0.33f * SkillFactor);
        }

        private float DrawPct(ItemDrop.ItemData w)
        {
            if (!m_drawing) return 0f;
            try { return Mathf.Clamp01(V.m_humanoid.GetAttackDrawPercentage()); } catch { return 0f; }
        }

        /// <summary>Every frame: the draw timer, the pose and the stamina, like the player's own bow.</summary>
        private void BowMaintain(float dt)
        {
            if (!m_drawing) return;
            Humanoid h = V.m_humanoid;
            ItemDrop.ItemData w = h.GetCurrentWeapon();
            if (w == null || !NeedsDraw(w) || h.IsBlocking() || Time.time - m_drawWantAt > 1f || Target == null) { BowCancel(); return; }
            float drain = DrawDrain(w);
            float pct = DrawPct(w);
            if (drain > 0f)
            {
                float use = drain * dt * (pct >= 1f ? 0.5f : 1f);
                if (V.m_food.Stamina < use)
                {
                    if (pct >= MinDraw) { m_looseNow = true; return; }
                    if (VLog.On) VLog.Job(V, "combat", "out of breath mid-draw: lets the string go");
                    m_bowResting = true;
                    BowCancel();
                    return;
                }
                V.m_food.UseStamina(use);
            }
            // The game reads the draw from this timer against the bow's own draw time; the skill makes it run faster.
            float scale = Mathf.Max(0.1f, w.m_shared.m_attack.m_drawDurationMin) / FullDrawSeconds(w);
            s_drawTime(h) = s_drawTime(h) + dt * scale;
            pct = DrawPct(w);
            ZSyncAnimation anim = h.GetComponent<ZSyncAnimation>();
            string state = w.m_shared.m_attack.m_drawAnimationState;
            if (anim != null && !string.IsNullOrEmpty(state))
            {
                anim.SetBool(state, true);
                anim.SetFloat("drawpercent", pct);
            }
        }

        /// <summary>Lets go of the string without shooting.</summary>
        private void BowCancel()
        {
            if (!m_drawing) return;
            m_drawing = false;
            m_looseNow = false;
            Humanoid h = V.m_humanoid;
            if (h == null) return;
            if (s_drawTime != null) s_drawTime(h) = 0f;
            string state = h.GetCurrentWeapon()?.m_shared?.m_attack?.m_drawAnimationState;
            ZSyncAnimation anim = h.GetComponent<ZSyncAnimation>();
            if (anim != null && !string.IsNullOrEmpty(state)) anim.SetBool(state, false);
        }

        /// <summary>Like a player, it doesn't start a draw it can't finish: it waits for half its stamina back first.</summary>
        private bool TooTiredToDraw(ItemDrop.ItemData w, float dist)
        {
            if (!VillagerConfig.Stamina.Value) return false;
            if (m_bowResting)
            {
                if (StamShare < 0.5f) return true;
                m_bowResting = false;
            }
            bool far = dist >= VillagerConfig.BowFullDrawRange.Value;
            float need = DrawDrain(w) * FullDrawSeconds(w) * (far ? 1f : MinDraw) + 1f;
            if (V.m_food.Stamina < need || (far && StamShare < Mathf.Clamp01(VillagerConfig.StaminaReserve.Value)))
            {
                m_bowResting = true;
                if (VLog.On) VLog.Job(V, "combat", $"too tired to draw ({V.m_food.Stamina:0} stamina): getting its breath");
                return true;
            }
            return false;
        }

        /// <summary>How far to draw before letting go.</summary>
        private float ReleaseAt(ItemDrop.ItemData w, float dist)
        {
            if (m_looseNow) return 0f;
            float min = MinDraw;
            float fullRange = VillagerConfig.BowFullDrawRange.Value;
            if (dist < fullRange && VillagerConfig.Stamina.Value && StamShare < Mathf.Clamp01(VillagerConfig.StaminaReserve.Value)) return min; // low on breath, close
            Vector3 toMe = Flat(V.transform.position - Target.transform.position);
            float closing = Vector3.Dot(Target.GetVelocity(), toMe);
            if (dist < 8f && closing > 1f)
            {
                float left = (1f - DrawPct(w)) * FullDrawSeconds(w);
                if ((dist - 2f) / closing < left) return min; // it's rushing in: shoot now
            }
            if (dist >= fullRange) return 1f;
            // Close: just enough draw that the spread (the game's, from the bow and arrow) still lands on it.
            Attack a = w.m_shared.m_attack;
            ItemDrop.ItemData ammo = V.m_humanoid.GetAmmoItem();
            float drawn = a.m_projectileAccuracy + (ammo?.m_shared?.m_attack?.m_projectileAccuracy ?? 0f);
            float undrawn = a.m_projectileAccuracyMin + (ammo?.m_shared?.m_attack?.m_projectileAccuracyMin ?? 0f);
            float allowed = Mathf.Atan2(Mathf.Max(0.3f, Target.GetRadius()), Mathf.Max(0.5f, dist)) * Mathf.Rad2Deg;
            float need = 1f;
            if (undrawn > drawn + 0.01f && allowed > drawn)
            {
                float s = Mathf.Clamp01((undrawn - allowed) / (undrawn - drawn));
                need = s * s;
            }
            return Mathf.Clamp(need * m_drawJitter, min, 1f);
        }

        /// <summary>Where to aim: ahead of a moving enemy, a little high for a long shot.</summary>
        private Vector3 AimPoint(ItemDrop.ItemData w)
        {
            Vector3 at = Target.GetCenterPoint();
            if (!VillagerConfig.BowLead.Value) return at;
            Attack a = w.m_shared.m_attack;
            float speed = Mathf.Lerp(Mathf.Max(5f, a.m_projectileVelMin), Mathf.Max(5f, a.m_projectileVel), DrawPct(w));
            Vector3 eye = V.m_humanoid.GetEyePoint();
            float t = Mathf.Min(1.5f, Vector3.Distance(eye, at) / speed);
            Vector3 vel = Target.GetVelocity();
            vel.y = 0f;
            at += vel * t;
            at.y += Mathf.Min(2f, 0.5f * 9.81f * t * t * 0.5f);
            return at;
        }

        /// <summary>Nothing solid between its eyes, or its bow hand, and the enemy.</summary>
        private bool ClearBowLine(Vector3 standAt, Character c)
        {
            Vector3 to = c.GetCenterPoint();
            Vector3 eye = standAt + Vector3.up * 1.6f;
            Vector3 dir = Flat(to - standAt);
            Vector3 hand = standAt + Vector3.up * 1.3f + dir * 0.3f;
            return !Physics.Linecast(eye, to, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(hand, to, Mover.SolidMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// The bow, each frame it wants to shoot: starts a draw, and lets the arrow go once drawn far enough, facing the enemy
        /// and with a clear line. True while the bow is busy (drawing or just shot).
        /// </summary>
        private bool BowTick(ItemDrop.ItemData w, float dist, bool canShoot)
        {
            Humanoid h = V.m_humanoid;
            if (!m_drawing)
            {
                if (!canShoot || h.InAttack() || h.IsBlocking() || Time.time < m_nextSwing) return false;
                if (TooTiredToDraw(w, dist)) { V.SetStatus($"getting its breath before drawing at {Name(Target)}"); return true; }
                bool started;
                try { started = w.m_shared.m_attack.StartDraw(h, w); } catch { started = false; }
                if (!started) return false; // no arrows: the normal swing code will see that too
                SetBlock(false);
                m_drawing = true;
                m_looseNow = false;
                m_drawStartedAt = Time.time;
                m_drawJitter = Random.Range(0.9f, 1.1f);
                s_drawTime(h) = 0.0001f;
                try { w.m_shared.m_holdStartEffect.Create(h.transform.position, Quaternion.identity, h.transform); } catch { }
            }
            m_drawWantAt = Time.time;
            V.m_ai.LookAt(AimPoint(w));
            if (DrawPct(w) < ReleaseAt(w, dist)) return true;
            if (!canShoot || !Facing(Target, 15f) || !ClearBowLine(V.transform.position, Target)) return true; // drawn: hold it
            float pct = DrawPct(w);
            bool shot = h.StartAttack(Target, false);
            if (VLog.On) VLog.Job(V, "combat", $"{(shot ? "shot" : "couldn't shoot")} at {Name(Target)} at {pct * 100f:0}% draw after {Time.time - m_drawStartedAt:0.0} s");
            BowCancel();
            if (shot)
            {
                m_lastOwnSwingAt = Time.time;
                m_nextSwing = Time.time + 0.2f;
            }
            return true;
        }

        /// <summary>
        /// No clear line from here: a spot up to 6 m to either side, at about the same distance, with a clear line and safe
        /// ground. Zero when there's none (it then closes in as before). Kept for 2 s once found.
        /// </summary>
        private Vector3 ClearShotSpot()
        {
            if (Time.time < m_shotSpotUntil && m_shotSpot != Vector3.zero) return m_shotSpot;
            if (Time.time < m_shotSpotNextTry) return Vector3.zero;
            m_shotSpotNextTry = Time.time + 1f;
            Vector3 me = V.transform.position;
            Vector3 toT = Flat(Target.transform.position - me);
            Vector3 side = Vector3.Cross(Vector3.up, toT);
            float[] offs = { 2.5f, -2.5f, 4.5f, -4.5f, 6f, -6f };
            foreach (float o in offs)
            {
                Vector3 dir = side * Mathf.Sign(o);
                float len = Mathf.Abs(o);
                if (!SafeStep(me, dir, len)) continue;
                Vector3 spot = me + dir * len;
                if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) spot = hit.point;
                if (!ClearBowLine(spot, Target)) continue;
                m_shotSpot = spot;
                m_shotSpotUntil = Time.time + 2f;
                if (VLog.On) VLog.Job(V, "combat", $"no clear shot at {Name(Target)}: stepping {len:0} m to the side");
                return spot;
            }
            m_shotSpot = Vector3.zero;
            return Vector3.zero;
        }
    }
}
