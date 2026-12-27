namespace Villagers
{
    /// <summary>
    /// When a player goes down instead of dying, what finishes them, and which companion breaks off from a fight to help
    /// them up. No game in here, so the tests can run it.
    /// </summary>
    internal static class DownRules
    {
        /// <summary>The first seconds on the ground, and the first back on your feet: nothing hurts you.</summary>
        public const float Grace = 3f;
        /// <summary>With this little time left somebody goes, whatever they're fighting: enough for the run and the 3 s beside you.</summary>
        public const float LastChance = 35f;
        /// <summary>Down, holding the Use key this long (seconds) dies at once.</summary>
        public const float GiveUpHold = 1f;
        /// <summary>In deep water or lava this long (seconds) while down: gone.</summary>
        public const float SinkAfter = 2f;
        /// <summary>Your own followers come from this far (metres), other villagers from VillagerRange.</summary>
        public const float FollowerRange = 40f, VillagerRange = 20f;

        internal struct Fall
        {
            public bool Enabled;
            public string Cause;      // the game's name for the kind of hit (HitData.HitType), or null
            public bool Sinking;      // swimming, or in lava
            public bool Helpers;      // somebody who could come
            public bool EvenAlone;    // PlayerDownAlone
        }

        /// <summary>
        /// Deaths nobody could help with: over the edge of the world, drowning, the boiling sea, and the game's own way to
        /// end it (the die command).
        /// </summary>
        public static bool Hopeless(string cause)
        {
            switch (cause)
            {
                case "Self":
                case "EdgeOfWorld":
                case "Drowning":
                case "AshlandsOcean": return true;
                default: return false;
            }
        }

        /// <summary>Down for a while (true), or dead at once as in the plain game.</summary>
        public static bool GoesDown(Fall f) =>
            f.Enabled && !Hopeless(f.Cause) && !f.Sinking && (f.Helpers || f.EvenAlone);

        /// <summary>
        /// A hit on a player who is down: true when it finishes them. Only a creature's does, or another player's when both
        /// have PvP on, and not in the first seconds. Fire, poison, falls and friends' stray swings do nothing.
        /// </summary>
        public static bool Finishes(string cause, float downFor, bool byCreature, bool byFoe) =>
            Hopeless(cause) || (downFor >= Grace && (byCreature || byFoe));

        /// <summary>What a companion knows when a player is down and there may be a fight on.</summary>
        internal struct Aid
        {
            public bool Fighting;       // enemies about: a fight is on
            public bool Reviver;        // the path that helps first and fights after
            public bool Nearest;        // the first in line of those who could go
            public bool Taken;          // someone else is already on their way
            public bool Already;        // this one is
            public bool Hounded;        // an enemy is after this one
            public bool EnemyBy;        // an enemy stands by the fallen
            public bool OthersFight;    // somebody else is there to keep it busy
            public float Health;        // 0 to 1
            public float SecondsLeft;
        }

        /// <summary>Whether this companion goes to help now.</summary>
        public static bool Goes(Aid a)
        {
            if (a.SecondsLeft <= LastChance) return a.Already || a.Nearest;   // now or never
            if (a.Taken && !a.Already) return false;                          // one is enough, the rest keep fighting
            if (!a.Fighting) return a.Already || a.Nearest;
            if (a.Reviver) return true;
            if (!a.Already && !a.Nearest) return false;
            if (a.Hounded || a.Health < 0.25f) return false;                  // kneeling with something at your back gets nobody up
            return !a.EnemyBy || a.OthersFight;
        }

        /// <summary>The order they'd go in, smaller first: the nearest, but a healer or a Reviver from a bit further off.</summary>
        public static float Turn(float distance, bool healer, bool reviver) => distance - (reviver ? 15f : healer ? 8f : 0f);
    }

    /// <summary>
    /// What a helper has lost while helping a friend up. Small hits are borne; it stops once they add up to a fifth of the
    /// helper's full health. Mending in between doesn't make up for them.
    /// </summary>
    internal struct HelpHits
    {
        public const float Bears = 0.2f;
        private float m_last, m_lost;

        public void Start(float health) { m_last = health; m_lost = 0f; }

        /// <summary>Call as it goes on. True once it's too much.</summary>
        public bool TooMuch(float health, float max)
        {
            if (health < m_last) m_lost += m_last - health;
            m_last = health;
            return m_lost > 0f && m_lost >= max * Bears;
        }
    }

    /// <summary>
    /// A key held on purpose. It counts from a press seen while watching: one held already when the watching began, or while
    /// typing, does nothing until it's been let go. Letting go starts it over.
    /// </summary>
    internal struct HeldKey
    {
        private bool m_letGo;
        public float For { get; private set; }

        /// <summary>Once a frame. True once it has been held long enough.</summary>
        public bool Tick(bool held, bool blocked, float dt, float need)
        {
            if (blocked) { m_letGo = false; For = 0f; return false; }
            if (!held) { m_letGo = true; For = 0f; return false; }
            if (!m_letGo) return false;
            For += dt;
            return For >= need;
        }
    }
}
