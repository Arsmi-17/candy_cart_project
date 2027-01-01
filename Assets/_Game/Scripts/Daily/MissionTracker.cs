using System;
using UnityEngine;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.Systems;

namespace CandyKart.Daily
{
    /// <summary>
    /// Counts daily mission progress from <see cref="GameEvents"/> alone, and is the one place the Daily
    /// screen claims, rerolls and opens chests through. Saves at the end of a run and after every claim.
    /// </summary>
    public sealed class MissionTracker : MonoBehaviour
    {
        [SerializeField] private GameManager game;
        [SerializeField] private MissionSet missions;

        private readonly MissionProgress _progress = new MissionProgress();
        private int _rerollSlot = -1;
        private Action<bool> _rerollDone;

        public MissionSet Missions => missions;
        public static int Today => GameClock.Today;

        /// <summary>The Daily Challenge mode is unlocked at the player's level.</summary>
        public bool DailyUnlocked
        {
            get
            {
                ModeDef daily = game != null && game.Modes != null ? game.Modes.Find("daily") : null;
                return daily != null && daily.IsUnlocked(game.PlayerLevel);
            }
        }

        /// <summary>True when the DAILY button should carry its red dot.</summary>
        public bool ShowBadge
        {
            get
            {
                EnsureToday();
                return DailyBadge.Show(SaveSystem.Profile, missions, Today, DailyUnlocked);
            }
        }

        public void EnsureToday() => MissionBook.Ensure(SaveSystem.Profile, missions, Today);

        private void OnEnable()
        {
            GameEvents.StateChanged += OnStateChanged;
            GameEvents.GatePassed += OnGatePassed;
            GameEvents.GateGraded += OnGateGraded;
            GameEvents.ZoneEntered += OnZoneEntered;
            GameEvents.GumdropCollected += OnGumdrop;
            GameEvents.PowerUpCollected += OnPowerUp;
            GameEvents.RunEnded += OnRunEnded;
            ArsmiPlatform.AdFinished += OnAdFinished;
        }

        private void OnDisable()
        {
            GameEvents.StateChanged -= OnStateChanged;
            GameEvents.GatePassed -= OnGatePassed;
            GameEvents.GateGraded -= OnGateGraded;
            GameEvents.ZoneEntered -= OnZoneEntered;
            GameEvents.GumdropCollected -= OnGumdrop;
            GameEvents.PowerUpCollected -= OnPowerUp;
            GameEvents.RunEnded -= OnRunEnded;
            ArsmiPlatform.AdFinished -= OnAdFinished;
        }

        // --- counting ---------------------------------------------------------------

        private bool Count(Func<PlayerProfile, bool> step)
        {
            if (missions == null) return false;
            EnsureToday();
            bool changed = step(SaveSystem.Profile);
            if (changed) GameEvents.RaiseDailyChanged();
            return changed;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            // A new run: Playing straight from the menu or a game over (revives and bumps come from elsewhere).
            if (to != GameState.Playing || !(from.IsMenuish() || from == GameState.GameOver)) return;
            string mode = game != null && game.CurrentMode != null ? game.CurrentMode.id : "classic";
            Count(p => { _progress.BeginRun(p, missions, mode); return false; });
        }

        private void OnGatePassed(GatePass pass)
        {
            if (pass.Shielded) return;
            Count(p => _progress.Gate(p, missions, pass.Colour != null ? pass.Colour.Id : "", pass.Lied, pass.Avoid,
                pass.Grade == GateGrade.Perfect));
        }

        private void OnGateGraded(GateScore score) => Count(p => _progress.Combo(p, missions, score.Combo));

        private void OnZoneEntered(int index, ZoneDef zone)
        {
            if (index > 0) Count(p => _progress.Zone(p, missions, index));
        }

        private void OnGumdrop(int coins) => Count(p => _progress.Gumdrop(p, missions));

        private void OnPowerUp(PowerUpSet.PowerUpDef def) => Count(p => _progress.PowerUp(p, missions));

        private void OnRunEnded(RunResult result)
        {
            // Zen counts gates, not points.
            Count(p => _progress.EndRun(p, missions, result.ModeId, result.Points, result.Gates));
            SaveSystem.Save();
        }

        // --- the Daily screen's actions -----------------------------------------------

        public (int coins, int xp) Claim(int slot)
        {
            EnsureToday();
            (int coins, int xp) reward = MissionBook.Claim(SaveSystem.Profile, missions, slot);
            if (reward.coins > 0) Commit("mission_claim", slot);
            return reward;
        }

        public int ClaimChest()
        {
            EnsureToday();
            int coins = MissionBook.ClaimChest(SaveSystem.Profile);
            if (coins > 0) Commit("mission_chest", -1);
            return coins;
        }

        public bool CanReroll(int slot) => missions != null && MissionBook.CanReroll(SaveSystem.Profile, Today, slot);

        /// <summary>True when the reroll needs a rewarded ad (on Arsmi); free elsewhere.</summary>
        public static bool RerollNeedsAd => ArsmiPlatform.IsOnPlatform;

        /// <summary>
        /// Rerolls a slot: on Arsmi only after a rewarded ad this asked for is watched to the end; free
        /// elsewhere. <paramref name="done"/> hears whether the mission changed.
        /// </summary>
        public void RequestReroll(int slot, Action<bool> done)
        {
            if (!CanReroll(slot) || _rerollSlot >= 0) { done?.Invoke(false); return; }
            if (!RerollNeedsAd) { done?.Invoke(ApplyReroll(slot)); return; }
            if (!ArsmiPlatform.TryShowRewardedAd("mission_reroll")) { done?.Invoke(false); return; }
            _rerollSlot = slot;
            _rerollDone = done;
        }

        private void OnAdFinished(bool rewarded)
        {
            if (_rerollSlot < 0) return;   // an ad someone else asked for
            int slot = _rerollSlot;
            Action<bool> done = _rerollDone;
            _rerollSlot = -1;
            _rerollDone = null;
            done?.Invoke(rewarded && ApplyReroll(slot));
        }

        private bool ApplyReroll(int slot)
        {
            EnsureToday();
            bool ok = MissionBook.Reroll(SaveSystem.Profile, missions, Today, slot);
            if (ok) Commit("mission_reroll", slot);
            return ok;
        }

        private static void Commit(string what, int slot)
        {
            SaveSystem.Save();
            GameEvents.RaiseDailyChanged();
            Analytics.Track(what, $"{{\"slot\":{slot}}}");
        }
    }
}
