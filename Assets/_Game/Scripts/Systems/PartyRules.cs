using System;
using UnityEngine;

namespace CandyKart.Systems
{
    /// <summary>
    /// The pure rules of Pocket Console Party mode
    /// (Docs/superpowers/specs/2027-01-01-pocket-party-design.md).
    /// </summary>
    public enum PartyKartState
    {
        /// <summary>Anyone may race it in a party.</summary>
        Free,
        /// <summary>A premium body this player has bought.</summary>
        Owned,
        Locked,
    }

    /// <summary>Which kart bodies a seat can race.</summary>
    public static class PartyKarts
    {
        /// <summary>The bodies in the order the lobby cycles through them.</summary>
        public static readonly string[] Order = { "body_tub", "body_scooter", "body_buggy", "body_pod", "body_luxe" };

        public static bool IsFreeInParty(string bodyId) =>
            bodyId == "body_tub" || bodyId == "body_scooter" || bodyId == "body_buggy";

        public static PartyKartState StateOf(PlayerProfile profile, string bodyId)
        {
            if (IsFreeInParty(bodyId)) return PartyKartState.Free;
            bool owned = Array.IndexOf(Order, bodyId) >= 0 && profile != null && profile.Owns(bodyId);
            return owned ? PartyKartState.Owned : PartyKartState.Locked;
        }

        public static bool CanRace(PlayerProfile profile, string bodyId) =>
            StateOf(profile, bodyId) != PartyKartState.Locked;
    }

    /// <summary>What one seat earns from one round.</summary>
    public readonly struct PartyReward
    {
        public int Coins { get; }
        public int Xp { get; }

        public PartyReward(int coins, int xp)
        {
            Coins = coins;
            Xp = xp;
        }
    }

    public static class PartyRewards
    {
        /// <param name="place">1-based; 0 = no place (a draw row), which earns no bonus.</param>
        /// <param name="gates">Gates the seat cleared.</param>
        public static PartyReward For(int place, int gates)
        {
            int bonus = place switch { 1 => 30, 2 => 15, 3 => 5, _ => 0 };
            gates = Mathf.Max(0, gates);
            return new PartyReward(gates * 2 + bonus, Mathf.Max(5, gates * 3) + bonus);
        }

        /// <summary>What the seat earns this round: nothing for a seat that sat the race out.</summary>
        public static PartyReward Earned(IPartyRound round, int slot) =>
            round == null || round.SatOut(slot) ? new PartyReward(0, 0) : For(round.PlaceOf(slot), round.Gates(slot));

        public static void Apply(PlayerProfile profile, PartyReward reward)
        {
            if (profile == null) return;
            profile.AddCoins(reward.Coins);
            profile.TotalXp = (int)Math.Min(int.MaxValue, (long)profile.TotalXp + Mathf.Max(0, reward.Xp));
        }
    }

    /// <summary>The name shown for a seat: from the phone's join data, else P1-P4.</summary>
    public static class PocketSeatName
    {
        public const int MaxChars = 12;

        [Serializable]
        private sealed class JoinData
        {
            public string displayName;
            public string username;
        }

        public static string From(string joinJson, int slot)
        {
            JoinData data = Parse(joinJson);
            return Clean(data?.displayName) ?? Clean(data?.username) ?? "P" + slot;
        }

        private static JoinData Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<JoinData>(json); }
            catch (ArgumentException) { return null; } // not JSON
        }

        /// <summary>Trimmed and cut to length; null when there is nothing to show.</summary>
        private static string Clean(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            name = name.Trim();
            if (name.Length <= MaxChars) return name;
            // Never leave half of a surrogate pair (an emoji) at the cut.
            int length = char.IsHighSurrogate(name[MaxChars - 1]) ? MaxChars - 1 : MaxChars;
            return name.Substring(0, length).Trim();
        }
    }

    /// <summary>Each seat's helmet colour; the phone shows the same (PocketConsole/controller/controller.js).</summary>
    public static class SeatColors
    {
        /// <summary>Slots are 1-4; any other slot is white.</summary>
        public static Color32 For(int slot) => slot switch
        {
            1 => new Color32(0xFF, 0x4D, 0x4D, 0xFF),
            2 => new Color32(0xFF, 0xA2, 0x33, 0xFF),
            3 => new Color32(0xFF, 0xD6, 0x33, 0xFF),
            4 => new Color32(0x5A, 0xD4, 0x69, 0xFF),
            _ => new Color32(0xFF, 0xFF, 0xFF, 0xFF),
        };

        public static string Hex(int slot) => "#" + ColorUtility.ToHtmlStringRGB(For(slot));
    }
}
