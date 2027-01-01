using CandyKart.Daily;
using CandyKart.UI;
using CandyKart.UI.Kit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CandyKart.EditorTools
{
    /// <summary>The DAILY screen (M3 part 2): calendar strip, missions and the Daily Challenge card in a scroll.</summary>
    public static partial class UIKitBuilder
    {
        /// <summary>A box pinned to the top of its parent between two horizontal anchors.</summary>
        private static Pl Box(float axMin, float axMax, float l, float r, float top, float h) => new Pl
        {
            aMin = new Vector2(axMin, 1), aMax = new Vector2(axMax, 1), pivot = new Vector2(0.5f, 0.5f),
            oMin = new Vector2(l, -(top + h)), oMax = new Vector2(-r, -top), rot = 0f, on = true, scale = 1f,
        };

        private static Pl Pivot(Pl p, float px, float py) { p.pivot = new Vector2(px, py); return p; }

        private static DailyScreen BuildDaily(Transform safe)
        {
            RectTransform root = NewScreen(safe, "Screen Daily", out DailyScreen screen);
            Use("Panel_Paper", root, "Paper");

            RectTransform back = Use("Button_IconRound", root, "Back");
            Face(back, T.Bubblegum);
            SetIcon(back, "icon_chevron_left", null, 24);
            Place(back, TL(18, 24, S.iconRoundSize.x, S.iconRoundSize.x), TL(40, 26, S.iconRoundSize.y, S.iconRoundSize.y));

            RectTransform title = Use("Panel_Ribbon", root, "Title");
            Text(title, "Content/Label", "DAILY");
            Face(title, T.Lemon);
            Place(title, At(0.5f, 1, 0, -48, 170, 50, S.tiltRibbon), At(0.5f, 1, 0, -52, 210, 54, S.tiltRibbon));

            RectTransform coins = Use("Chip_Coin", root, "Coins");
            Place(coins, At(1, 1, -18, -50, 100, S.hudChipHeight.x, S.tiltCoin, px: 1f),
                At(1, 1, -40, -56, 110, S.hudChipHeight.y, S.tiltCoin, px: 1f));
            Responsive(Part<TMP_Text>(coins, "Content/Row/Label"), S.hudChipFont);

            // The scroll: portrait stacks three cards; landscape puts the calendar on top and the
            // missions and challenge side by side, which fits without scrolling.
            RectTransform scrollRt = UI("Daily Scroll", root);
            Place(scrollRt, Band(0, 1, 0, 0, 0, 92), Band(0, 1, 24, 6, 24, 96));
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            RectTransform viewport = Stretch(UI("Viewport", scrollRt));
            Img(viewport, Spr("UI/ui_solid"), new Color(1, 1, 1, 0), raycast: true);
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = UI("Content", viewport);
            Place(content, Pivot(Band(1, 1, 0, -930, 0, 0), 0.5f, 1f), Pivot(Band(1, 1, 0, -620, 0, 0), 0.5f, 1f));
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            // --- calendar ---
            RectTransform cal = Use("Panel_Card", content, "Calendar");
            Place(cal, Band(1, 1, 14, -(10 + 220), 14, 10, -0.6f), Band(1, 1, 10, -(10 + 194), 10, 10, -0.3f));
            CardHeader(cal, "LOGIN CALENDAR");

            RectTransform strip = UI("Days", cal);
            Place(strip, Band(1, 1, 10, -(44 + 86), 10, 44), Band(1, 1, 16, -(44 + 92), 16, 44));
            var hl = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 5;
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            var dayViews = new Object[LoginCalendar.Days];
            for (int i = 0; i < LoginCalendar.Days; i++) dayViews[i] = DaySticker(strip, i + 1);

            TextMeshProUGUI streak = Label("Streak", cal, "ONE CLAIM A DAY", 12f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            Place(streak.rectTransform, Band(1, 1, 14, -(134 + 22), 14, 134), At(0, 0, 24, 28, 640, 24, px: 0f));
            streak.alignment = TextAlignmentOptions.Center;
            Responsive(streak, new Vector2(12, 16));

            RectTransform claim = Use("Button_Primary", cal, "Claim");
            Text(claim, "Content/Row/Label", "CLAIM DAY 1");
            SetIcon(claim, "icon_coin", White, 22);
            Responsive(Part<TMP_Text>(claim, "Content/Row/Label"), new Vector2(19, 22));
            Place(claim, At(0.5f, 0, 0, 34, 250, 50), At(1, 0, -160, 30, 270, 50));
            streak.alignment = TextAlignmentOptions.Center;

            // --- missions ---
            RectTransform mis = Use("Panel_Card", content, "Missions");
            Place(mis, Band(1, 1, 14, -(250 + 400), 14, 250, 0.4f), Box(0, 0.58f, 10, 8, 222, 384));
            CardHeader(mis, "TODAY'S MISSIONS");
            var rowViews = new Object[MissionBook.Slots];
            for (int i = 0; i < MissionBook.Slots; i++) rowViews[i] = MissionRow(mis, i, 44 + i * 96);

            RectTransform chest = Use("Button_Secondary", mis, "Mission Chest");
            Text(chest, "Content/Row/Label", "ALL 3 DONE: +150");
            SetIcon(chest, "icon_star", Ink, 20);
            Responsive(Part<TMP_Text>(chest, "Content/Row/Label"), new Vector2(17, 20));
            Same(chest, At(0.5f, 0, 0, 30, 280, 46));

            // --- challenge ---
            RectTransform ch = Use("Panel_Card", content, "Challenge");
            Place(ch, Band(1, 1, 14, -(670 + 250), 14, 670, -0.4f), Box(0.58f, 1, 8, 10, 222, 384));
            CardHeader(ch, "DAILY CHALLENGE");

            TextMeshProUGUI twist = Label("Twist", ch, "ICON PARTY", 28f, T.CandyPink);
            Place(twist.rectTransform, Band(1, 1, 14, -84, 14, 44), Band(1, 1, 14, -110, 14, 56));
            Responsive(twist, new Vector2(28, 36));
            TextMeshProUGUI status = Label("Status", ch, "NOT PLAYED", 18f, Ink);
            Place(status.rectTransform, Band(1, 1, 14, -112, 14, 88), Band(1, 1, 14, -150, 14, 118));
            Responsive(status, new Vector2(18, 24));
            TextMeshProUGUI tiers = Label("Tiers", ch, "BRONZE 500   SILVER 1,500   GOLD 3,000", 12f,
                new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            tiers.enableAutoSizing = true;
            tiers.fontSizeMin = 9f;
            tiers.fontSizeMax = 13f;
            Place(tiers.rectTransform, Band(1, 1, 14, -136, 14, 116), Band(1, 1, 14, -184, 14, 160));

            RectTransform play = Use("Button_Primary", ch, "Daily Play");
            Text(play, "Content/Row/Label", "PLAY");
            SetIcon(play, "icon_play", White, 22);
            Face(play, T.CandyPink);
            Same(play, At(0.5f, 0, 0, 72, 220, 54));

            TextMeshProUGUI reset = Label("Reset", ch, "NEW DAY IN 00:00:00", 13f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
            Same(reset.rectTransform, At(0.5f, 0, 0, 22, 300, 22));
            Responsive(reset, new Vector2(13, 16));

            // --- chest reveal: over everything, tap to close ---
            RectTransform reveal = Stretch(UI("Chest Reveal", root));
            Image dim = Img(reveal, Spr("UI/ui_solid"), new Color(Ink.r, Ink.g, Ink.b, 0.6f), raycast: true);
            var revealButton = reveal.gameObject.AddComponent<Button>();
            revealButton.targetGraphic = dim;
            revealButton.transition = Selectable.Transition.None;
            RectTransform revealCard = Use("Panel_Card", reveal, "Card");
            Place(revealCard, At(0.5f, 0.5f, 0, 0, 320, 330, -1.5f), At(0.5f, 0.5f, 0, 0, 380, 340, -1.5f));
            TextMeshProUGUI revealTitle = Label("Title", revealCard, "MYSTERY CHEST!", 26f, T.CandyPink);
            Same(revealTitle.rectTransform, Band(1, 1, 12, -70, 12, 24));
            RectTransform swatchRt = UI("Swatch", revealCard);
            Same(swatchRt, At(0.5f, 0.5f, 0, 14, 110, 110));
            Image swatch = Shape("Face", swatchRt, T.Lemon, -1, 0f);
            Image swatchRing = Shape("Ring", swatchRt, Ink, -1, 5f, RingSprite);
            Stretch(swatchRing.rectTransform, -5, -5, -5, -5);
            TextMeshProUGUI revealName = Label("Name", revealCard, "SUGAR STAR", 22f, Ink);
            revealName.textWrappingMode = TextWrappingModes.Normal;
            Same(revealName.rectTransform, Band(0, 0, 12, 40, 12, -(40 + 60)));
            TextMeshProUGUI tap = Label("Tap", revealCard, "TAP TO CLOSE", 11f, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
            Same(tap.rectTransform, At(0.5f, 0, 0, 22, 200, 16));
            reveal.gameObject.SetActive(false);

            MissionTracker tracker = Object.FindFirstObjectByType<MissionTracker>(FindObjectsInactive.Include);
            if (tracker == null) throw new System.Exception("[uikit] no MissionTracker in Game.unity: run DailyBuilder first");

            Set(screen, "coinsLabel", Part<TMP_Text>(coins, "Content/Row/Label"));
            Set(screen, "backButton", back.GetComponent<Button>());
            Set(screen, "days", dayViews);
            Set(screen, "claimButton", claim.GetComponent<Button>());
            Set(screen, "claimFace", Part<Image>(claim, "Content/Face"));
            Set(screen, "claimLabel", Part<TMP_Text>(claim, "Content/Row/Label"));
            Set(screen, "streakLabel", streak);
            Set(screen, "chestReveal", reveal.gameObject);
            Set(screen, "revealButton", revealButton);
            Set(screen, "revealSwatch", swatch);
            Set(screen, "revealTitle", revealTitle);
            Set(screen, "revealName", revealName);
            Set(screen, "rows", rowViews);
            Set(screen, "chestButton", chest.GetComponent<Button>());
            Set(screen, "chestFace", Part<Image>(chest, "Content/Face"));
            Set(screen, "chestLabel", Part<TMP_Text>(chest, "Content/Row/Label"));
            Set(screen, "challengeTitle", twist);
            Set(screen, "challengeStatus", status);
            Set(screen, "challengeTiers", tiers);
            Set(screen, "playButton", play.GetComponent<Button>());
            Set(screen, "playLabel", Part<TMP_Text>(play, "Content/Row/Label"));
            Set(screen, "resetLabel", reset);
            Set(screen, "tracker", tracker);
            Set(screen, "theme", T);
            Set(screen, "coinIcon", Spr("Icons/icon_coin"));
            Set(screen, "taffyIcon", Spr("Icons/icon_boost"));
            Set(screen, "chestIcon", Spr("Icons/icon_star"));
            return screen;
        }

        private static void CardHeader(RectTransform card, string text)
        {
            TextMeshProUGUI head = Label("Header", card, text, 16f, new Color(Ink.r, Ink.g, Ink.b, 0.75f), null, 1.5f);
            head.alignment = TextAlignmentOptions.Left;
            Same(head.rectTransform, Band(1, 1, 18, -38, 18, 12));
            Responsive(head, new Vector2(16, 20));
        }

        private static CalendarDayView DaySticker(Transform strip, int day)
        {
            RectTransform rt = UI("Day " + day, strip);
            rt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            Image ring = Shape("Today", rt, Ink, S.radiusSm, 4f, RingSprite);
            Stretch(ring.rectTransform, -4, -4, -4, -4);
            Image face = Shape("Face", rt, T.Card, S.radiusSm, 0f);
            Image outline = Shape("Outline", rt, new Color(Ink.r, Ink.g, Ink.b, 0.25f), S.radiusSm, 2f, RingSprite);
            Stretch(outline.rectTransform);

            TextMeshProUGUI dayLabel = Label("Day", rt, "DAY " + day, 10f, Ink);
            Place(dayLabel.rectTransform, Band(1, 1, 1, -20, 1, 4), Band(1, 1, 2, -24, 2, 6));
            Responsive(dayLabel, new Vector2(10, 15));
            Image icon = Img(UI("Icon", rt), Spr("Icons/icon_coin"), White);
            icon.preserveAspect = true;
            Place(icon.rectTransform, At(0.5f, 0.5f, 0, 2, 24, 24), At(0.5f, 0.5f, 0, 2, 30, 30));
            TextMeshProUGUI reward = Label("Reward", rt, "50", 10f, Ink);
            Responsive(reward, new Vector2(10, 16));
            Place(reward.rectTransform, Band(0, 0, 1, 4, 1, -22), Band(0, 0, 2, 6, 2, -28));

            var view = rt.gameObject.AddComponent<CalendarDayView>();
            Set(view, "face", face);
            Set(view, "dayLabel", dayLabel);
            Set(view, "rewardLabel", reward);
            Set(view, "icon", icon);
            Set(view, "checkIcon", Spr("Icons/icon_check"));
            Set(view, "ink", Ink);
            Set(view, "todayRing", ring.gameObject);
            Set(view, "group", group);
            return view;
        }

        private static MissionRowView MissionRow(RectTransform card, int slot, float top)
        {
            RectTransform rt = UI("Mission " + slot, card);
            Same(rt, Band(1, 1, 12, -(top + 88), 12, top));
            Shape("Face", rt, new Color(1, 1, 1, 0.55f), S.radiusSm, 0f);

            TextMeshProUGUI text = Label("Text", rt, "Play 2 runs", 16f, Ink);
            text.alignment = TextAlignmentOptions.Left;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 11f;
            text.fontSizeMax = 16f;
            Place(text.rectTransform, Band(1, 1, 12, -46, 140, 6), Band(1, 1, 16, -48, 170, 8));

            RectTransform bar = Use("Control_ProgressBar", rt, "Bar");
            Place(bar, Band(0, 0, 12, 10, 204, -(10 + 20)), Band(0, 0, 16, 10, 246, -(10 + 22)));
            TextMeshProUGUI count = Label("Count", rt, "0 / 2", 13f, new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            count.alignment = TextAlignmentOptions.Right;
            Place(count.rectTransform, At(1, 0, -140, 20, 60, 18, px: 1f), At(1, 0, -170, 21, 70, 20, px: 1f));
            Responsive(count, new Vector2(13, 16));

            RectTransform action = Use("Button_Secondary", rt, "Claim Mission " + slot);
            Text(action, "Content/Row/Label", "+50");
            Image actionIcon = SetIcon(action, "icon_coin", null, 18);
            Responsive(Part<TMP_Text>(action, "Content/Row/Label"), new Vector2(15, 18));
            Place(action, At(1, 0.5f, -50, 0, 88, 44), At(1, 0.5f, -66, 0, 116, 48));

            RectTransform reroll = Use("Button_IconRound", rt, "Reroll Mission " + slot);
            Face(reroll, T.Aqua);
            SetIcon(reroll, "icon_retry", null, 16);
            Place(reroll, At(1, 0.5f, -116, 0, 36, 36), At(1, 0.5f, -150, 0, 40, 40));
            TextMeshProUGUI adLabel = Label("Ad", reroll, "AD", 9f, Ink);
            Same(adLabel.rectTransform, At(0.5f, 0, 0, -6, 30, 12));

            var view = rt.gameObject.AddComponent<MissionRowView>();
            Set(view, "textLabel", text);
            Set(view, "countLabel", count);
            Set(view, "bar", bar.GetComponent<ProgressBarView>());
            Set(view, "actionButton", action.GetComponent<Button>());
            Set(view, "actionFace", Part<Image>(action, "Content/Face"));
            Set(view, "actionLabel", Part<TMP_Text>(action, "Content/Row/Label"));
            Set(view, "actionIcon", actionIcon);
            Set(view, "rerollButton", reroll.GetComponent<Button>());
            Set(view, "rerollLabel", adLabel);
            Set(view, "theme", T);
            Set(view, "coinIcon", Spr("Icons/icon_coin"));
            Set(view, "checkIcon", Spr("Icons/icon_check"));
            return view;
        }
    }
}
