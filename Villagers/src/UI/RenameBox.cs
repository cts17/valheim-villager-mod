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
}
