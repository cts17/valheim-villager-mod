namespace Villagers
{
    /// <summary>The game's text box, asking for a villager's new name. Only whoever hired them can give one.</summary>
    internal class RenameBox : TextReceiver
    {
        private readonly Villager m_v;

        private RenameBox(Villager v) { m_v = v; }

        public static void Ask(Villager v)
        {
            if (v == null || !v.IsMine(Player.m_localPlayer) || TextInput.instance == null) return;
            TextInput.instance.RequestText(new RenameBox(v), "Name", NameRules.MaxLength);
        }

        public string GetText() => m_v != null ? m_v.VName : "";

        public void SetText(string text)
        {
            string name = NameRules.Clean(text);
            if (m_v == null || !m_v.IsMine(Player.m_localPlayer) || name.Length == 0 || name == m_v.VName) return;
            if (m_v.IsRunHere) Looks.RPC_Pick(m_v, "name", name);
            else m_v.m_nview.InvokeRPC(Looks.PickRpc, "name", name);
        }
    }

    /// <summary>The same for a settlement. Left empty, it goes back to having no name.</summary>
    internal class SettlementNameBox : TextReceiver
    {
        private readonly SettlementBanner m_stone;

        private SettlementNameBox(SettlementBanner b) { m_stone = b; }

        public static void Ask(SettlementBanner b)
        {
            if (b != null && TextInput.instance != null) TextInput.instance.RequestText(new SettlementNameBox(b), "Settlement name", NameRules.MaxLength);
        }

        public string GetText() => m_stone ? m_stone.GivenName : "";

        public void SetText(string text)
        {
            if (!m_stone) return;
            m_stone.GiveName(text);
            Roster.AskSoon(1.5f);
        }
    }
}
