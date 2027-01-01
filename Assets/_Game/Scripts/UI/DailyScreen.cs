using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Daily;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// The DAILY screen (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md): the 7-day login
    /// calendar with its Day-7 mystery chest, today's three missions, and the Daily Challenge card.
    /// Re-reads the UTC day whenever it paints, so it rolls over at 00:00 UTC while open.
    /// </summary>
    public sealed class DailyScreen : UIScreen
    {
        [Header("Header")]
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private Button backButton;

        [Header("Calendar")]
        [SerializeField] private CalendarDayView[] days = new CalendarDayView[0];
        [SerializeField] private Button claimButton;
        [SerializeField] private Image claimFace;
        [SerializeField] private TMP_Text claimLabel;
        [SerializeField] private TMP_Text streakLabel;

        [Header("Chest reveal")]
        [SerializeField] private GameObject chestReveal;
        [SerializeField] private Button revealButton;
        [SerializeField] private Image revealSwatch;
        [SerializeField] private TMP_Text revealTitle;
        [SerializeField] private TMP_Text revealName;

        [Header("Missions")]
        [SerializeField] private MissionRowView[] rows = new MissionRowView[0];
        [SerializeField] private Button chestButton;
        [SerializeField] private Image chestFace;
        [SerializeField] private TMP_Text chestLabel;

        [Header("Daily Challenge")]
        [SerializeField] private TMP_Text challengeTitle;
        [SerializeField] private TMP_Text challengeStatus;
        [SerializeField] private TMP_Text challengeTiers;
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text playLabel;
        [SerializeField] private TMP_Text resetLabel;

        [Header("Wiring")]
        [SerializeField] private MissionTracker tracker;
        [SerializeField] private UITheme theme;
        [SerializeField] private Sprite coinIcon;
        [SerializeField] private Sprite taffyIcon;
        [SerializeField] private Sprite chestIcon;

        private int _paintedDay = int.MinValue;
        private float _nextTick;

        protected override void Awake()
        {
            base.Awake();
            if (backButton != null) backButton.onClick.AddListener(OnBack);
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimCalendar);
            if (revealButton != null) revealButton.onClick.AddListener(() => chestReveal.SetActive(false));
            if (chestButton != null) chestButton.onClick.AddListener(OnClaimChest);
            if (playButton != null) playButton.onClick.AddListener(OnPlay);
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                rows[i].Slot = i;
                rows[i].ClaimClicked += OnClaimMission;
                rows[i].RerollClicked += OnReroll;
            }
        }

        private void OnEnable() => GameEvents.DailyChanged += OnDailyChanged;
        private void OnDisable() => GameEvents.DailyChanged -= OnDailyChanged;

        protected override void OnShown()
        {
            if (chestReveal != null) chestReveal.SetActive(false);
            Paint();
        }

        private void OnDailyChanged()
        {
            if (IsOpen) Paint();
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextTick) return;
            _nextTick = Time.unscaledTime + 1f;
            if (GameClock.Today != _paintedDay) Paint();
            else PaintCountdown();
        }

        // --- painting -------------------------------------------------------------------------

        public void Paint()
        {
            PlayerProfile p = SaveSystem.Profile;
            int today = GameClock.Today;
            _paintedDay = today;
            if (tracker != null) tracker.EnsureToday();
            if (coinsLabel != null) coinsLabel.text = p.Coins.ToString();
            PaintCalendar(p, today);
            PaintMissions(p, today);
            PaintChallenge(p, today);
            PaintCountdown();
        }

        private void PaintCalendar(PlayerProfile p, int today)
        {
            CalendarStatus s = LoginCalendar.Status(p, today);
            // Claimed up to: the day before today's (if claimable), else the last day claimed.
            int claimedUpTo = s.CanClaim ? s.Day - 1
                : p.LastClaimDayNumber < 0 ? 0
                : p.CalendarDay == 1 ? LoginCalendar.Days : p.CalendarDay - 1;

            for (int i = 0; i < days.Length; i++)
            {
                if (days[i] == null) continue;
                int day = i + 1;
                CalendarDayView.State state = day <= claimedUpTo ? CalendarDayView.State.Claimed
                    : s.CanClaim && day == s.Day ? CalendarDayView.State.Today
                    : CalendarDayView.State.Later;
                (string reward, Sprite icon) = RewardOf(p, day);
                // The Taffy arrow is white: give it colour where the sticker is light.
                Color tint = icon == taffyIcon && state == CalendarDayView.State.Later ? T(t => t.Aqua) : Color.white;
                Color colour = state == CalendarDayView.State.Claimed ? T(t => t.Mint)
                    : state == CalendarDayView.State.Today ? T(t => t.Lemon)
                    : day == LoginCalendar.Days ? T(t => t.Lilac) : T(t => t.Card);
                days[i].Show(day, reward, icon, tint, colour, state);
            }

            if (claimButton != null) claimButton.interactable = s.CanClaim;
            if (claimFace != null) claimFace.color = s.CanClaim ? T(t => t.Mint) : T(t => t.Disabled);
            if (claimLabel != null) claimLabel.text = s.CanClaim ? $"CLAIM DAY {s.Day}" : "COME BACK TOMORROW";
            if (streakLabel != null)
                streakLabel.text = s.UsesFreeze ? "MISSED A DAY? FORGIVEN ONCE A WEEK"
                    : s.Restarts ? "STREAK LOST: BACK TO DAY 1"
                    : "ONE CLAIM A DAY. DAY 7 IS A MYSTERY CHEST!";
        }

        private (string, Sprite) RewardOf(PlayerProfile p, int day)
        {
            switch (LoginCalendar.RewardKind(day))
            {
                case CalendarRewardKind.TaffyLevel: return ("TAFFY +1", taffyIcon);
                case CalendarRewardKind.Chest: return ("?", chestIcon);
                default: return (LoginCalendar.Rewards[day - 1].ToString(), coinIcon);
            }
        }

        private void PaintMissions(PlayerProfile p, int today)
        {
            MissionSet set = tracker != null ? tracker.Missions : null;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i] == null) continue;
                MissionTemplate t = MissionBook.TemplateAt(p, set, i);
                if (t == null) { rows[i].gameObject.SetActive(false); continue; }
                MissionSlot slot = p.Missions[i];
                MissionRowView.State state = slot.Claimed ? MissionRowView.State.Claimed
                    : MissionBook.IsDone(p, set, i) ? MissionRowView.State.Claimable
                    : MissionRowView.State.Working;
                rows[i].Show(t.Describe(), slot.Progress, t.target, MissionBook.Coins[i], state,
                    tracker.CanReroll(i), MissionTracker.RerollNeedsAd);
            }

            bool ready = MissionBook.ChestReady(p);
            if (chestButton != null) chestButton.interactable = ready;
            if (chestFace != null) chestFace.color = ready ? T(t => t.Lemon) : T(t => t.Disabled);
            if (chestLabel != null)
                chestLabel.text = p.MissionChestClaimed ? "CHEST OPENED" : ready ? $"OPEN CHEST +{MissionBook.ChestCoins}"
                    : $"ALL 3 DONE: +{MissionBook.ChestCoins}";
        }

        private void PaintChallenge(PlayerProfile p, int today)
        {
            GameManager game = GameManager.Instance;
            ModeDef daily = game != null && game.Modes != null ? game.Modes.Find("daily") : null;
            string twist = TwistOverrides.For(DailyChallenge.ModifierFor(DailyChallenge.Seed(GameClock.UtcNow()))).title;
            if (challengeTitle != null) challengeTitle.text = twist;

            bool played = p.ChallengeDayNumber == today;
            if (challengeStatus != null)
            {
                var tier = (DailyTier)p.ChallengeTier;
                challengeStatus.text = !played ? "NOT PLAYED"
                    : tier == DailyTier.None ? $"RANKED {p.ChallengeRankedPoints:N0}"
                    : $"RANKED {p.ChallengeRankedPoints:N0} {tier.ToString().ToUpperInvariant()}";
            }
            if (challengeTiers != null && daily != null)
                challengeTiers.text = $"BRONZE {daily.bronzePoints:N0}   SILVER {daily.silverPoints:N0}   GOLD {daily.goldPoints:N0}";

            bool unlocked = daily != null && game != null && daily.IsUnlocked(game.PlayerLevel);
            if (playButton != null) playButton.interactable = unlocked;
            if (playLabel != null)
                playLabel.text = daily == null ? "SOON" : !unlocked ? $"LEVEL {daily.unlockLevel}" : played ? "PRACTICE" : "PLAY";
        }

        private void PaintCountdown()
        {
            if (resetLabel == null) return;
            TimeSpan left = GameClock.UntilReset(GameClock.UtcNow());
            resetLabel.text = $"NEW DAY IN {(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
        }

        private Color T(Func<UITheme, Color> pick) => theme != null ? pick(theme) : Color.white;

        // --- actions ----------------------------------------------------------------------------

        private void OnClaimCalendar()
        {
            GameManager game = GameManager.Instance;
            PlayerProfile p = SaveSystem.Profile;
            CalendarClaim claim = LoginCalendar.Claim(p, GameClock.Today, game != null ? game.Catalog : null, new System.Random());
            if (!claim.Ok) return;
            SaveSystem.Save();
            SaveSystem.Flush();   // a chest item must not be lost to a closed tab
            Analytics.Track("calendar_claim", $"{{\"day\":{claim.Day},\"coins\":{claim.Coins},\"item\":\"{claim.ItemId}\"}}");
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();
            if (claim.Coins > 0) GameEvents.RaiseCoinsChanged(p.Coins, claim.Coins);
            if (claim.Day == LoginCalendar.Days) ShowReveal(claim, game);
            GameEvents.RaiseDailyChanged();
            Paint();
        }

        private void ShowReveal(CalendarClaim claim, GameManager game)
        {
            if (chestReveal == null) return;
            chestReveal.SetActive(true);
            ShopCatalog.ItemDef item = game != null && game.Catalog != null ? game.Catalog.Find(claim.ItemId) : null;
            if (claim.CollectionComplete || item == null)
            {
                if (revealTitle != null) revealTitle.text = "COLLECTION COMPLETE!";
                if (revealName != null) revealName.text = $"+{claim.Coins} COINS";
                if (revealSwatch != null) revealSwatch.color = T(t => t.Lemon);
                return;
            }
            if (revealTitle != null) revealTitle.text = "MYSTERY CHEST!";
            if (revealName != null) revealName.text = $"{item.displayName}\n<size=70%>{CategoryWord(item.category)} + {claim.Coins} COINS</size>";
            if (revealSwatch != null) revealSwatch.color = item.primary;
        }

        private static string CategoryWord(ShopCategory c) => c switch
        {
            ShopCategory.Paint => "NEW PAINT",
            ShopCategory.Driver => "NEW DRIVER",
            ShopCategory.Trail => "NEW TRAIL",
            _ => "NEW KART",
        };

        private void OnClaimMission(MissionRowView row)
        {
            if (tracker == null) return;
            (int coins, int _) = tracker.Claim(row.Slot);
            if (coins <= 0) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();
            GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, coins);
            Paint();
        }

        private void OnClaimChest()
        {
            if (tracker == null) return;
            int coins = tracker.ClaimChest();
            if (coins <= 0) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCoin();
            GameEvents.RaiseCoinsChanged(SaveSystem.Profile.Coins, coins);
            Paint();
        }

        private void OnReroll(MissionRowView row)
        {
            if (tracker == null) return;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiPress();
            tracker.RequestReroll(row.Slot, _ => Paint());
        }

        private void OnPlay()
        {
            GameManager game = GameManager.Instance;
            ModeDef daily = game != null && game.Modes != null ? game.Modes.Find("daily") : null;
            if (daily == null || !daily.IsUnlocked(game.PlayerLevel)) return;
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
            game.StartRun(daily);
        }

        private void OnBack()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
        }
    }
}
