using CandyKart.Systems;
using CandyKart.UI;
using CandyKart.UI.Kit;
using CandyKart.UI.Party;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CandyKart.EditorTools
{
    /// <summary>
    /// The Pocket Console Party big screen (design-ref/big: BigLobby, BigGarage, BigCountdown, BigRace2,
    /// BigRaceOut, BigResults), on its own "Party Canvas" above UIRoot's. Every board is 1280x720; each
    /// panel keeps a 1280x720 frame in the middle of the screen and places its pieces in the board's
    /// pixels (left/top, or centre). Nothing here is a button: the phones drive the party.
    /// </summary>
    public static partial class UIKitBuilder
    {
        private const string PartyCanvasName = "Party Canvas";

        // The boards' colours (they use #2C2641 for ink, a shade lighter than the theme's).
        private static readonly Color PInk = Hex(0x2C2641);
        private static readonly Color PSub = Hex(0x5B5470);
        private static readonly Color PCard = Hex(0xFFF8E1);
        private static readonly Color PLilac = Hex(0xA592FF);
        private static readonly Color PPink = Hex(0xFF4D8D);
        private static readonly Color PSun = Hex(0xFFD43B);
        private static readonly Color PMint = Hex(0x43D9AD);
        private static readonly Color PAqua = Hex(0x2EC5FF);
        private static readonly Color PDash = Hex(0xE0C98F);
        private static readonly Color PCodeDash = Hex(0xC9B27A);
        private static readonly Color PSilver = Hex(0xDCE3EA);
        private static readonly Color PBronze = Hex(0xFFB27A);
        private static readonly Color PLavender = Hex(0xE9E3FF);
        private static readonly Color PGreyDot = Hex(0xE3DDDB);
        private static readonly string[] SeatWords = { "RED", "ORANGE", "YELLOW", "GREEN" };

        private static Material MatSoft, MatHalo, MatHaloTitle;

        private static Color Hex(int rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        private static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>Import settings and text materials for the party screen (Tools/make_party_sprites.py).</summary>
        private static void PrepareParty()
        {
            foreach (string s in new[] { "UI/party_crown", "UI/party_dash_seat", "UI/party_dash_tall", "UI/party_dash_code" })
                FixImport(s, Vector4.zero, false, true);
            FixImport("UI/party_dots", Vector4.zero, true, true);

            Color shadow = Alpha(PInk, 0.25f);
            // White words on a coloured pill: "text-shadow: 0 2px 0 rgba(44,38,65,.25)".
            MatSoft = FontMaterial("LilitaOne SDF - Soft Shadow", m =>
            {
                Underlay(m, 0f, -0.75f);
                m.SetColor("_UnderlayColor", shadow);
            });
            // Ink words with a white halo (the garage's kart names).
            MatHalo = FontMaterial("LilitaOne SDF - White Halo", m =>
            {
                m.EnableKeyword("OUTLINE_ON");
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.6f);
                m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.35f); // the outline eats into the face; give it back
                m.SetColor(ShaderUtilities.ID_OutlineColor, Color.white);
            });
            // The winner's title: a thick white halo and a soft drop under it.
            MatHaloTitle = FontMaterial("LilitaOne SDF - White Halo Shadow", m =>
            {
                m.EnableKeyword("OUTLINE_ON");
                m.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.5f);
                m.SetFloat(ShaderUtilities.ID_FaceDilate, 0.25f);
                m.SetColor(ShaderUtilities.ID_OutlineColor, Color.white);
                Underlay(m, 0f, -1f);
                m.SetColor("_UnderlayColor", Alpha(PInk, 0.2f));
                m.SetFloat("_UnderlayDilate", 0.5f);
            });
        }

        /// <summary>Replaces the Game scene's "Party Canvas" with a fresh one and builds the screen on it.</summary>
        /// <summary>
        /// Adds the join card's QR (SDK 4.9.0) to the party lobby already in Game.unity, without
        /// rebuilding the screens (a full rebuild renumbers every object in the scene). The full
        /// rebuild makes the same object in BuildPartyLobby.
        /// </summary>
        public static void PatchPartyJoinQr()
        {
            try
            {
                EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
                PartyScreen screen = Object.FindFirstObjectByType<PartyScreen>(FindObjectsInactive.Include);
                if (screen == null) throw new System.Exception("PartyScreen not found in Game.unity");
                Transform slot = null;
                foreach (Transform t in screen.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Join Code Slot") { slot = t; break; }
                if (slot == null) throw new System.Exception("Join Code Slot not found");
                Transform old = slot.Find("QR");
                if (old != null) Object.DestroyImmediate(old.gameObject);

                RectTransform qrRect = Stretch(UI("QR", slot), 8, 8, 8, 8);
                var qr = qrRect.gameObject.AddComponent<RawImage>();
                qr.raycastTarget = false;
                qr.enabled = false;
                Set(screen, "joinQr", qr);
                Set(screen, "joinCaption", slot.Find("Caption").GetComponent<TMP_Text>());
                Set(screen, "joinCodeLabel", slot.parent.Find("Racers").GetComponent<TMP_Text>());

                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                Debug.Log("[uikit] party join QR patched");
                if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(1);
            }
        }

        private static void BuildPartyCanvas()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            foreach (GameObject old in scene.GetRootGameObjects())
                if (old.name == PartyCanvasName) Object.DestroyImmediate(old);

            var go = new GameObject(PartyCanvasName, typeof(RectTransform)) { layer = 5 };
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10; // over UIRoot's canvas (0)
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                                              AdditionalCanvasShaderChannels.Normal |
                                              AdditionalCanvasShaderChannels.Tangent;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            // The whole 1280x720 board always fits; a wider or taller screen gets more backdrop.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100;
            // No GraphicRaycaster: nothing on the big screen takes a click.

            BuildParty(go.transform);
            canvas.enabled = false; // PartyScreen turns it on when a party screen is up
        }

        private static void BuildParty(Transform canvas)
        {
            var root = (RectTransform)canvas;
            var screen = root.gameObject.AddComponent<PartyScreen>();
            Set(screen, "canvas", root.GetComponent<Canvas>());
            BuildPartyLobby(root, screen);
            BuildPartyGarage(root, screen);
            BuildPartyRace(root, screen);
            BuildPartyResults(root, screen);
        }

        // =====================================================================================
        // Helpers: board coordinates and board-styled kit pieces
        // =====================================================================================

        /// <summary>A full-screen panel with the boards' dotted cream backdrop and a 1280x720 frame.</summary>
        private static RectTransform PartyPanel(RectTransform root, string name, bool backdrop, out RectTransform frame)
        {
            RectTransform panel = Stretch(UI(name, root));
            if (backdrop)
            {
                Image bg = Img(Stretch(UI("Backdrop", panel)), Spr("UI/party_dots"), White);
                bg.type = Image.Type.Tiled;
                bg.pixelsPerUnitMultiplier = 2f; // drawn at 2x: one dot every 20 px
            }
            frame = UI("Frame", panel);
            Point(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280, 720));
            return panel;
        }

        /// <summary>CSS-style box in the parent's pixels from its top-left (left, top, width, height).</summary>
        private static RectTransform Bx(RectTransform rt, float left, float top, float w, float h, float rot = 0f)
        {
            Point(rt, new Vector2(0, 1), new Vector2(left + w / 2f, -(top + h / 2f)), new Vector2(w, h));
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            return rt;
        }

        /// <summary>A box centred at (cx, cy) in the parent's pixels from its top-left.</summary>
        private static RectTransform Cx(RectTransform rt, float cx, float cy, float w, float h, float rot = 0f) =>
            Bx(rt, cx - w / 2f, cy - h / 2f, w, h, rot);

        private static TextMeshProUGUI PText(Transform parent, string name, string text, float size, Color colour,
            Material mat = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            TextMeshProUGUI t = Label(name, parent, text, size, colour, mat);
            t.alignment = align;
            return t;
        }

        /// <summary>A kit pill (Chip_Pill) in the boards' style: full pill, white border, straight drop.</summary>
        private static RectTransform PPill(Transform parent, string name, string text, Color face, float h, float font,
            Color? ink = null, Material mat = null, float padding = 16f, float border = 4f, float tracking = 0f)
        {
            RectTransform p = Use("Chip_Pill", parent, name);
            ConfigurePill(p, face, null, White, text);
            SetRadius(p, -1f);
            Outline(p, border);
            Drop(p, 4f, 0.22f);
            TMP_Text l = Part<TMP_Text>(p, "Content/Row/Label");
            l.fontSize = font;
            l.color = ink ?? PInk;
            if (mat != null) l.fontSharedMaterial = mat;
            l.characterSpacing = tracking / font * 100f;
            Set(p.GetComponent<StickerAutoWidth>(), "padding", padding);
            p.sizeDelta = new Vector2(120, h);
            return p;
        }

        private static TMP_Text PillLabel(RectTransform pill) => Part<TMP_Text>(pill, "Content/Row/Label");

        /// <summary>A pill's icon: a kit sprite at a size, tinted.</summary>
        private static Image PillIcon(RectTransform pill, string sprite, Color tint, float size)
        {
            Image ic = Part<Image>(pill, "Content/Row/Icon");
            ic.sprite = Spr(sprite);
            ic.color = tint;
            ic.gameObject.SetActive(true);
            IconSize(ic.rectTransform, size);
            return ic;
        }

        /// <summary>
        /// CSS "padding: 0 right 0 left" on a pill whose width follows its content: the auto width
        /// pads both sides by the mean, the row shifts the content by the difference.
        /// </summary>
        private static void Asym(RectTransform pill, float left, float right, float border = 4f)
        {
            Set(pill.GetComponent<StickerAutoWidth>(), "padding", border + (left + right) / 2f);
            var row = pill.Find("Content/Row").GetComponent<HorizontalLayoutGroup>();
            int diff = Mathf.RoundToInt(right - left);
            row.padding = diff >= 0 ? new RectOffset(0, diff, 0, 0) : new RectOffset(-diff, 0, 0, 0);
        }

        private static void RowSpacing(RectTransform pill, float spacing)
        {
            pill.Find("Content/Row").GetComponent<HorizontalLayoutGroup>().spacing = spacing;
            Set(pill.GetComponent<StickerAutoWidth>(), "spacing", spacing);
        }

        /// <summary>The sticker's white border width (Face inset, and its radius inset to match).</summary>
        private static void Outline(RectTransform sticker, float w)
        {
            Image face = Part<Image>(sticker, "Content/Face");
            Stretch(face.rectTransform, w, w, w, w);
            Set(face.GetComponent<StickerShape>(), "radiusOffset", -w);
        }

        /// <summary>"box-shadow: 0 y 0 rgba(44,38,65,a)": the sticker's shadow straight down.</summary>
        private static void Drop(RectTransform sticker, float y, float a)
        {
            Transform t = sticker.Find("Shadow");
            if (t == null) return;
            var sh = t.GetComponent<Image>();
            sh.rectTransform.anchoredPosition = new Vector2(0, -y);
            sh.color = Alpha(PInk, a);
        }

        /// <summary>A kit card (Panel_Card) in the boards' style.</summary>
        private static RectTransform PCardPanel(Transform parent, string name, Color face, float radius, float border,
            float dropY, float dropA)
        {
            RectTransform card = Use("Panel_Card", parent, name);
            SetRadius(card, radius);
            Outline(card, border);
            Drop(card, dropY, dropA);
            Face(card, face);
            return card;
        }

        private static Image Disc(Transform parent, string name, Color colour)
        {
            Image i = Img(UI(name, parent), Spr("UI/ui_circle"), colour);
            return i;
        }

        /// <summary>
        /// The boards' hero block: a soft seat-coloured disc, a ground shadow and the kart. imageW is the
        /// board's kart picture width (its art trimmed); the hero artboard (576x528) is that wide over
        /// the trimmed art's 469, nudged left to centre the body.
        /// </summary>
        private static KartHeroView HeroBlock(RectTransform parent, float cx, float cy, float disc, float imageW,
            float groundW, float groundCy, Color seat, out Image discImage)
        {
            discImage = Disc(parent, "Disc", Alpha(seat, 0.26f));
            Cx(discImage.rectTransform, cx, cy, disc, disc);
            Image ground = Disc(parent, "Ground", Alpha(PInk, 0.12f));
            Cx(ground.rectTransform, cx, groundCy, groundW, 28);
            float w = imageW * 576f / 469f;
            RectTransform host = Cx(UI("Hero", parent), cx - w * 0.03f, cy, w, w * 528f / 576f);
            return Hero(host, dizzy: false, followEquipped: false, animate: true);
        }

        /// <summary>
        /// A round head crop of the driver (the tags, the out overlay, the 4th card): a white rim of
        /// <paramref name="rim"/> px around a masked face of diameter <paramref name="face"/>.
        /// </summary>
        private static RectTransform Head(Transform parent, string name, float face, float rim, Color bg, bool dizzy,
            bool animate, float dropY, out KartHeroView hero, out Image background)
        {
            float d = face + rim * 2f;
            RectTransform head = UI(name, parent);
            head.sizeDelta = new Vector2(d, d);
            if (dropY > 0f)
            {
                Image sh = Disc(head, "Shadow", Alpha(PInk, 0.2f));
                Stretch(sh.rectTransform);
                sh.rectTransform.anchoredPosition = new Vector2(0, -dropY);
            }
            Stretch(Disc(head, "Rim", White).rectTransform);
            background = Disc(head, "Face", bg);
            RectTransform faceRt = Stretch(background.rectTransform, rim, rim, rim, rim);
            faceRt.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            // The board's crop of its kart picture, mapped onto the artboard: the driver's head fills
            // the circle (tub art: 3.07 x the face wide, from -1.18 x the face left, -0.16 x it up).
            float w = (dizzy ? 2.59f : 2.8f) * face;
            RectTransform host = UI("Hero", faceRt);
            host.anchorMin = host.anchorMax = new Vector2(0, 1);
            host.pivot = new Vector2(0, 1);
            host.sizeDelta = new Vector2(w, w * 528f / 576f);
            host.anchoredPosition = new Vector2((dizzy ? -0.95f : -1.05f) * face, (dizzy ? 0.20f : 0.24f) * face);
            hero = Hero(host, dizzy, followEquipped: false, animate: animate);
            return head;
        }

        /// <summary>The seat pill: a white "P1" badge and the seat's name (its colour word until it has one).</summary>
        private static RectTransform SeatPill(Transform parent, int slot)
        {
            RectTransform p = PPill(parent, "Seat Pill", SeatWords[slot - 1], SeatColors.For(slot), 46, 22);
            Image badge = PillIcon(p, "UI/ui_circle", White, 30);
            TextMeshProUGUI tag = Label("Badge", badge.transform, "P" + slot, 16, PInk);
            Stretch(tag.rectTransform);
            Asym(p, 6, 18);
            PillLabel(p).richText = false;
            return p;
        }

        private static float FitWidth(RectTransform pill)
        {
            StickerAutoWidth fit = pill.GetComponent<StickerAutoWidth>();
            Canvas.ForceUpdateCanvases();
            if (fit != null) fit.Fit();
            return pill.sizeDelta.x;
        }

        // =====================================================================================
        // BigLobby
        // =====================================================================================

        private static void BuildPartyLobby(RectTransform root, PartyScreen screen)
        {
            RectTransform panel = PartyPanel(root, "Lobby", true, out RectTransform f);

            RectTransform logo = BuildLogo(f);
            Cx(logo, 146, 88, 320, 180);
            logo.localScale = Vector3.one * 0.71f;

            RectTransform party = PPill(f, "Party Race", "PARTY RACE", PLilac, 46, 24, White, MatSoft, 22, tracking: 1f);
            Cx(party, 640, 63, 160, 46, 2f);

            // Join card: the dashed slot is left empty for Pocket Console's own join overlay.
            RectTransform join = PCardPanel(f, "Join Card", PCard, 26, 4, 6, 0.14f);
            Bx(join, 836, 24, 400, 168);
            Image slotDash = Img(Bx(UI("Join Code Slot", join), 18, 18, 132, 132), Spr("UI/party_dash_code"), PCodeDash);
            TextMeshProUGUI code = PText(slotDash.transform, "Caption", "Pocket Console\njoin code", 12, PSub);
            Stretch(code.rectTransform);
            code.lineSpacing = 10;
            // The platform's QR (SDK 4.9.0) fills the slot inside its dashes; hidden until it arrives.
            RectTransform qrRect = Stretch(UI("QR", slotDash.transform), 8, 8, 8, 8);
            var qr = qrRect.gameObject.AddComponent<RawImage>();
            qr.raycastTarget = false;
            qr.enabled = false;
            TextMeshProUGUI head = PText(join, "Title", "JOIN ON\nYOUR PHONE", 26, PInk, null, TextAlignmentOptions.Left);
            Bx(head.rectTransform, 166, 33, 220, 56);
            head.lineSpacing = -18;
            TextMeshProUGUI racers = PText(join, "Racers", "Up to 4 racers", 14, PSub, null, TextAlignmentOptions.Left);
            Cx(racers.rectTransform, 166 + 110, 101.5f, 220, 18);
            TextMeshProUGUI seats = PText(join, "Seats", "3 of 4 seats taken", 14, PSub, null, TextAlignmentOptions.Left);
            Cx(seats.rectTransform, 166 + 110, 125.5f, 220, 18);

            var cards = new Object[4];
            for (int i = 0; i < 4; i++) cards[i] = SeatCard(f, i + 1, 42 + i * 304, 222, 388, garage: false);

            RectTransform waiting = PPill(f, "Waiting", "WAITING FOR P1 TO PRESS START", PCard, 56, 24, padding: 24);
            Part<Image>(waiting, "Content/Row/Icon").gameObject.SetActive(false);
            RectTransform dots = UI("Dots", waiting.Find("Content/Row"));
            dots.SetSiblingIndex(0);
            dots.sizeDelta = new Vector2(48, 12);
            var dotsLayout = dots.gameObject.AddComponent<LayoutElement>();
            dotsLayout.preferredWidth = dotsLayout.minWidth = 48;
            dotsLayout.preferredHeight = dotsLayout.minHeight = 12;
            Color host = SeatColors.For(1);
            float[] fades = { 1f, 0.6f, 0.3f };
            for (int d = 0; d < 3; d++)
                Point(Disc(dots, "Dot " + d, Alpha(host, fades[d])).rectTransform, new Vector2(0.5f, 0.5f),
                    new Vector2(-18 + d * 18, 0), new Vector2(12, 12));
            Set(waiting.GetComponent<StickerAutoWidth>(), "icon", dots);
            RowSpacing(waiting, 12);
            PillLabel(waiting).richText = false;
            Cx(waiting, 640, 662, 460, 56);

            Set(screen, "lobbyPanel", panel.gameObject);
            Set(screen, "lobbyCards", cards);
            Set(screen, "seatsLabel", seats);
            Set(screen, "waitingLabel", PillLabel(waiting));
            Set(screen, "joinQr", qr);
            Set(screen, "joinCaption", code);
            Set(screen, "joinCodeLabel", racers);
        }

        /// <summary>One seat card (BigLobby 284x388 or BigGarage 284x440) with its open-seat twin.</summary>
        private static PartySeatCardView SeatCard(RectTransform f, int slot, float left, float top, float h, bool garage)
        {
            Color seat = SeatColors.For(slot);
            RectTransform rt = Bx(UI("Seat " + slot, f), left, top, 284, h);
            var view = rt.gameObject.AddComponent<PartySeatCardView>();

            // --- the open seat: dashed, a soft disc of the seat's colour, and how to take it ---
            RectTransform open = Stretch(UI("Open", rt));
            Stretch(Img(UI("Dash", open), Spr(garage ? "UI/party_dash_tall" : "UI/party_dash_seat"), PDash).rectTransform);
            float mid = h / 2f;
            Cx(Disc(open, "Disc", Alpha(seat, 0.3f)).rectTransform, 142, mid - 53.5f, 130, 130);
            TextMeshProUGUI openTitle = PText(open, "Title", $"P{slot} \u00B7 OPEN", 28, PInk);
            Cx(openTitle.rectTransform, 142, mid + 43.5f, 260, 34);
            TextMeshProUGUI openHint = PText(open, "Hint", "Join on your phone\nto race in " + SeatWords[slot - 1].ToLowerInvariant(), 16, PSub);
            openHint.lineSpacing = 14;
            Cx(openHint.rectTransform, 142, mid + 97f, 260, 46);

            // --- the joined seat ---
            RectTransform card = PCardPanel(rt, "Card", PCard, 26, 4, garage ? 8 : 6, garage ? 0.18f : 0.14f);
            Stretch(card);
            GameObject ring = null;
            if (garage)
            {
                // READY: "box-shadow: 0 0 0 5px seat colour" around the card.
                Image r = Shape("Ready Ring", card, seat, 26, 5f);
                Stretch(r.rectTransform, -5, -5, -5, -5);
                r.transform.SetSiblingIndex(1);
                ring = r.gameObject;
            }

            RectTransform pill = SeatPill(card, slot);
            Cx(pill, 142, 43, 140, 46);

            KartHeroView hero = garage
                ? HeroBlock(card, 142, 190, 220, 200, 160, 281, seat, out _)
                : HeroBlock(card, 142, 188, 210, 190, 152, 277, seat, out _);

            RectTransform status = PPill(card, "Status", "JOINED", PMint, garage ? 44 : 40, garage ? 20 : 18, padding: garage ? 18 : 16);
            Image check = PillIcon(status, "Icons/icon_check", PInk, 16);
            RowSpacing(status, 6);
            Cx(status, 142, garage ? 398 : 330, 130, garage ? 44 : 40);

            Set(view, "slot", slot);
            Set(view, "card", card.gameObject);
            Set(view, "openSeat", open.gameObject);
            Set(view, "nameLabel", PillLabel(pill));
            Set(view, "hero", hero);
            Set(view, "statusFace", Part<Image>(status, "Content/Face"));
            Set(view, "statusLabel", PillLabel(status));
            Set(view, "statusCheck", check.gameObject);
            Set(view, "hostColour", PSun);
            Set(view, "joinedColour", PMint);
            Set(view, "pickingColour", PSun);
            Set(view, "garage", garage);
            if (!garage) return view;

            TextMeshProUGUI kart = PText(card, "Kart", "CANDY CLASSIC", 26, PInk, MatHalo);
            Cx(kart.rectTransform, 142, 329, 270, 32);
            TextMeshProUGUI free = PText(card, "Kart State", "FREE IN PARTY", 13, PSub);
            Cx(free.rectTransform, 142, 356, 260, 18);

            // PICKING...: the phone's arrows, drawn here as a reminder (not buttons).
            PillLabel(status).text = "PICKING\u2026";
            check.gameObject.SetActive(false);
            float half = FitWidth(status) / 2f;
            RectTransform arrows = UI("Arrows", card);
            Stretch(arrows);
            foreach (int side in new[] { -1, 1 })
            {
                RectTransform a = PPill(arrows, side < 0 ? "Left" : "Right", "", PSun, 40, 20, padding: 9);
                PillIcon(a, side < 0 ? "Icons/icon_chevron_left" : "Icons/icon_chevron_right", PInk, 22);
                PillLabel(a).gameObject.SetActive(false);
                Cx(a, 142 + side * (half + 10 + 20), 398, 40, 40);
            }
            PillLabel(status).text = "READY";
            check.gameObject.SetActive(true);

            Set(view, "readyRing", ring);
            Set(view, "kartLabel", kart);
            Set(view, "stateLabel", free);
            Set(view, "arrows", arrows.gameObject);
            return view;
        }

        // =====================================================================================
        // BigGarage
        // =====================================================================================

        private static void BuildPartyGarage(RectTransform root, PartyScreen screen)
        {
            RectTransform panel = PartyPanel(root, "Garage", true, out RectTransform f);

            RectTransform title = PPill(f, "Title", "PICK YOUR KARTS", PPink, 46, 24, White, MatSoft, 22, tracking: 1f);
            Cx(title, 640, 49, 220, 46, 2f);

            // "N OF M READY" with a dot per joined seat; the dots' own layout group sizes the pill.
            RectTransform count = PPill(f, "Ready Count", "3 OF 4 READY", PCard, 44, 20, padding: 18);
            Part<Image>(count, "Content/Row/Icon").gameObject.SetActive(false);
            RectTransform dots = UI("Dots", count.Find("Content/Row"));
            dots.SetSiblingIndex(0);
            var h = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var faces = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                RectTransform dot = UI("Dot " + (i + 1), dots);
                dot.sizeDelta = new Vector2(22, 22);
                Image sh = Disc(dot, "Shadow", Alpha(PInk, 0.18f));
                Stretch(sh.rectTransform);
                sh.rectTransform.anchoredPosition = new Vector2(0, -2);
                Stretch(Disc(dot, "Rim", White).rectTransform);
                Image face = Disc(dot, "Face", i == 2 ? PGreyDot : PMint);
                Stretch(face.rectTransform, 3, 3, 3, 3);
                faces[i] = face;
            }
            Set(count.GetComponent<StickerAutoWidth>(), "icon", dots);
            RowSpacing(count, 14);
            Cx(count, 640, 106, 290, 44);

            var cards = new Object[4];
            for (int i = 0; i < 4; i++) cards[i] = SeatCard(f, i + 1, 42 + i * 304, 156, 440, garage: true);

            TextMeshProUGUI hint = PText(f, "Hint", "Pick on your phone. The race starts when everyone is ready.", 17, PSub);
            Cx(hint.rectTransform, 640, 686, 800, 24);

            Set(screen, "garagePanel", panel.gameObject);
            Set(screen, "garageCards", cards);
            Set(screen, "readyDots", faces);
            Set(screen, "readyLabel", PillLabel(count));
            Set(screen, "readyDot", PMint);
            Set(screen, "waitingDot", PGreyDot);
        }

        // =====================================================================================
        // BigCountdown, BigRace2, BigRaceOut: overlays on the live split screen
        // =====================================================================================

        private static void BuildPartyRace(RectTransform root, PartyScreen screen)
        {
            RectTransform panel = PartyPanel(root, "Race", false, out RectTransform frame);
            Object.DestroyImmediate(frame.gameObject); // the overlay follows the panes, not a frame

            var outs = new Object[4];
            for (int i = 0; i < 4; i++) outs[i] = OutOverlay(panel, i + 1);

            Image shade = Img(Stretch(UI("Shade", panel)), Spr("UI/ui_solid"), Alpha(PInk, 0.18f));

            // Every edge before every line, so where two lines cross the white stays on top.
            var edges = new Object[4];
            var dividers = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                Image edge = Img(UI("Divider Edge " + (i + 1), panel), Spr("UI/ui_solid"), Alpha(PInk, 0.15f));
                edge.gameObject.SetActive(false);
                edges[i] = edge.rectTransform;
            }
            for (int i = 0; i < 4; i++)
            {
                Image line = Img(UI("Divider " + (i + 1), panel), Spr("UI/ui_solid"), White);
                line.gameObject.SetActive(false);
                dividers[i] = line.rectTransform;
            }

            var tags = new Object[4];
            for (int i = 0; i < 4; i++) tags[i] = PaneTag(panel, i + 1);

            // The shared sign: TAKE / AVOID THE GATE over the colour's swatch and word.
            RectTransform sign = Use("Control_SignPlate", panel, "Sign");
            Point(sign, new Vector2(0.5f, 1f), new Vector2(0, -81), new Vector2(250, 70));
            SetRadius(sign, -1f, -1f);
            Outline(sign, 5);
            Drop(sign, 6, 0.28f);
            Face(sign, PSun);
            TMP_Text word = Part<TMP_Text>(sign, "Content/Word");
            word.fontSharedMaterial = Font.material;
            word.color = PInk;
            word.characterSpacing = 0;
            Responsive(word, new Vector2(40, 40));
            Point(word.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(26, 0), new Vector2(150, 56));
            RectTransform swatchRoot = UI("Swatch", sign.Find("Content"));
            Point(swatchRoot, new Vector2(0.5f, 0.5f), new Vector2(-86, 0), new Vector2(44, 44));
            Stretch(Disc(swatchRoot, "Ink", PInk).rectTransform);
            Stretch(Disc(swatchRoot, "Rim", White).rectTransform, 2, 2, 2, 2);
            Image swatch = Disc(swatchRoot, "Colour", Hex(0xFFA233));
            Stretch(swatch.rectTransform, 6, 6, 6, 6);
            RectTransform caption = (RectTransform)sign.Find("Caption");
            ConfigurePill(caption, PPink, null, White, "TAKE THE GATE");
            SetRadius(caption, -1f, -1f);
            Outline(caption, 4);
            Drop(caption, 4, 0.22f);
            TMP_Text capLabel = PillLabel(caption);
            capLabel.color = White;
            capLabel.fontSharedMaterial = MatSoft;
            capLabel.characterSpacing = 1f / 18f * 100f;
            Responsive(capLabel, new Vector2(18, 18));
            Set(caption.GetComponent<StickerAutoWidth>(), "padding", 16f);
            Same(caption, At(0.5f, 1f, 0, 11, 180, 38, 3f));
            sign.gameObject.SetActive(false);

            RectTransform still = PPill(panel, "Still Racing", "2 STILL RACING", PCard, 42, 18);
            Point(still, new Vector2(0.5f, 0f), new Vector2(0, 39), new Vector2(170, 42));

            // GET READY! over the ring (3, 2, 1), in the middle of the screen.
            RectTransform count = UI("Countdown", panel);
            Point(count, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 300));
            RectTransform ring = Use("Control_CountdownRing", count, "Ring");
            Point(ring, new Vector2(0.5f, 0.5f), new Vector2(0, -18), new Vector2(216, 216));
            Outline(ring, 6);
            Drop(ring, 6, 0.25f);
            Transform arc = ring.Find("Content/Face/Arc");
            Stretch((RectTransform)arc, -2, -2, -2, -2); // the pink ring: 16 px, its outside 100 px from the centre
            arc.GetComponent<Image>().color = PPink;
            TMP_Text number = Part<TMP_Text>(ring, "Content/Number");
            Responsive(number, new Vector2(150, 150));
            number.color = PInk;
            Stretch(number.rectTransform, 0, 0, 0, 8); // "padding-top: 8px"
            RectTransform ready = PPill(count, "Get Ready", "GET READY!", PPink, 50, 26, White, MatSoft, 24, tracking: 1f);
            Point(ready, new Vector2(0.5f, 0.5f), new Vector2(0, 118), new Vector2(200, 50));
            ready.localRotation = Quaternion.Euler(0, 0, 3f);

            Set(screen, "racePanel", panel.gameObject);
            Set(screen, "shade", shade.gameObject);
            Set(screen, "countdown", count.gameObject);
            Set(screen, "countdownRing", ring);
            Set(screen, "countdownLabel", number);
            Set(screen, "sign", sign);
            Set(screen, "signCaption", capLabel);
            Set(screen, "signWord", word);
            Set(screen, "signSwatchRoot", swatchRoot);
            Set(screen, "signSwatch", swatch);
            Set(screen, "stillPill", still.gameObject);
            Set(screen, "stillLabel", PillLabel(still));
            Set(screen, "tags", tags);
            Set(screen, "outs", outs);
            Set(screen, "dividers", dividers);
            Set(screen, "dividerEdges", edges);
        }

        /// <summary>A seat's tag: head, name and the white gates chip.</summary>
        private static PartyPaneTagView PaneTag(RectTransform panel, int slot)
        {
            RectTransform tag = PPill(panel, "Tag P" + slot, "P" + slot, SeatColors.For(slot), 50, 22);
            Drop(tag, 4, 0.25f);
            Asym(tag, 5, 14);
            PillLabel(tag).richText = false;
            Transform row = tag.Find("Content/Row");
            Part<Image>(tag, "Content/Row/Icon").gameObject.SetActive(false);
            RectTransform head = Head(row, "Head", 30, 3, White, false, false, 3, out KartHeroView hero, out _);
            head.SetSiblingIndex(0);
            var headLayout = head.gameObject.AddComponent<LayoutElement>();
            headLayout.preferredWidth = headLayout.minWidth = 36;
            headLayout.preferredHeight = headLayout.minHeight = 36;

            // The gates chip sizes itself: 10 px either side, the count, 4 px, GATES.
            RectTransform chip = UI("Gates", row);
            Image chipFace = Shape("Face", chip, White, -1, 0f);
            chipFace.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var h = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
            // 28 tall; the labels share a baseline, set 21 px down so the digits sit in the middle.
            h.padding = new RectOffset(10, 10, 9, -5);
            h.spacing = 4;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            TextMeshProUGUI n = PText(chip, "Count", "0", 20, PInk, null, TextAlignmentOptions.Baseline);
            TextMeshProUGUI cap = PText(chip, "Caption", "GATES", 11, PSub, null, TextAlignmentOptions.Baseline);
            n.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
            cap.gameObject.AddComponent<LayoutElement>().preferredHeight = 24;
            var chipLayout = chip.gameObject.AddComponent<LayoutElement>();
            chipLayout.preferredHeight = chipLayout.minHeight = 28;
            chipLayout.flexibleHeight = 0; // its own force-expand would otherwise stretch it to the tag's height
            chip.gameObject.SetActive(false);
            Set(tag.GetComponent<StickerAutoWidth>(), "icon", head);
            Set(tag.GetComponent<StickerAutoWidth>(), "extra", chip);

            Point(tag, new Vector2(0, 1), new Vector2(16, -14), new Vector2(120, 50), new Vector2(0, 1));
            var view = tag.gameObject.AddComponent<PartyPaneTagView>();
            Set(view, "tagRect", tag);
            Set(view, "nameLabel", PillLabel(tag));
            Set(view, "head", hero);
            Set(view, "gatesChip", chip);
            Set(view, "gatesLabel", n);
            return view;
        }

        /// <summary>A knocked-out seat's pane: dimmed, with the dizzy driver, the place and the rewards.</summary>
        private static PartyOutView OutOverlay(RectTransform panel, int slot)
        {
            RectTransform pane = Stretch(UI("Out P" + slot, panel));
            Img(pane, Spr("UI/ui_solid"), Alpha(PInk, 0.55f));
            RectTransform c = UI("Content", pane);
            Point(c, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(432, 187));

            RectTransform head = Head(c, "Head", 114, 3, SeatColors.For(slot), true, true, 0, out KartHeroView hero, out _);
            Cx(head, 60, 93.5f, 120, 120);

            RectTransform title = PPill(c, "Title", $"P{slot} IS OUT!", PPink, 62, 38, White, MatSoft, 26);
            Point(title, new Vector2(0, 1), new Vector2(142, -31), new Vector2(230, 62), new Vector2(0, 0.5f));
            title.localRotation = Quaternion.Euler(0, 0, 4f);
            PillLabel(title).richText = false;

            RectTransform place = PPill(c, "Place", "3RD \u00B7 7 GATES", PCard, 40, 20);
            Point(place, new Vector2(0, 1), new Vector2(142, -92), new Vector2(170, 40), new Vector2(0, 0.5f));

            RectTransform coins = PPill(c, "Coins", "+46", PSun, 38, 18);
            PillIcon(coins, "Icons/icon_coin", White, 22);
            Asym(coins, 6, 12);
            Point(coins, new Vector2(0, 1), new Vector2(142, -141), new Vector2(90, 38), new Vector2(0, 0.5f));
            RectTransform xp = PPill(c, "XP", "+120 XP", PLavender, 38, 18);
            PillIcon(xp, "Icons/icon_star", PLilac, 22);
            Asym(xp, 6, 12);
            Point(xp, new Vector2(0, 1), new Vector2(240, -141), new Vector2(120, 38), new Vector2(0, 0.5f));

            TextMeshProUGUI note = PText(c, "Note", "Shopping on their phone until the race ends", 14, White, null, TextAlignmentOptions.Left);
            Point(note.rectTransform, new Vector2(0, 1), new Vector2(142, -178.5f), new Vector2(300, 18), new Vector2(0, 0.5f));

            pane.gameObject.SetActive(false);
            var view = pane.gameObject.AddComponent<PartyOutView>();
            Set(view, "paneRect", pane);
            Set(view, "head", hero);
            Set(view, "titleLabel", PillLabel(title));
            Set(view, "placeLabel", PillLabel(place));
            Set(view, "coinsLabel", PillLabel(coins));
            Set(view, "xpLabel", PillLabel(xp));
            Set(view, "coinsPill", coins);
            Set(view, "xpPill", xp);
            Set(view, "titleSize", 38f);
            return view;
        }

        // =====================================================================================
        // BigResults
        // =====================================================================================

        private static void BuildPartyResults(RectTransform root, PartyScreen screen)
        {
            RectTransform panel = PartyPanel(root, "Results", true, out RectTransform f);
            var view = panel.gameObject.AddComponent<PartyResultsView>();

            // Confetti, as the board scatters it.
            (float x, float y, float w, Color c, float rot)[] bits =
            {
                (80, 60, 24, PPink, 30), (1180, 80, 26, PAqua, -25), (210, 230, 20, PSun, 60), (1060, 260, 22, PMint, 15),
                (40, 380, 18, PLilac, -40), (1230, 400, 18, PPink, 70), (420, 40, 20, PMint, -10), (860, 50, 22, PSun, 35),
            };
            foreach (var b in bits)
            {
                Image bit = Shape("Confetti", f, b.c, -1, 0f);
                Bx(bit.rectTransform, b.x, b.y, b.w, 10, -b.rot);
            }

            TextMeshProUGUI title = PText(f, "Title", "P2 WINS!", 76, PInk, MatHaloTitle);
            Cx(title.rectTransform, 640, 56, 1000, 92, 3f);
            title.richText = false;

            PartyPodiumView second = Podium(f, "Second", 2, 250, 464, 160, PSilver, 378, 180, 160, 128, 449);
            PartyPodiumView first = Podium(f, "First", 1, 546, 424, 200, PSun, 314, 220, 200, 160, 406);
            PartyPodiumView third = Podium(f, "Third", 3, 842, 484, 140, PBronze, 390, 180, 160, 128, 469);
            Image crown = Img(Bx(UI("Crown", first.transform), 543, 160, 78, 67, -12f), Spr("UI/party_crown"), White);
            PartyPodiumView fourth = FourthCard(f);

            // Footer: the host's choice, and the note that every seat's save has its rewards.
            RectTransform row = Cx(UI("Footer", f), 640, 669, 1100, 50);
            RectTransform footer = PPill(row, "Pill", "P1 PICKS ON THEIR PHONE: PLAY AGAIN OR HOME", PCard, 50, 21, padding: 22);
            Point(footer, new Vector2(0.5f, 0.5f), new Vector2(-100, 0), new Vector2(560, 50));
            PillLabel(footer).richText = false;
            RectTransform saved = UI("Saved", row);
            Image tick = Disc(saved, "Tick", PMint);
            Point(tick.rectTransform, new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(16, 16));
            Image tickIcon = Img(UI("Icon", tick.transform), Spr("Icons/icon_check"), PInk);
            Point(tickIcon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            TextMeshProUGUI note = PText(saved, "Label", "SAVED TO EACH PLAYER'S ARSMI PROFILE", 12, PSub, null, TextAlignmentOptions.Left);
            float noteW = note.GetPreferredValues(note.text).x + 2f;
            Point(note.rectTransform, new Vector2(0, 0.5f), new Vector2(20 + noteW / 2f, 0), new Vector2(noteW, 16));
            Point(saved, new Vector2(0.5f, 0.5f), new Vector2(300, 0), new Vector2(20 + noteW, 16));

            Set(view, "titleLabel", title);
            Set(view, "places", new Object[] { first, second, third, fourth });
            Set(view, "crown", crown.gameObject);
            Set(view, "footerLabel", PillLabel(footer));
            Set(view, "footerPill", footer);
            Set(view, "savedNote", saved);
            Set(screen, "resultsPanel", panel.gameObject);
            Set(screen, "results", view);
        }

        /// <summary>A podium step 280 wide: the kart over the block with place, name, gates and rewards.</summary>
        private static PartyPodiumView Podium(RectTransform f, string name, int slot, float cx, float blockTop, float blockH,
            Color blockColour, float heroCy, float disc, float imageW, float groundW, float groundCy)
        {
            RectTransform rt = Stretch(UI(name, f));
            var view = rt.gameObject.AddComponent<PartyPodiumView>();
            Color seat = SeatColors.For(slot);
            KartHeroView hero = HeroBlock(rt, cx, heroCy, disc, imageW, groundW, groundCy, seat, out Image halo);

            RectTransform block = PCardPanel(rt, "Block", blockColour, 22, 5, 7, 0.2f);
            Bx(block, cx - 140, blockTop, 280, blockH);

            RectTransform placeRow = Cx(UI("Place Row", block), 140, 39, 280, 44);
            TextMeshProUGUI place = PText(placeRow, "Place", PartyResultsView.Ordinal(slot), 44, PInk);
            Point(place.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-40, 0), new Vector2(90, 48));
            RectTransform pill = PPill(placeRow, "Name", "P" + slot, seat, 36, 18, padding: 12);
            Point(pill, new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(60, 36));
            PillLabel(pill).richText = false;

            TextMeshProUGUI gates = PText(block, "Gates", "11 GATES", 18, PInk);
            Cx(gates.rectTransform, 140, 77.5f, 260, 22);

            RectTransform rewards = Cx(UI("Rewards", block), 140, 111, 280, 34);
            RectTransform coins = RewardPill(rewards, "Coins", "+90", "Icons/icon_coin", White, 34, 16, 18);
            RectTransform xp = RewardPill(rewards, "XP", "+240 XP", "Icons/icon_star", PLilac, 34, 16, 18);
            Point(coins, new Vector2(0.5f, 0.5f), new Vector2(-60, 0), new Vector2(80, 34));
            Point(xp, new Vector2(0.5f, 0.5f), new Vector2(50, 0), new Vector2(110, 34));

            Set(view, "hero", hero);
            Set(view, "backdrop", halo);
            Set(view, "placeLabel", place);
            Set(view, "namePill", Part<Image>(pill, "Content/Face"));
            Set(view, "nameLabel", PillLabel(pill));
            Set(view, "gatesLabel", gates);
            Set(view, "coinsLabel", PillLabel(coins));
            Set(view, "xpLabel", PillLabel(xp));
            Set(view, "placeBesideName", true);
            Set(view, "rewardsInRow", true);
            return view;
        }

        private static RectTransform RewardPill(Transform parent, string name, string text, string icon, Color tint,
            float h, float font, float iconSize)
        {
            RectTransform p = PPill(parent, name, text, PCard, h, font, border: 3);
            PillIcon(p, icon, tint, iconSize);
            Asym(p, 5, 10, 3);
            RowSpacing(p, 6);
            return p;
        }

        /// <summary>The 4th place card beside the podium.</summary>
        private static PartyPodiumView FourthCard(RectTransform f)
        {
            RectTransform card = PCardPanel(f, "Fourth", PCard, 26, 4, 6, 0.14f);
            Bx(card, 1040, 330, 200, 294);
            var view = card.gameObject.AddComponent<PartyPodiumView>();
            Color seat = SeatColors.For(4);

            TextMeshProUGUI place = PText(card, "Place", "4TH", 30, PInk);
            Cx(place.rectTransform, 100, 33, 180, 34);
            RectTransform head = Head(card, "Head", 64, 3, seat, false, false, 3, out KartHeroView hero, out Image bg);
            Cx(head, 100, 91, 70, 70);
            RectTransform pill = PPill(card, "Name", "P4", seat, 34, 17, padding: 12);
            Cx(pill, 100, 151, 60, 34);
            PillLabel(pill).richText = false;
            TextMeshProUGUI gates = PText(card, "Gates", "5 GATES", 17, PInk);
            Cx(gates.rectTransform, 100, 186, 180, 20);
            RectTransform coins = RewardPill(card, "Coins", "+30", "Icons/icon_coin", White, 32, 15, 16);
            Cx(coins, 100, 220, 80, 32);
            RectTransform xp = RewardPill(card, "XP", "+80 XP", "Icons/icon_star", PLilac, 32, 15, 16);
            Cx(xp, 100, 260, 100, 32);

            Set(view, "hero", hero);
            Set(view, "backdrop", bg);
            Set(view, "placeLabel", place);
            Set(view, "namePill", Part<Image>(pill, "Content/Face"));
            Set(view, "nameLabel", PillLabel(pill));
            Set(view, "gatesLabel", gates);
            Set(view, "coinsLabel", PillLabel(coins));
            Set(view, "xpLabel", PillLabel(xp));
            Set(view, "placeBesideName", false);
            Set(view, "rewardsInRow", false);
            return view;
        }
    }
}
