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
    }

    [Serializable]
    public sealed class SeatPlayer
    {
        public int slot;
        public string name;
        /// <summary>"host" | "joined" | "picking" | "ready" | "racing" | "out".</summary>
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
        /// <summary>"owned" | "buy" | "short".</summary>
        public string state;
    }

    /// <summary>The JSON one phone gets with its screen (PocketConsole/controller reads it).</summary>
    [Serializable]
    public sealed class SeatScreen
    {
        // Every screen.
        public int slot;
        public string name;
        public bool host;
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

        public static string Seat(PartyLobby lobby, int slot, IPartyRound round, bool signedIn, Func<string, int> priceOf) =>
            JsonUtility.ToJson(Build(lobby, slot, round, signedIn, priceOf));

        /// <param name="round">The round in play, or null outside a race and its results.</param>
        /// <param name="priceOf">A kart body's shop price.</param>
        public static SeatScreen Build(PartyLobby lobby, int slot, IPartyRound round, bool signedIn, Func<string, int> priceOf)
        {
            PartySeat seat = lobby?.Seat(slot);
            PlayerProfile profile = seat?.Profile;
            var screen = new SeatScreen
            {
                slot = slot,
                name = NameOf(seat, slot),
                host = slot == 1,
                coins = profile != null ? profile.Coins : 0,
                signedIn = signedIn,
            };
            if (lobby == null || seat == null) return screen;

            screen.players = Players(lobby, round);
            screen.kart = seat.BodyId;
            screen.kartState = KartState(PartyKarts.StateOf(profile, seat.BodyId));
            screen.ready = seat.Ready;
            screen.shop = Shop(profile, priceOf);

            if (round != null && slot <= round.PlayerCount)
            {
                screen.gates = round.Gates(slot);
                screen.place = round.PlaceOf(slot);
                if (screen.place > 0)
                {
                    PartyReward reward = PartyRewards.For(screen.place, screen.gates);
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
                case PartyPhase.Garage: return seat.Ready ? "ready" : "picking";
                case PartyPhase.Racing:
                case PartyPhase.Results:
                    if (round == null || seat.Slot > round.PlayerCount) return "joined";
                    return round.IsSeatAlive(seat.Slot) ? "racing" : "out";
                default: return seat.Slot == 1 ? "host" : "joined";
            }
        }

        private static string KartState(PartyKartState state) => state switch
        {
            PartyKartState.Free => "free",
            PartyKartState.Owned => "owned",
            _ => "locked",
        };

        private static SeatShopItem[] Shop(PlayerProfile profile, Func<string, int> priceOf)
        {
            int coins = profile != null ? profile.Coins : 0;
            var items = new SeatShopItem[PartyKarts.Order.Length];
            for (int i = 0; i < items.Length; i++)
            {
                string id = PartyKarts.Order[i];
                int price = priceOf != null ? priceOf(id) : 0;
                bool owned = profile != null ? profile.Owns(id) : StarterItems.IsStarter(id);
                items[i] = new SeatShopItem
                {
                    id = id,
                    price = price,
                    state = owned ? "owned" : coins >= price ? "buy" : "short",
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
                PartyReward reward = PartyRewards.For(place, gates);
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
