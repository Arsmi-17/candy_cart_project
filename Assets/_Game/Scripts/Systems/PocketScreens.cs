using System;
using System.Collections.Generic;
using UnityEngine;
using CandyKart.Data;

namespace CandyKart.Systems
{
    /// <summary>What the phone screens read about the round in play (PartyRace; a fake in tests).</summary>
    public interface IPartyRound
    {
        /// <summary>Seats in the round; joined seats above this arrived late and wait.</summary>
        int PlayerCount { get; }
        int WinnerSlot { get; }
        bool IsSeatAlive(int slot);
        int Gates(int slot);
        int PlaceOf(int slot);
        /// <summary>The seat was away when the race began: out from the start, and it earns nothing.</summary>
        bool SatOut(int slot);
    }

    [Serializable]
    public sealed class SeatPlayer
    {
        public int slot;
        public string name;
        /// <summary>"host" | "joined" | "away" | "picking" | "ready" | "racing" | "out".</summary>
        public string state;
        /// <summary>The seat's current body id (PartyKarts.Order), so phones can draw its kart.</summary>
        public string kart;
        /// <summary>The seat's gates this round; 0 outside a race or for a late joiner.</summary>
        public int gates;
    }

    [Serializable]
    public sealed class SeatRank
    {
        public int place;
        public int slot;
        public string name;
        /// <summary>The seat's body id, so phones can draw the winner's kart.</summary>
        public string kart;
        public int gates;
        public int coins;
        public int xp;
    }

    [Serializable]
    public sealed class SeatShopItem
    {
        public string id;
        public int price;
        /// <summary>"owned" | "buy" | "short" | "locked" (the seat's level is below <see cref="level"/>).</summary>
        public string state;
        /// <summary>The level the kart unlocks at (the catalog's unlockLevel); 0 when it is not level-locked.</summary>
        public int level;
    }

    /// <summary>The JSON one phone gets with its screen (PocketConsole/controller reads it).</summary>
    [Serializable]
    public sealed class SeatScreen
    {
        // Every screen.
        public int slot;
        public string name;
        public bool host;
        public int hostSlot = 1;
        public int coins;
        public SeatPlayer[] players = Array.Empty<SeatPlayer>();

        // Garage.
        public string kart;
        /// <summary>"free" | "owned" | "locked".</summary>
        public string kartState;
        public bool ready;

        // Race and out.
        public int gates;
        public int place;
        public int rewardCoins;
        public int rewardXp;
        public bool signedIn;
        /// <summary>The seat's save is here and readable and no reward is still held: rewards are on the profile.</summary>
        public bool saved;

        // Results.
        public SeatRank[] ranks = Array.Empty<SeatRank>();
        public int winner;

        // Shop.
        public SeatShopItem[] shop = Array.Empty<SeatShopItem>();

        // Solo screens.
        public string mode;
        public int points;
        public int reviveCost;
        public bool canRevive;
        public bool canWatchAd;
    }

    /// <summary>What a seat's own save says, for its screen.</summary>
    public readonly struct SeatSave
    {
        public readonly bool SignedIn;
        /// <summary>Its save is here and readable and no reward is held (PocketSeatProfiles.Saved).</summary>
        public readonly bool Saved;
        /// <summary>The player's level, for the shop's level locks.</summary>
        public readonly int Level;

        public SeatSave(bool signedIn, bool saved, int level)
        {
            SignedIn = signedIn;
            Saved = saved;
            Level = level;
        }
    }

    /// <summary>Pure builders for the Pocket Console phone screens.</summary>
    public static class PocketScreens
    {
        /// <summary>Every control the phones can send (pocket.controller.json declares the same).</summary>
        public static readonly string[] Controls =
        {
            "start", "left", "right", "pause", "resume", "home", "revive", "decline", "again",
            "kart_prev", "kart_next", "ready", "unready",
            "shop", "back", "buy_body_scooter", "buy_body_buggy", "buy_body_pod", "buy_body_luxe",
            "leave",
        };

        public const string BuyPrefix = "buy_";

        /// <summary>The PocketSchema JSON: one button per control.</summary>
        public static string Schema()
        {
            var parts = new string[Controls.Length];
            for (int i = 0; i < Controls.Length; i++) parts[i] = "{\"id\":\"" + Controls[i] + "\"}";
            return "{\"buttons\":[" + string.Join(",", parts) + "]}";
        }

        /// <summary>The screen a seat shows while a party is on (not for a seat that pressed LEAVE).</summary>
        /// <param name="inRound">The seat races in the current round (false = it joined late).</param>
        public static string PartyScreen(PartyPhase phase, bool inRound, bool alive, bool paused, bool shopping)
        {
            switch (phase)
            {
                case PartyPhase.Garage: return "party_garage";
                case PartyPhase.Racing:
                    if (!inRound) return "party_wait";
                    if (paused) return "party_paused";
                    return alive ? "party_race" : shopping ? "party_shop" : "party_out";
                case PartyPhase.Results:
                    if (!inRound) return "party_wait";
                    return shopping ? "party_shop" : "party_over";
                default: return "lobby";
            }
        }

        public static string Seat(PartyLobby lobby, int slot, IPartyRound round, SeatSave save, Func<string, ShopCatalog.ItemDef> itemOf) =>
            JsonUtility.ToJson(Build(lobby, slot, round, save, itemOf));

        /// <param name="round">The round in play, or null outside a race and its results.</param>
        /// <param name="save">What the seat's own save says: signed in, saved, level.</param>
        /// <param name="itemOf">A kart body's shop item (price and unlock level), or null.</param>
        public static SeatScreen Build(PartyLobby lobby, int slot, IPartyRound round, SeatSave save, Func<string, ShopCatalog.ItemDef> itemOf)
        {
            bool signedIn = save.SignedIn;
            PartySeat seat = lobby?.Seat(slot);
            PlayerProfile profile = seat?.Profile;
            var screen = new SeatScreen
            {
                slot = slot,
                name = NameOf(seat, slot),
                host = slot == (lobby != null ? lobby.Host : 1),
                hostSlot = lobby != null ? lobby.Host : 1,
                coins = profile != null ? profile.Coins : 0,
                signedIn = signedIn,
                saved = save.Saved,
            };
            if (lobby == null || seat == null) return screen;

            screen.players = Players(lobby, round);
            screen.kart = seat.BodyId;
            screen.kartState = KartState(PartyKarts.StateOf(profile, seat.BodyId));
            screen.ready = seat.Ready;
            screen.shop = Shop(profile, save.Level, itemOf);

            if (round != null && slot <= round.PlayerCount)
            {
                screen.gates = round.Gates(slot);
                screen.place = round.PlaceOf(slot);
                if (screen.place > 0)
                {
                    PartyReward reward = PartyRewards.Earned(round, slot);
                    screen.rewardCoins = reward.Coins;
                    screen.rewardXp = reward.Xp;
                }
            }
            if (round != null && lobby.Phase == PartyPhase.Results)
            {
                screen.ranks = Ranks(lobby, round);
                screen.winner = round.WinnerSlot;
            }
            return screen;
        }

        private static string NameOf(PartySeat seat, int slot) =>
            seat != null && seat.Joined && !string.IsNullOrWhiteSpace(seat.Name) ? seat.Name : "P" + slot;

        private static SeatPlayer[] Players(PartyLobby lobby, IPartyRound round)
        {
            var players = new List<SeatPlayer>();
            for (int slot = 1; slot <= 4; slot++)
            {
                PartySeat seat = lobby.Seat(slot);
                if (seat == null || !seat.Joined) continue;
                players.Add(new SeatPlayer
                {
                    slot = slot,
                    name = NameOf(seat, slot),
                    state = StateOf(lobby, seat, round),
                    kart = seat.BodyId,
                    gates = round != null && slot <= round.PlayerCount ? round.Gates(slot) : 0,
                });
            }
            return players.ToArray();
        }

        private static string StateOf(PartyLobby lobby, PartySeat seat, IPartyRound round)
        {
            switch (lobby.Phase)
            {
                case PartyPhase.Lobby when seat.Away:
                case PartyPhase.Garage when seat.Away: return "away";
                case PartyPhase.Garage: return seat.Ready ? "ready" : "picking";
                case PartyPhase.Racing:
                case PartyPhase.Results:
                    if (round == null || seat.Slot > round.PlayerCount) return "joined";
                    return round.IsSeatAlive(seat.Slot) ? "racing" : "out";
                default: return seat.Slot == lobby.Host ? "host" : "joined";
            }
        }

        private static string KartState(PartyKartState state) => state switch
        {
            PartyKartState.Free => "free",
            PartyKartState.Owned => "owned",
            _ => "locked",
        };

        /// <summary>Each kart's card, in ShopRules.StateOf's order: owned, level lock, then coins.</summary>
        private static SeatShopItem[] Shop(PlayerProfile profile, int level, Func<string, ShopCatalog.ItemDef> itemOf)
        {
            int coins = profile != null ? profile.Coins : 0;
            var items = new SeatShopItem[PartyKarts.Order.Length];
            for (int i = 0; i < items.Length; i++)
            {
                string id = PartyKarts.Order[i];
                ShopCatalog.ItemDef def = itemOf?.Invoke(id);
                int price = def != null ? def.price : 0;
                bool owned = profile != null ? profile.Owns(id) : StarterItems.IsStarter(id);
                bool locked = !owned && def != null && level < def.unlockLevel;
                items[i] = new SeatShopItem
                {
                    id = id,
                    price = price,
                    state = owned ? "owned" : locked ? "locked" : coins >= price ? "buy" : "short",
                    level = locked ? def.unlockLevel : 0,
                };
            }
            return items;
        }

        private static SeatRank[] Ranks(PartyLobby lobby, IPartyRound round)
        {
            var ranks = new List<SeatRank>();
            for (int slot = 1; slot <= round.PlayerCount; slot++)
            {
                PartySeat seat = lobby.Seat(slot);
                if (seat == null || !seat.Joined) continue;
                int place = round.PlaceOf(slot);
                int gates = round.Gates(slot);
                PartyReward reward = PartyRewards.Earned(round, slot);
                ranks.Add(new SeatRank { place = place, slot = slot, name = NameOf(seat, slot), kart = seat.BodyId, gates = gates, coins = reward.Coins, xp = reward.Xp });
            }
            // Undecided places (0) go last; ties keep slot order.
            ranks.Sort((a, b) =>
            {
                int pa = a.place > 0 ? a.place : int.MaxValue, pb = b.place > 0 ? b.place : int.MaxValue;
                return pa != pb ? pa.CompareTo(pb) : a.slot.CompareTo(b.slot);
            });
            return ranks.ToArray();
        }
    }
}
