using System.Collections.Generic;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>The save map of each phone seat (slots 1-4).</summary>
    public interface ISeatSaveStore
    {
        bool Ready(int slot);
        bool SignedIn(int slot);
        string Get(int slot, string key);
        void Set(int slot, string key, string value);
        void Flush(int slot);
    }

    /// <summary>The seats' saves as the platform holds them, through the GameHubBridge.</summary>
    public sealed class HubSeatSaveStore : ISeatSaveStore
    {
        private static GameHubBridge Hub => GameHubBridge.Instance;

        public bool Ready(int slot) => Hub != null && Hub.PocketSaveReady(slot);
        public bool SignedIn(int slot) => Hub != null && Hub.PocketSaveSignedIn(slot);
        public string Get(int slot, string key) => Hub != null ? Hub.PocketGetString(slot, key) : "";

        public void Set(int slot, string key, string value)
        {
            if (Hub != null) Hub.PocketSetString(slot, key, value);
        }

        public void Flush(int slot)
        {
            if (Hub != null) Hub.PocketFlush(slot);
        }
    }

    /// <summary>
    /// Each party seat's profile, on that phone player's own save (their normal Candy Karts save).
    /// Nothing is written for a seat before its save has arrived, or the player's profile would be
    /// replaced by an empty one: rewards are held and applied on top of it when it does. The same
    /// holds for a save that is there but cannot be read, backup included.
    /// </summary>
    public sealed class PocketSeatProfiles
    {
        private const int Seats = 4;

        private readonly ISeatSaveStore _store;
        // Index = slot; 0 is unused.
        private readonly PlayerProfile[] _profiles = new PlayerProfile[Seats + 1];
        private readonly List<PartyReward>[] _held = new List<PartyReward>[Seats + 1];

        public PocketSeatProfiles(ISeatSaveStore store) => _store = store;

        /// <summary>
        /// The seat's profile; a fresh one, never written, until its save arrives and can be read.
        /// </summary>
        public PlayerProfile Get(int slot) =>
            (Valid(slot) && _store.Ready(slot) ? Arrived(slot) : null) ?? Fresh();

        /// <summary>The seat's save arrived or was replaced: re-read it and apply anything held.</summary>
        public void OnSaveArrived(int slot)
        {
            if (!Valid(slot)) return;
            _profiles[slot] = null;
            ApplyHeld(slot);
        }

        public void Reward(int slot, PartyReward reward)
        {
            if (!Valid(slot)) return;
            (_held[slot] ??= new List<PartyReward>()).Add(reward);
            ApplyHeld(slot);
        }

        /// <summary>Buys on the seat's own coins; Invalid until its save has arrived and can be read.</summary>
        public PurchaseResult Buy(int slot, ShopCatalog.ItemDef item, int level)
        {
            if (!Valid(slot) || !_store.Ready(slot)) return PurchaseResult.Invalid;
            ApplyHeld(slot);
            PlayerProfile profile = Arrived(slot);
            if (profile == null) return PurchaseResult.Invalid;
            PurchaseResult result = ShopRules.TryBuy(profile, item, level);
            if (result == PurchaseResult.Bought) Write(slot);
            return result;
        }

        /// <summary>True once the seat's save has arrived (it may still be unreadable).</summary>
        public bool Ready(int slot) => Valid(slot) && _store.Ready(slot);

        /// <summary>
        /// True when the seat's save is here and readable and no reward is still held, so every
        /// reward given so far is on the player's profile.
        /// </summary>
        public bool Saved(int slot)
        {
            if (!Valid(slot) || !_store.Ready(slot) || Arrived(slot) == null) return false;
            return _held[slot] == null || _held[slot].Count == 0;
        }

        /// <summary>False for a guest phone, whose save is never kept.</summary>
        public bool SignedIn(int slot) => Valid(slot) && _store.SignedIn(slot);

        /// <summary>
        /// A new player sat in this seat: drop what was cached or held for the last one. Writes nothing.
        /// </summary>
        public void Reset(int slot)
        {
            if (!Valid(slot)) return;
            _profiles[slot] = null;
            _held[slot] = null;
        }

        /// <summary>Forgets the seat; the higher seats move down one, as the platform renumbers.</summary>
        public void Leave(int slot)
        {
            if (!Valid(slot)) return;
            for (int i = slot; i < Seats; i++)
            {
                _profiles[i] = _profiles[i + 1];
                _held[i] = _held[i + 1];
            }
            _profiles[Seats] = null;
            _held[Seats] = null;
        }

        private static bool Valid(int slot) => slot >= 1 && slot <= Seats;

        private static PlayerProfile Fresh()
        {
            var profile = new PlayerProfile();
            profile.Sanitise();
            return profile;
        }

        /// <summary>The cached profile of a seat whose save is here; null when it cannot be read.</summary>
        private PlayerProfile Arrived(int slot) => _profiles[slot] ??= Read(slot);

        /// <summary>
        /// The profile, else its backup, else (nothing stored: a guest or a new player) a fresh one.
        /// Null when something is stored that neither key can give back: writing would destroy it.
        /// </summary>
        private PlayerProfile Read(int slot)
        {
            string main = _store.Get(slot, SaveSystem.ProfileKeyName);
            return SaveSystem.ParseProfile(main)
                   ?? SaveSystem.ParseProfile(_store.Get(slot, SaveSystem.BackupKeyName))
                   ?? (string.IsNullOrWhiteSpace(main) ? Fresh() : null);
        }

        private void ApplyHeld(int slot)
        {
            if (!_store.Ready(slot)) return;
            PlayerProfile profile = Arrived(slot);
            List<PartyReward> held = _held[slot];
            if (profile == null || held == null) return;

            foreach (PartyReward reward in held) PartyRewards.Apply(profile, reward);
            _held[slot] = null;
            Write(slot);
        }

        /// <summary>Keeps the last value that parses as the backup, then writes, as SaveSystem.Save does.</summary>
        private void Write(int slot)
        {
            string previous = _store.Get(slot, SaveSystem.ProfileKeyName);
            if (SaveSystem.ParseProfile(previous) != null) _store.Set(slot, SaveSystem.BackupKeyName, previous);
            _store.Set(slot, SaveSystem.ProfileKeyName, JsonUtility.ToJson(_profiles[slot]));
            _store.Flush(slot);
        }
    }
}
