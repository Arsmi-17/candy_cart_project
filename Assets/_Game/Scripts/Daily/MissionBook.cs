using System.Collections.Generic;
using CandyKart.Systems;

namespace CandyKart.Daily
{
    /// <summary>
    /// Today's three missions in the profile: picked by UTC date, claimed for coins and XP, a chest
    /// for all three, one reroll a day. Changes the profile only; the caller saves.
    /// </summary>
    public static class MissionBook
    {
        public const int Slots = 3;
        /// <summary>Per slot: easy, medium, hard.</summary>
        public static readonly int[] Coins = { 50, 80, 120 };
        public static readonly int[] Xp = { 20, 40, 60 };
        public const int ChestCoins = 150;

        /// <summary>
        /// Makes sure the profile holds today's three. A new day starts fresh; an earlier day (the
        /// clock moved back) keeps what is there; a slot whose template is gone is picked again.
        /// </summary>
        public static void Ensure(PlayerProfile p, MissionSet set, int today)
        {
            if (set == null) return;
            p.Missions ??= new List<MissionSlot>();
            bool fresh = p.MissionDayNumber < 0 || today > p.MissionDayNumber || p.Missions.Count != Slots;
            if (fresh)
            {
                int day = System.Math.Max(today, p.MissionDayNumber);
                p.Missions.Clear();
                for (int i = 0; i < Slots; i++)
                    p.Missions.Add(new MissionSlot { TemplateId = PickId(set, day, (MissionDifficulty)i) });
                p.MissionDayNumber = day;
                p.MissionChestClaimed = false;
                return;
            }
            for (int i = 0; i < Slots; i++)
            {
                MissionSlot slot = p.Missions[i] ??= new MissionSlot();
                if (set.Find(slot.TemplateId) != null) continue;
                slot.TemplateId = PickId(set, p.MissionDayNumber, (MissionDifficulty)i);
                slot.Progress = 0;
                slot.Claimed = false;
            }
        }

        /// <summary>The template a date gives for a difficulty; "" when the pool has none.</summary>
        public static string PickId(MissionSet set, int day, MissionDifficulty difficulty, string exclude = null)
        {
            List<MissionTemplate> list = set.Of(difficulty);
            if (!string.IsNullOrEmpty(exclude)) list.RemoveAll(t => t.id == exclude);
            if (list.Count == 0) return "";
            uint h = unchecked((uint)(day * 31 + (int)difficulty) * 2654435761u);
            return list[(int)((h >> 16) % (uint)list.Count)].id;
        }

        public static MissionTemplate TemplateAt(PlayerProfile p, MissionSet set, int slot) =>
            set != null && p.Missions != null && slot >= 0 && slot < p.Missions.Count && p.Missions[slot] != null
                ? set.Find(p.Missions[slot].TemplateId)
                : null;

        public static bool IsDone(PlayerProfile p, MissionSet set, int slot)
        {
            MissionTemplate t = TemplateAt(p, set, slot);
            return t != null && p.Missions[slot].Progress >= t.target;
        }

        /// <summary>Done and waiting to be tapped.</summary>
        public static bool IsClaimable(PlayerProfile p, MissionSet set, int slot) =>
            IsDone(p, set, slot) && !p.Missions[slot].Claimed;

        public static (int coins, int xp) Claim(PlayerProfile p, MissionSet set, int slot)
        {
            if (!IsClaimable(p, set, slot)) return (0, 0);
            p.Missions[slot].Claimed = true;
            int coins = Coins[slot], xp = Xp[slot];
            p.AddCoins(coins);
            p.TotalXp = (int)System.Math.Min(int.MaxValue, (long)p.TotalXp + xp);
            return (coins, xp);
        }

        public static bool ChestReady(PlayerProfile p)
        {
            if (p.MissionChestClaimed || p.Missions == null || p.Missions.Count != Slots) return false;
            foreach (MissionSlot s in p.Missions)
                if (s == null || !s.Claimed) return false;
            return true;
        }

        public static int ClaimChest(PlayerProfile p)
        {
            if (!ChestReady(p)) return 0;
            p.MissionChestClaimed = true;
            p.AddCoins(ChestCoins);
            return ChestCoins;
        }

        /// <summary>Today's reroll is unused and the slot is not claimed. Asking does not spend it.</summary>
        public static bool CanReroll(PlayerProfile p, int today, int slot) =>
            p.RerollUsedDay != today && p.Missions != null && slot >= 0 && slot < p.Missions.Count &&
            p.Missions[slot] != null && !p.Missions[slot].Claimed;

        /// <summary>Swaps the slot for another mission of the same difficulty and spends today's reroll.</summary>
        public static bool Reroll(PlayerProfile p, MissionSet set, int today, int slot)
        {
            if (set == null || !CanReroll(p, today, slot)) return false;
            string id = PickId(set, today, (MissionDifficulty)slot, p.Missions[slot].TemplateId);
            if (string.IsNullOrEmpty(id)) return false;
            p.Missions[slot].TemplateId = id;
            p.Missions[slot].Progress = 0;
            p.RerollUsedDay = today;
            return true;
        }
    }
}
