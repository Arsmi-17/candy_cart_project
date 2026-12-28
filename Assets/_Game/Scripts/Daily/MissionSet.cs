using System.Collections.Generic;
using UnityEngine;

namespace CandyKart.Daily
{
    /// <summary>The pool daily missions are picked from. Built by DailyBuilder.</summary>
    [CreateAssetMenu(menuName = "Candy Kart/Mission Set", fileName = "MissionSet")]
    public sealed class MissionSet : ScriptableObject
    {
        public MissionTemplate[] templates = new MissionTemplate[0];

        public static MissionSet Create(params MissionTemplate[] templates)
        {
            MissionSet set = CreateInstance<MissionSet>();
            set.templates = templates;
            return set;
        }

        public MissionTemplate Find(string id)
        {
            if (string.IsNullOrEmpty(id) || templates == null) return null;
            foreach (MissionTemplate t in templates)
                if (t != null && t.id == id) return t;
            return null;
        }

        /// <summary>Templates of one difficulty, in asset order.</summary>
        public List<MissionTemplate> Of(MissionDifficulty difficulty)
        {
            var list = new List<MissionTemplate>();
            if (templates == null) return list;
            foreach (MissionTemplate t in templates)
                if (t != null && t.difficulty == difficulty && !string.IsNullOrEmpty(t.id)) list.Add(t);
            return list;
        }
    }
}
