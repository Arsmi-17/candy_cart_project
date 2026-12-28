using UnityEngine;

namespace CandyKart.Data
{
    /// <summary>Every mode, in card order. The first is Classic, the fallback for anything locked or unknown.</summary>
    [CreateAssetMenu(menuName = "Candy Kart/Mode Set", fileName = "ModeSet")]
    public sealed class ModeSet : ScriptableObject
    {
        public ModeDef[] modes = new ModeDef[0];

        public ModeDef Classic => modes != null && modes.Length > 0 ? modes[0] : null;

        public ModeDef Find(string id)
        {
            if (modes == null || string.IsNullOrEmpty(id)) return null;
            foreach (ModeDef m in modes)
                if (m != null && m.id == id) return m;
            return null;
        }

        /// <summary>The mode to play for a saved choice: Classic if it is unknown or still locked.</summary>
        public ModeDef Resolve(string id, int level)
        {
            ModeDef mode = Find(id);
            return mode != null && mode.IsUnlocked(level) ? mode : Classic;
        }
    }
}
