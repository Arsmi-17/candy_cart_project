using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Gameplay;

namespace CandyKart.Systems
{
    /// <summary>
    /// The Party round flow on Pocket Console (Docs/superpowers/specs/2027-01-01-pocket-party-design.md):
    /// lobby, garage, race, each player's own game over and shop, results. Seats are slots 1-4 and
    /// follow the platform's renumbering when a phone leaves. The controller routes phone events
    /// here and pushes every seat's screen when <see cref="Changed"/> fires.
    /// </summary>
    public sealed class PocketPartyFlow
    {
        private sealed class SeatFlags
        {
            /// <summary>This round's reward has been given (each seat is rewarded once a round).</summary>
            public bool Rewarded;
            public bool Shopping;
            /// <summary>
            /// The phone pressed LEAVE or went back to Pocket Console's menu. It shows "left" and its
            /// lobby seat is away until the phone opens the controls again or the platform removes it.
            /// </summary>
            public bool Left;
        }

        private const int Seats = 4;

        private readonly PartyLobby _lobby = new PartyLobby();
        private readonly PocketSeatProfiles _profiles;
        private readonly SeatFlags[] _flags = new SeatFlags[Seats + 1];
        private PartyRace _race;
        private bool _finished;
        private bool _leaving;
        private bool _held;

        public PocketPartyFlow(ISeatSaveStore store)
        {
            _profiles = new PocketSeatProfiles(store);
            for (int i = 0; i <= Seats; i++) _flags[i] = new SeatFlags();
            _lobby.Changed += Notify;
        }

        /// <summary>Something any phone shows has changed.</summary>
        public event Action Changed;

        public PartyLobby Lobby => _lobby;
        public PartyRace Race => _race;

        /// <summary>A garage, race or results is on: every seat shows a party screen.</summary>
        public bool Active => _lobby.Phase != PartyPhase.Lobby || _race != null;

        public bool HasLeft(int slot) => Flags(slot)?.Left ?? false;

        public void Dispose()
        {
            _lobby.Changed -= Notify;
            Unhook();
        }

        // ---- Phones arriving and leaving ---------------------------------------------------

        /// <summary>A new person took the seat: nothing cached for the last one is theirs.</summary>
        public void Join(int slot, string joinJson)
        {
            SeatFlags old = Flags(slot);
            if (old == null) return;
            Batch(() =>
            {
                // A repeated join on a seat in this round keeps its reward given: the seat is rewarded
                // once a round, whoever the platform says is sitting in it.
                bool inRound = _lobby.Seat(slot).Joined && _race != null && slot <= _race.PlayerCount;
                _profiles.Reset(slot);
                _lobby.SetProfile(slot, null); // the last player's karts must not ready a kart for this one
                _lobby.SetAway(slot, false);
                _flags[slot] = new SeatFlags { Rewarded = inRound && old.Rewarded };
                Seat(slot, joinJson);
            });
        }

        public void Reconnect(int slot, string joinJson)
        {
            PartySeat seat = _lobby.Seat(slot);
            if (seat == null) return;
            if (!seat.Joined) { Seat(slot, joinJson); return; }
            _lobby.Rename(slot, PocketSeatName.From(joinJson, slot));
            Notify(); // the phone needs its screen again even when nothing changed
        }

        private void Seat(int slot, string joinJson)
        {
            _lobby.Join(slot, PocketSeatName.From(joinJson, slot));
            if (_profiles.Ready(slot)) _lobby.SetProfile(slot, _profiles.Get(slot));
            Notify();
        }

        /// <summary>The seat's save arrived or was replaced.</summary>
        public void SaveArrived(int slot)
        {
            _profiles.OnSaveArrived(slot);
            _lobby.SetProfile(slot, _profiles.Get(slot));
            Notify();
        }

        /// <summary>
        /// The platform removed the phone. By now the SDK has already renumbered the seats' saves,
        /// so the profiles move first; the leaver cannot be rewarded any more (its save is gone; a
        /// LEAVE press rewards it while it is still here), then the race and the lobby follow.
        /// </summary>
        public void Leave(int slot)
        {
            if (Flags(slot) == null) return;
            Batch(() =>
            {
                _profiles.Leave(slot);
                for (int i = slot; i < Seats; i++) _flags[i] = _flags[i + 1];
                _flags[Seats] = new SeatFlags();

                _leaving = true;
                try { _race?.LeaveSeat(slot); }
                finally { _leaving = false; }

                _lobby.Leave(slot);
                if (_lobby.Count == 0 && Active) Home();
                else if (_lobby.Phase == PartyPhase.Garage && _lobby.AllReady) StartRace();
            });
        }

        /// <summary>
        /// The phone pressed LEAVE, or went back to Pocket Console's menu (back_to_browse). Only the
        /// platform can free a Pocket Console seat, so the seat stays, away: the party stops waiting
        /// for it and it sits out the race. The phone can come back with <see cref="Return"/>.
        /// </summary>
        public void RequestLeave(int slot)
        {
            SeatFlags flags = Flags(slot);
            if (flags == null || flags.Left) return;
            Batch(() =>
            {
                flags.Left = true;
                flags.Shopping = false;
                _lobby.Unready(slot);
                _lobby.SetAway(slot, true);
                // Out now, as a one-seat row, so the reward is saved while the phone is still here.
                _race?.Forfeit(slot);
                // The garage may have been waiting only for this seat.
                if (_lobby.Phase == PartyPhase.Garage && _lobby.AllReady) StartRace();
                Notify();
            });
        }

        /// <summary>
        /// The phone opened the controls (controller_ready, sent on every load). An away seat comes
        /// back: it rejoins the lobby or the garage, and during a race it watches as a seat that is out.
        /// Any seat gets its screen again, since a reloaded controller starts from the platform's copy.
        /// </summary>
        public void Return(int slot)
        {
            SeatFlags flags = Flags(slot);
            PartySeat seat = _lobby.Seat(slot);
            if (flags == null || seat == null || !seat.Joined) return;
            Batch(() =>
            {
                flags.Left = false;
                _lobby.SetAway(slot, false);
                Notify();
            });
        }

        // ---- Controls ----------------------------------------------------------------------

        /// <summary>START from the host in the menu with two or more phones.</summary>
        public bool OpenGarage() => _lobby.OpenGarage();

        /// <summary>A control from a phone while <see cref="Active"/>.</summary>
        public void HandleControl(int slot, string control)
        {
            SeatFlags flags = Flags(slot);
            if (flags == null || flags.Left) return;
            if (control == "leave") { RequestLeave(slot); return; }

            switch (_lobby.Phase)
            {
                case PartyPhase.Garage:
                    if (control == "kart_prev") _lobby.Browse(slot, -1);
                    else if (control == "kart_next") _lobby.Browse(slot, 1);
                    else if (control == "unready") _lobby.Unready(slot);
                    else if (control == "ready" && _lobby.TryReady(slot) && _lobby.AllReady) StartRace();
                    break;
                case PartyPhase.Racing:
                    if (_race == null) break;
                    if (control == "left") _race.Steer(slot, -1);
                    else if (control == "right") _race.Steer(slot, 1);
                    else if (slot == _lobby.Host && control == "pause" && !_race.IsPaused) _race.TogglePause();
                    else if (slot == _lobby.Host && control == "resume" && _race.IsPaused) _race.TogglePause();
                    else Shop(slot, control);
                    break;
                case PartyPhase.Results:
                    if (slot == _lobby.Host && control == "again") Again();
                    else if (slot == _lobby.Host && control == "home") Home();
                    else Shop(slot, control);
                    break;
            }
        }

        /// <summary>
        /// The platform asked to pause the game: pauses a race that is on or counting down, and
        /// never resumes a paused one. False when no race is on.
        /// </summary>
        public bool Pause()
        {
            if (_race == null) return false;
            if ((_race.IsRunning || _race.IsCountingDown) && !_race.IsPaused) _race.TogglePause();
            return true;
        }

        private void StartRace()
        {
            if (_race != null || _lobby.Phase != PartyPhase.Garage || !_lobby.AllReady) return;
            // Seats are packed from 1, so the race's seat numbers are the lobby's. An away seat keeps
            // its number in the race and is out from the start (unrewarded: it never raced).
            var looks = new KartLookData[_lobby.Seated];
            for (int i = 0; i < looks.Length; i++)
            {
                PartySeat seat = _lobby.Seat(i + 1);
                looks[i] = KartAppearance.For(seat.Profile ?? new PlayerProfile(), seat.BodyId, SeatColors.For(i + 1));
            }
            PartyRace race = PartyRace.Begin(looks);
            if (race == null)
            {
                Debug.LogWarning("[PocketParty] The race could not start: the game is not on its menu.");
                return;
            }
            _race = race;
            _race.Changed += OnRaceChanged;
            _race.SeatEliminated += OnSeatEliminated;
            _finished = false;
            foreach (SeatFlags flags in _flags) { flags.Rewarded = false; flags.Shopping = false; }
            _lobby.BeginRace();
            for (int slot = 1; slot <= looks.Length; slot++)
            {
                if (!_lobby.Seat(slot).Away) continue;
                _flags[slot].Rewarded = true;
                _race.SitOut(slot);
            }
        }

        // Both hold the screens until the lobby has moved on, so no phone flashes "party_wait".
        private void Again() => Batch(() =>
        {
            ClearShopping();
            _race?.ReturnToMenu();
            if (!_lobby.OpenGarage()) _lobby.BackToLobby();
        });

        private void Home() => Batch(() =>
        {
            ClearShopping();
            _race?.ReturnToMenu();
            _lobby.BackToLobby();
        });

        /// <summary>The phone shop: only for a seat that is out, or once the round is over.</summary>
        private void Shop(int slot, string control)
        {
            bool open = _race != null && slot <= _race.PlayerCount &&
                        (_lobby.Phase == PartyPhase.Results || !_race.IsSeatAlive(slot));
            if (!open) return;
            SeatFlags flags = _flags[slot];
            if (control == "shop") flags.Shopping = true;
            else if (control == "back") flags.Shopping = false;
            else if (control.StartsWith(PocketScreens.BuyPrefix, StringComparison.Ordinal)) Buy(slot, control.Substring(PocketScreens.BuyPrefix.Length));
            else return;
            Notify();
        }

        private void Buy(int slot, string bodyId)
        {
            if (Array.IndexOf(PartyKarts.Order, bodyId) < 0) return;
            ShopCatalog catalog = KartAppearance.Catalog;
            ShopCatalog.ItemDef item = catalog != null ? catalog.Find(bodyId) : null;
            if (item == null) return;
            _profiles.Buy(slot, item, LevelOf(_profiles.Get(slot)));
        }

        /// <summary>The player's level, as the shop reads it (1 when the game's config is not loaded).</summary>
        private static int LevelOf(PlayerProfile profile)
        {
            GameManager game = GameManager.Instance;
            int xp = profile != null ? profile.TotalXp : 0;
            return game != null && game.Config != null ? game.Config.Levels.LevelFor(xp) : 1;
        }

        // ---- Race events -------------------------------------------------------------------

        private void OnSeatEliminated(int slot)
        {
            // A phone the platform removed: its save is gone and the slot is already someone else's.
            if (_leaving) return;
            Reward(slot);
        }

        private void OnRaceChanged()
        {
            if (PartyRace.Active == null && _race != null)
            {
                Unhook();
                _race = null;
            }
            else if (_race != null && _race.IsOver && !_finished)
            {
                _finished = true;
                // The winner, and anyone the race never knocked out, are rewarded at the finish.
                for (int slot = 1; slot <= _race.PlayerCount; slot++) Reward(slot);
                _lobby.ShowResults();
            }
            Notify();
        }

        private void Reward(int slot)
        {
            SeatFlags flags = Flags(slot);
            if (_race == null || flags == null || flags.Rewarded) return;
            flags.Rewarded = true;
            PartyReward reward = PartyRewards.Earned(_race, slot);
            if (reward.Coins > 0 || reward.Xp > 0) _profiles.Reward(slot, reward);
        }

        private void Unhook()
        {
            if (_race == null) return;
            _race.Changed -= OnRaceChanged;
            _race.SeatEliminated -= OnSeatEliminated;
        }

        // ---- Screens -----------------------------------------------------------------------

        /// <summary>
        /// The party screen and payload for a seat; false when the seat is on a solo screen
        /// (no party on and it has not pressed LEAVE).
        /// </summary>
        public bool ScreenFor(int slot, out string screen, out SeatScreen data)
        {
            screen = null;
            data = null;
            SeatFlags flags = Flags(slot);
            if (flags == null || (!flags.Left && !Active)) return false;
            data = Build(slot);
            if (flags.Left) { screen = "left"; return true; }
            bool inRound = _race != null && slot <= _race.PlayerCount;
            screen = PocketScreens.PartyScreen(_lobby.Phase, inRound, inRound && _race.IsSeatAlive(slot),
                                               _race != null && _race.IsPaused, flags.Shopping);
            return true;
        }

        /// <summary>The seat's payload, also the base of the solo screens.</summary>
        public SeatScreen Build(int slot)
        {
            var save = new SeatSave(_profiles.SignedIn(slot), _profiles.Saved(slot), LevelOf(_profiles.Get(slot)));
            return PocketScreens.Build(_lobby, slot, _race, save, ItemOf);
        }

        private static ShopCatalog.ItemDef ItemOf(string id)
        {
            ShopCatalog catalog = KartAppearance.Catalog;
            return catalog != null ? catalog.Find(id) : null;
        }

        private void ClearShopping()
        {
            foreach (SeatFlags flags in _flags) flags.Shopping = false;
        }

        private SeatFlags Flags(int slot) => slot >= 1 && slot <= Seats ? _flags[slot] : null;

        /// <summary>Runs a change that passes through in-between states, then pushes once.</summary>
        private void Batch(Action change)
        {
            bool outer = _held;
            _held = true;
            try { change(); }
            finally { _held = outer; }
            Notify();
        }

        private void Notify()
        {
            if (!_held) Changed?.Invoke();
        }
    }
}
