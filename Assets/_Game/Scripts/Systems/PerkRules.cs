using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>
    /// What an equipped kart body's perk does to a run. These three are the only ways a perk
    /// reaches the game: coins, power-up durations and the start shield. Never points
    /// (PerkTests.Perks_have_no_say_in_points).
    /// </summary>
    public static class PerkRules
    {
        /// <summary>Coins after the body's perk: Treasure Hunter adds perkValue, rounded up.</summary>
        public static int Coins(int baseCoins, ShopCatalog.ItemDef body)
        {
            if (baseCoins <= 0 || body == null || body.perk != KartPerk.CoinBonus) return baseCoins;
            return Mathf.CeilToInt(baseCoins * body.perkValue - 1e-4f);
        }

        /// <summary>How long a power-up lasts after the body's perk.</summary>
        public static float Duration(PowerUpKind kind, float seconds, ShopCatalog.ItemDef body)
        {
            if (body == null || seconds <= 0f) return seconds;
            return body.perk switch
            {
                KartPerk.MagnetLonger when kind == PowerUpKind.Magnet => seconds * body.perkValue,
                KartPerk.PowerUpLonger => seconds * body.perkValue,
                _ => seconds,
            };
        }

        /// <summary>Bubble Guard: the run starts with a Sprinkle Shield up.</summary>
        public static bool StartsShielded(ShopCatalog.ItemDef body) =>
            body != null && body.perk == KartPerk.StartShield;
    }
}
