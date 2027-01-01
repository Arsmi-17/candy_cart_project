using System;

namespace CandyKart.Systems
{
    public enum PartyPhase
    {
        Lobby,
        Garage,
        Racing,
        Results,
    }

    /// <summary>One of the four places at the party.</summary>
    public sealed class PartySeat
    {
        public int Slot { get; internal set; }
        public string Name { get; internal set; }
        public bool Joined { get; internal set; }
        public int KartIndex { get; internal set; }
        public bool Ready { get; internal set; }
        /// <summary>
        /// The phone stepped out of the controls (LEAVE, or back to Pocket Console's menu). It still
        /// holds its Pocket Console seat, which only the platform can free, but the party does not
        /// wait for it: it is not counted, cannot ready and sits out races until the phone comes back.
        /// </summary>
        public bool Away { get; internal set; }
        /// <summary>Null until the player's save arrives; only the free karts can race until then.</summary>
        public PlayerProfile Profile { get; internal set; }
        public string BodyId => PartyKarts.Order[KartIndex];

        /// <summary>The player has cycled karts, so a late save must not move their pick.</summary>
        internal bool Browsed;

        internal PartySeat(int slot) => Slot = slot;
    }

    /// <summary>
    /// Who is at the party, what they picked and which screen the party is on. Slots are 1-4.
    /// </summary>
    public sealed class PartyLobby
    {
        private const int MaxSeats = 4;
        private const int MinPlayers = 2;

        private readonly PartySeat[] seats = new PartySeat[MaxSeats];

        public PartyLobby()
        {
            for (int i = 0; i < MaxSeats; i++) seats[i] = new PartySeat(i + 1);
        }

        /// <summary>Raised once after each call that changed something.</summary>
        public event Action Changed;

        public PartyPhase Phase { get; private set; }

        /// <summary>Joined seats that are not away: the players the party plays with.</summary>
        public int Count
        {
            get
            {
                int count = 0;
                foreach (PartySeat seat in seats)
                    if (seat.Joined && !seat.Away) count++;
                return count;
            }
        }

        /// <summary>
        /// The seat that runs the show (START, pause, play again, home): the first joined seat that
        /// is not away, so a phone that closed its controls never leaves the others stuck. Seat 1
        /// when nobody is here.
        /// </summary>
        public int Host
        {
            get
            {
                foreach (PartySeat seat in seats)
                    if (seat.Joined && !seat.Away) return seat.Slot;
                return 1;
            }
        }

        /// <summary>Joined seats, away or not. Seats stay packed from 1, so these are slots 1 to Seated.</summary>
        public int Seated
        {
            get
            {
                int count = 0;
                foreach (PartySeat seat in seats)
                    if (seat.Joined) count++;
                return count;
            }
        }

        public bool AllReady
        {
            get
            {
                if (Count < MinPlayers) return false;
                foreach (PartySeat seat in seats)
                    if (seat.Joined && !seat.Away && !seat.Ready) return false;
                return true;
            }
        }

        /// <summary>The seat for a slot, joined or not; null when the slot is not 1-4.</summary>
        public PartySeat Seat(int slot) => slot >= 1 && slot <= MaxSeats ? seats[slot - 1] : null;

        /// <summary>Takes a seat. On a taken seat this only renames it.</summary>
        public void Join(int slot, string name)
        {
            PartySeat seat = Seat(slot);
            if (seat == null) return;
            if (seat.Joined)
            {
                Rename(slot, name);
                return;
            }
            seat.Joined = true;
            seat.Name = NameOr(name, slot);
            seat.KartIndex = FirstPick(seat.Profile);
            Notify();
        }

        public void Rename(int slot, string name)
        {
            PartySeat seat = Joined(slot);
            if (seat == null) return;
            name = NameOr(name, slot);
            if (seat.Name == name) return;
            seat.Name = name;
            Notify();
        }

        /// <summary>
        /// Frees a seat and moves the seats above it down one, as Pocket Console does. This holds
        /// for a seat the lobby never saw joined too: the platform renumbers anyway, and the seat
        /// saves with it, so the lobby must not drift from them.
        /// </summary>
        public void Leave(int slot)
        {
            if (Seat(slot) == null) return;
            bool moved = false;
            for (int i = slot - 1; i < MaxSeats; i++) moved |= seats[i].Joined;
            if (!moved) return; // nothing at or above the slot: nothing changes
            for (int i = slot - 1; i < MaxSeats - 1; i++)
            {
                seats[i] = seats[i + 1];
                seats[i].Slot = i + 1;
            }
            seats[MaxSeats - 1] = new PartySeat(MaxSeats);

            // A race or its results run to their own end.
            if (Phase == PartyPhase.Garage && Count < MinPlayers) Phase = PartyPhase.Lobby;
            Notify();
        }

        /// <summary>
        /// Marks a joined seat away or back. Away drops its READY, and a garage left with fewer than
        /// two players goes back to the lobby. A race or its results run to their own end.
        /// </summary>
        public void SetAway(int slot, bool away)
        {
            PartySeat seat = Joined(slot);
            if (seat == null || seat.Away == away) return;
            seat.Away = away;
            if (away) seat.Ready = false;
            if (Phase == PartyPhase.Garage && Count < MinPlayers)
            {
                ClearReady();
                Phase = PartyPhase.Lobby;
            }
            Notify();
        }

        /// <summary>
        /// The player's save, which arrives after they join. In the lobby and the garage a seat
        /// that has not browsed moves to its equipped kart, and a READY on another kart is cleared
        /// (the player never confirmed the new one). During a race and its results the pick stays:
        /// the karts on the track were fixed when it began; <see cref="OpenGarage"/> re-picks then.
        /// </summary>
        public void SetProfile(int slot, PlayerProfile profile)
        {
            PartySeat seat = Joined(slot);
            if (seat == null) return;
            seat.Profile = profile;
            if ((Phase == PartyPhase.Lobby || Phase == PartyPhase.Garage) && !seat.Browsed) Repick(seat);
            if (!PartyKarts.CanRace(profile, seat.BodyId)) seat.Ready = false;
            Notify();
        }

        /// <summary>
        /// From the lobby or the results. Picks are kept (a seat that never browsed takes its
        /// equipped kart, which a save that arrived mid-race may have changed); everyone readies again.
        /// </summary>
        public bool OpenGarage()
        {
            if (Phase != PartyPhase.Lobby && Phase != PartyPhase.Results) return false;
            if (Count < MinPlayers) return false;
            ClearReady();
            foreach (PartySeat seat in seats)
                if (seat.Joined && !seat.Away && !seat.Browsed) Repick(seat);
            Phase = PartyPhase.Garage;
            Notify();
            return true;
        }

        /// <summary>Steps through the karts, wrapping at both ends.</summary>
        public void Browse(int slot, int direction)
        {
            PartySeat seat = Choosing(slot);
            int count = PartyKarts.Order.Length;
            if (seat == null || direction % count == 0) return;
            seat.KartIndex = (seat.KartIndex + direction % count + count) % count;
            seat.Browsed = true;
            seat.Ready = false;
            Notify();
        }

        /// <summary>False when the seat cannot ready up, for example on a locked kart.</summary>
        public bool TryReady(int slot)
        {
            PartySeat seat = Choosing(slot);
            if (seat == null || !PartyKarts.CanRace(seat.Profile, seat.BodyId)) return false;
            SetReady(seat, true);
            return true;
        }

        public void Unready(int slot)
        {
            PartySeat seat = Choosing(slot);
            if (seat != null) SetReady(seat, false);
        }

        public void BeginRace()
        {
            if (Phase != PartyPhase.Garage || !AllReady) return;
            Phase = PartyPhase.Racing;
            Notify();
        }

        public void ShowResults()
        {
            if (Phase != PartyPhase.Racing) return;
            Phase = PartyPhase.Results;
            Notify();
        }

        public void BackToLobby()
        {
            bool cleared = ClearReady();
            if (Phase == PartyPhase.Lobby && !cleared) return;
            Phase = PartyPhase.Lobby;
            Notify();
        }

        /// <summary>Moves a seat to its first pick; a READY on the old kart does not carry over.</summary>
        private static void Repick(PartySeat seat)
        {
            int pick = FirstPick(seat.Profile);
            if (pick == seat.KartIndex) return;
            seat.KartIndex = pick;
            seat.Ready = false;
        }

        private PartySeat Joined(int slot)
        {
            PartySeat seat = Seat(slot);
            return seat != null && seat.Joined ? seat : null;
        }

        /// <summary>A joined seat while the garage is open, else null.</summary>
        private PartySeat Choosing(int slot)
        {
            PartySeat seat = Phase == PartyPhase.Garage ? Joined(slot) : null;
            return seat != null && !seat.Away ? seat : null;
        }

        private void SetReady(PartySeat seat, bool ready)
        {
            if (seat.Ready == ready) return;
            seat.Ready = ready;
            Notify();
        }

        private bool ClearReady()
        {
            bool cleared = false;
            foreach (PartySeat seat in seats)
            {
                cleared |= seat.Ready;
                seat.Ready = false;
            }
            return cleared;
        }

        private void Notify() => Changed?.Invoke();

        private static string NameOr(string name, int slot) =>
            string.IsNullOrWhiteSpace(name) ? "P" + slot : name;

        /// <summary>The equipped kart when it can race, else the first one (body_tub).</summary>
        private static int FirstPick(PlayerProfile profile)
        {
            if (profile == null) return 0;
            int index = Array.IndexOf(PartyKarts.Order, profile.EquippedKartId);
            return index >= 0 && PartyKarts.CanRace(profile, profile.EquippedKartId) ? index : 0;
        }
    }
}
