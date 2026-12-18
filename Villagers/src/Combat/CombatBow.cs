using System.Collections.Generic;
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
    ///   stamina for three draws first (0.126.0); running dry mid-draw lets the arrow go if it's drawn enough, otherwise drops it.
    /// - Aim: only lets go when facing the enemy and nothing solid is between its eyes or bow hand and the enemy; aims ahead
    ///   of a moving enemy and high enough for the arrow's drop (0.118.0: from its real speed and gravity, ArrowFlight).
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
        private string m_tiredWhy = "";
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
            return drain * Mathf.Min(1f - 0.33f * SkillFactor, LevelPerks.Has(V, 20) ? 0.5f : 1f); // 0.122.0: Seasoned at level 20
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
            if (w == null || !NeedsDraw(w) || h.IsBlocking() || Time.time - m_drawWantAt > 1f || Target == null)
            {
                // 0.124.4: why a draw was dropped, for the fight log
                FightLog.BowStep(V, w == null ? "draw dropped: no weapon in hand" : !NeedsDraw(w) ? "draw dropped: weapon in hand isn't a bow (" + w.m_shared.m_name + ")"
                    : h.IsBlocking() ? "draw dropped: blocking" : Target == null ? "draw dropped: no target" : "draw dropped: stopped aiming");
                BowCancel();
                return;
            }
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

        /// <summary>Like a player, it doesn't start a draw it can't finish: once out of breath it waits for enough for three
        /// full draws (0.126.0; it was half its stamina, which kept an archer with a big stamina pool out of a fight).</summary>
        private bool TooTiredToDraw(ItemDrop.ItemData w, float dist)
        {
            if (!VillagerConfig.Stamina.Value) return false;
            if (m_bowResting)
            {
                float back = Mathf.Min(V.m_food.MaxStamina * 0.5f, DrawDrain(w) * FullDrawSeconds(w) * 3f + 3f);
                m_tiredWhy = "waiting for stamina for three draws";
                if (V.m_food.Stamina < back) return true;
                m_bowResting = false;
            }
            bool far = dist >= VillagerConfig.BowFullDrawRange.Value;
            float need = DrawDrain(w) * FullDrawSeconds(w) * (far ? 1f : MinDraw) + 1f;
            if (V.m_food.Stamina < need || (far && StamShare < Mathf.Clamp01(VillagerConfig.StaminaReserve.Value)))
            {
                m_tiredWhy = V.m_food.Stamina < need ? $"a draw needs {need:0} stamina, its most is {V.m_food.MaxStamina:0}" : "keeping its stamina reserve";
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

        /// <summary>
        /// Where to aim: ahead of a moving enemy, and high enough for the arrow's drop. 0.118.0: from the arrow's real
        /// speed at the draw it will let go at and its real gravity (BetterArchery's, when villagers' arrows match it;
        /// ArrowFlight), solving the launch angle and flight time instead of a rough allowance, twice over so the lead
        /// uses the true flight time.
        /// </summary>
        private Vector3 AimPoint(ItemDrop.ItemData w)
        {
            Vector3 at = Target.GetCenterPoint();
            if (Pinned && Target.InWater()) at += Vector3.up * 0.4f; // 0.125.0: a serpent half under water
            if (!VillagerConfig.BowLead.Value) return at;
            Vector3 eye = V.m_humanoid.GetEyePoint();
            float dist = Vector3.Distance(eye, at);
            float pct = Mathf.Max(DrawPct(w), ReleaseAt(w, dist));
            float speed = ArrowFlight.Speed(w, pct);
            float g = ArrowFlight.Gravity(w, V.m_humanoid.GetAmmoItem());
            Vector3 vel = Target.GetVelocity();
            vel.y = 0f;
            Vector3 aim = at;
            float t = dist / speed;
            for (int pass = 0; pass < 2; pass++)
            {
                aim = at + vel * Mathf.Min(2f, t);
                Vector3 flat = aim - eye;
                float y = flat.y;
                flat.y = 0f;
                float x = flat.magnitude;
                if (x < 0.5f || g <= 0.01f) { t = Vector3.Distance(eye, aim) / speed; continue; }
                // the lower of the two angles that reach (x, y) at this speed and gravity
                float v2 = speed * speed;
                float root = v2 * v2 - g * (g * x * x + 2f * y * v2);
                float angle = root >= 0f ? Mathf.Atan((v2 - Mathf.Sqrt(root)) / (g * x)) : Mathf.PI / 4f; // out of reach: the farthest angle
                t = x / (speed * Mathf.Max(0.05f, Mathf.Cos(angle)));
                aim.y = eye.y + x * Mathf.Tan(angle);
            }
            return aim;
        }

        /// <summary>Nothing solid between its eyes, or its bow hand, and the enemy.</summary>
        private bool ClearBowLine(Vector3 standAt, Character c)
        {
            Vector3 to = c.GetCenterPoint();
            Vector3 eye = standAt + Vector3.up * 1.6f;
            Vector3 dir = Flat(to - standAt);
            Vector3 hand = standAt + Vector3.up * 1.3f + dir * 0.3f;
            return !Physics.Linecast(eye, to, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                && !Physics.Linecast(hand, to, Mover.SolidMask, QueryTriggerInteraction.Ignore)
                && !FriendInLine(hand, to, c); // 0.124.4: nor you, a villager or a tame in the way
        }

        private static int s_charMask;
        private static readonly RaycastHit[] s_lineHits = new RaycastHit[16];

        /// <summary>
        /// 0.124.4: a player, a villager or a tamed creature in the way of a shot from here to there (a 0.3 m wide line,
        /// stopping short of the target). Then it holds the shot, or steps aside for a clear line, instead of hitting them.
        /// </summary>
        private bool FriendInLine(Vector3 from, Vector3 to, Character target)
        {
            if (s_charMask == 0) s_charMask = LayerMask.GetMask("character", "character_net", "character_ghost", "character_noenv");
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 1f) return false;
            int n = Physics.SphereCastNonAlloc(from, 0.3f, d / len, s_lineHits, len - 0.5f, s_charMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider col = s_lineHits[i].collider;
                if (col == null) continue;
                Character c = col.GetComponentInParent<Character>();
                if (c == null || c == target || c == V.m_humanoid || c.IsDead()) continue;
                if (c is Player || c.IsTamed() || c.GetComponent<Villager>() != null) return true;
            }
            return false;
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
                // 0.124.4: each reason it doesn't draw goes to the fight log (once a second), to find where an archer stops
                if (!canShoot) { BowWhy("not drawing: too far (" + (dist < 30f ? "under 30 m" : dist < 40f ? "30-40 m" : dist < 60f ? "40-60 m" : "60 m+") + ")"); return false; }
                if (h.InAttack()) { BowWhy("not drawing: still in an attack"); return false; }
                if (h.IsBlocking()) { BowWhy("not drawing: blocking"); return false; }
                if (Time.time < m_nextSwing) return false;
                if (TooTiredToDraw(w, dist)) { BowWhy("not drawing: out of breath (" + m_tiredWhy + ")"); V.SetStatus($"getting its breath before drawing at {Name(Target)}"); return true; }
                bool started;
                try { started = w.m_shared.m_attack.StartDraw(h, w); }
                catch (System.Exception e)
                {
                    started = false;
                    BowWhy("couldn't draw: " + e.GetType().Name);
                    VLog.Once("bow-draw-" + e.GetType().Name, $"{V.VName} couldn't start drawing (another mod?): {e}");
                }
                if (!started)
                {
                    ItemDrop.ItemData ammo = h.GetAmmoItem();
                    BowWhy(ammo == null ? "couldn't draw: no arrows found" : "couldn't draw: the game said no");
                    return false; // no arrows: the normal swing code will see that too
                }
                FightLog.BowStep(V, "draws started");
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
            if (!canShoot || !Facing(Target, Pinned ? 17f : 15f) || !ClearBowLine(V.transform.position, Target)) // drawn: hold it
            {
                BowWhy(!canShoot ? "holding: too far" : !Facing(Target, Pinned ? 17f : 15f) ? "holding: not facing it"
                    : FriendInLine(V.transform.position + Vector3.up * 1.3f, Target.GetCenterPoint(), Target) ? "holding: a friend in the way" : "holding: no clear line");
                return true;
            }
            // 0.125.0: on a rolling deck, wait (up to a second) for the roll to ease
            if (Pinned && Rolling())
            {
                if (m_rollSince < 0f) m_rollSince = Time.time;
                if (Time.time - m_rollSince < 1f) { BowWhy("holding: the deck is rolling"); return true; }
            }
            m_rollSince = -1f;
            float pct = DrawPct(w);
            bool shot = h.StartAttack(Target, false);
            if (VLog.On) VLog.Job(V, "combat", $"{(shot ? "shot" : "couldn't shoot")} at {Name(Target)} at {pct * 100f:0}% draw after {Time.time - m_drawStartedAt:0.0} s");
            BowCancel();
            FightLog.BowStep(V, shot ? "shots" : "shots the game refused");
            if (shot)
            {
                m_lastOwnSwingAt = Time.time;
                m_nextSwing = Time.time + 0.2f;
                Specialisations.NoteShot(V, Target); // 0.124.0: Ranger
            }
            return true;
        }

        private float m_bowWhyAt;
        private string m_bowWhy;

        /// <summary>0.124.4: a reason the bow is waiting, counted in the fight log at most once a second per reason.</summary>
        private void BowWhy(string why)
        {
            if (why == m_bowWhy && Time.time < m_bowWhyAt) return;
            m_bowWhy = why;
            m_bowWhyAt = Time.time + 1f;
            FightLog.BowStep(V, why);
        }

        // ---------- 0.126.0: no clear line in a crowd ----------
        private Character m_blockedPick;
        private float m_blockedSince, m_crowdedUntil;

        /// <summary>
        /// 0.126.0: its pick has had no clear line for 1.5 s (a friend or a wall in the way): the nearest enemy it can shoot
        /// from here instead. None, in a dungeon, with friends in the way for 3 s and a melee weapon in its pack: it fights
        /// with that for 6 s (the weapon choice reads m_crowdedUntil), then tries the bow again.
        /// </summary>
        private static readonly float[] s_offs = { 2.5f, -2.5f, 4.5f, -4.5f, 6f, -6f, 8f, -8f };
        private static readonly float[] s_closer = { 4f, 8f }, s_closerIndoors = { 2f, 4f };
        private static readonly float[] s_indoorOffs = { 1.2f, -1.2f, 2.5f, -2.5f, 4.5f, -4.5f };

        private Character ArcherLine(Character pick, List<Threats.Entry> near, ref string reason)
        {
            if (Time.time < m_crowdedUntil) return pick;
            Vector3 me = V.transform.position;
            if (ClearBowLine(me, pick)) { m_blockedPick = null; return pick; }
            if (pick != m_blockedPick) { m_blockedPick = pick; m_blockedSince = Time.time; }
            float blocked = Time.time - m_blockedSince;
            if (blocked < 1.5f) return pick;
            float range = Mathf.Max(20f, VillagerConfig.BowShootRange.Value);
            Character best = null;
            float bestD = range;
            for (int i = 0; i < near.Count; i++)
            {
                Character c = near[i].C;
                if (c == null || c == pick || c.IsDead() || Harmless(c)) continue;
                float d = Dist(c);
                if (d >= bestD || !ClearBowLine(me, c)) continue;
                best = c; bestD = d;
            }
            if (best != null)
            {
                if (best != Target) FightLog.BowStep(V, "switched to an enemy it could see");
                reason = "a clear shot";
                return best;
            }
            if (blocked >= 3f && InDungeon(V.m_humanoid) && FriendInLine(me + Vector3.up * 1.3f, pick.GetCenterPoint(), pick)
                && CombatRole.BestMelee(V.Pack.GetAllItems()) != null)
            {
                m_crowdedUntil = Time.time + 6f;
                m_blockedPick = null;
                FightLog.BowStep(V, "friends in every line: melee for a while");
                if (VLog.On) VLog.Job(V, "combat", "friends in every line in a crowded corridor: its melee weapon for a while");
            }
            return pick;
        }

        /// <summary>
        /// No clear line from here: a spot up to 6 m to either side, at about the same distance, with a clear line and safe
        /// ground. Zero when there's none (it then closes in as before). Kept for 2 s once found.
        /// </summary>
        private Vector3 ClearShotSpot(float keepAway = 6f)
        {
            if (Time.time < m_shotSpotUntil && m_shotSpot != Vector3.zero) return m_shotSpot;
            if (Time.time < m_shotSpotNextTry) return Vector3.zero;
            m_shotSpotNextTry = Time.time + 1f;
            Vector3 me = V.transform.position;
            Vector3 toT = Flat(Target.transform.position - me);
            Vector3 side = Vector3.Cross(Vector3.up, toT);
            bool indoors = InDungeon(V.m_humanoid); // 0.126.0: a corridor has no room 2.5 m to the side
            float[] offs = indoors ? s_indoorOffs : s_offs;
            if (indoors) keepAway = Mathf.Min(keepAway, 3f);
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
                FightLog.BowStep(V, "moved for a clear line");
                return spot;
            }
            // 0.124.4: nothing to the side: a few steps closer, while that stays clear of it
            float dist = Geo.FlatLen(Target.transform.position - me);
            foreach (float len in indoors ? s_closerIndoors : s_closer)
            {
                if (dist - len < keepAway + 1f) break;
                Vector3 dir = toT.normalized;
                if (!SafeStep(me, dir, len)) continue;
                Vector3 spot = me + dir * len;
                if (Physics.Raycast(spot + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3.5f, Mover.SolidMask, QueryTriggerInteraction.Ignore)) spot = hit.point;
                if (!ClearBowLine(spot, Target)) continue;
                m_shotSpot = spot;
                m_shotSpotUntil = Time.time + 2.5f;
                FightLog.BowStep(V, "moved closer for a clear line");
                return spot;
            }
            m_shotSpot = Vector3.zero;
            return Vector3.zero;
        }
    }
}
