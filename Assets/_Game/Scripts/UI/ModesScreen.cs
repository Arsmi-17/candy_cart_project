using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Data;
using CandyKart.Modes;
using CandyKart.Systems;

namespace CandyKart.UI
{
    /// <summary>
    /// The MODES screen: a card per mode (Docs/superpowers/specs/2026-12-28-m3-modes-daily-design.md).
    /// Tapping an unlocked card makes it the mode PLAY starts and starts a run of it straight away.
    /// Opening the screen marks every unlocked mode as seen, which clears the menu's NEW badge.
    /// </summary>
    public sealed class ModesScreen : UIScreen
    {
        [Header("Header")]
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private Button backButton;

        [Header("Cards, in ModeSet order")]
        [SerializeField] private ModeCardView[] cards = new ModeCardView[0];

        protected override void Awake()
        {
            base.Awake();
            if (backButton != null) backButton.onClick.AddListener(OnBack);
            foreach (ModeCardView card in cards)
                if (card != null) card.Clicked += OnCardClicked;
        }

        protected override void OnShown()
        {
            if (coinsLabel != null) coinsLabel.text = SaveSystem.Profile.Coins.ToString();
            Paint(markSeen: true);
        }

        /// <summary>Whether an unlocked mode (other than Classic) has not been seen yet: the menu's NEW badge.</summary>
        public static bool HasNewMode(GameManager game)
        {
            if (game == null || game.Modes == null) return false;
            PlayerProfile profile = SaveSystem.Profile;
            foreach (ModeDef mode in game.Modes.modes)
            {
                if (mode == null || mode == game.Modes.Classic) continue;
                if (mode.IsUnlocked(game.PlayerLevel) && !profile.SeenModeIds.Contains(mode.id)) return true;
            }
            return false;
        }

        private void Paint(bool markSeen)
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.Modes == null) return;
            PlayerProfile profile = SaveSystem.Profile;
            ModeDef[] modes = game.Modes.modes;
            ModeDef selected = game.SelectedMode;
            int level = game.PlayerLevel;
            bool seenChanged = false;

            for (int i = 0; i < cards.Length; i++)
            {
                ModeCardView card = cards[i];
                if (card == null) continue;
                ModeDef mode = modes != null && i < modes.Length ? modes[i] : null;
                card.gameObject.SetActive(mode != null);
                if (mode == null) continue;

                bool unlocked = mode.IsUnlocked(level);
                bool isNew = mode != game.Modes.Classic && !profile.SeenModeIds.Contains(mode.id);
                card.Show(mode, unlocked, mode == selected, isNew, Status(mode, profile));

                if (markSeen && unlocked && !profile.SeenModeIds.Contains(mode.id))
                {
                    profile.SeenModeIds.Add(mode.id);
                    seenChanged = true;
                }
            }
            if (seenChanged) SaveSystem.Save();
        }

        /// <summary>The pill line for an unlocked card: its best, or the Daily's twist / today's ranked result.</summary>
        private static string Status(ModeDef mode, PlayerProfile profile)
        {
            switch (mode.kind)
            {
                case ModeKind.Daily:
                    if (profile.ChallengeDayNumber == GameClock.Today)
                    {
                        var tier = (DailyTier)profile.ChallengeTier;
                        string head = tier == DailyTier.None ? "PLAYED" : tier.ToString().ToUpperInvariant();
                        return $"{head} {profile.ChallengeRankedPoints}";
                    }
                    return TwistOverrides.For(DailyChallenge.ModifierFor(DailyChallenge.Seed(GameClock.UtcNow()))).title;
                case ModeKind.TimeAttack:
                    return profile.BestTimeAttack > 0 ? $"BEST {profile.BestTimeAttack}" : null;
                case ModeKind.Classic:
                    return profile.BestPoints > 0 ? $"BEST {profile.BestPoints}" : null;
                default:
                    return null;
            }
        }

        private void OnCardClicked(ModeCardView card)
        {
            GameManager game = GameManager.Instance;
            if (game == null || card.Mode == null) return;
            if (!card.Unlocked)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
                return;
            }
            game.SelectMode(card.Mode);
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
            game.StartRun(card.Mode);
        }

        private void OnBack()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayUiBack();
            if (UIRoot.Instance != null) UIRoot.Instance.CloseSubScreen();
        }
    }
}
