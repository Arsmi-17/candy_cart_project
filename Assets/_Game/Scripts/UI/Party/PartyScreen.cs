using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CandyKart.Core;
using CandyKart.Gameplay;
using CandyKart.Systems;

namespace CandyKart.UI.Party
{
    /// <summary>
    /// The Pocket Console Party on the big screen (design-ref/big boards): the lobby while phones are
    /// joined and the game is on its menu, then the garage, the race overlay on the split screen and
    /// the results. While it is up the solo UI (UIRoot) is hidden. Nothing here takes a click: the
    /// SDK drops the big screen's mouse, touch and keys while phones are connected, so the phones
    /// drive everything. State is polled each frame and a label is only written when it changes.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class PartyScreen : MonoBehaviour
    {
        private enum Panel { None, Lobby, Garage, Race, Results }

        private const int Seats = 4;
        /// <summary>How far a middle pane's tag (three panes) drops to clear the shared sign.</summary>
        private const float BelowSign = 124f;

        private static PartyLobby s_lobby;
        private static Func<PartyRace> s_race;
        // The Pocket Console room (SDK 4.9.0), for the join card. Versioned so Update applies it once.
        private static string s_code = "";
        private static Texture2D s_qr;
        private static int s_roomVersion;
        // With no phones in, the lobby still shows the room so the first racer can scan it. A click,
        // tap or key on the big screen puts it away for solo play until a phone joins or the room changes.
        private static bool s_soloChosen;
        private int _roomVersion = -1;

        [SerializeField] private Canvas canvas;
        [SerializeField] private GameObject lobbyPanel;
        [SerializeField] private GameObject garagePanel;
        [SerializeField] private GameObject racePanel;
        [SerializeField] private GameObject resultsPanel;

        [Header("Lobby")]
        [SerializeField] private PartySeatCardView[] lobbyCards = new PartySeatCardView[0];
        [SerializeField] private TMP_Text seatsLabel;
        [Tooltip("WAITING FOR NAME TO PRESS START. Player text: rich text stays off.")]
        [SerializeField] private TMP_Text waitingLabel;
        [Tooltip("The join card's QR, inside the dashed slot. Empty until the platform sends the room.")]
        [SerializeField] private RawImage joinQr;
        [Tooltip("The slot's caption, shown while there is no QR.")]
        [SerializeField] private TMP_Text joinCaption;
        [Tooltip("The card's second line: the room code once known, else how many can race.")]
        [SerializeField] private TMP_Text joinCodeLabel;

        [Header("Garage")]
        [SerializeField] private PartySeatCardView[] garageCards = new PartySeatCardView[0];
        [Tooltip("The face of each seat's dot; its parent is the whole dot (white rim and shadow).")]
        [SerializeField] private Image[] readyDots = new Image[0];
        [SerializeField] private TMP_Text readyLabel;
        [SerializeField] private Color readyDot = new Color32(0x43, 0xD9, 0xAD, 0xFF);
        [SerializeField] private Color waitingDot = new Color32(0xE3, 0xDD, 0xDB, 0xFF);

        [Header("Race")]
        [SerializeField] private GameObject shade;
        [SerializeField] private GameObject countdown;
        [SerializeField] private RectTransform countdownRing;
        [SerializeField] private TMP_Text countdownLabel;
        [SerializeField] private RectTransform sign;
        [SerializeField] private TMP_Text signCaption;
        [SerializeField] private TMP_Text signWord;
        [SerializeField] private RectTransform signSwatchRoot;
        [SerializeField] private Image signSwatch;
        [SerializeField] private GameObject stillPill;
        [SerializeField] private TMP_Text stillLabel;
        [SerializeField] private PartyPaneTagView[] tags = new PartyPaneTagView[0];
        [SerializeField] private PartyOutView[] outs = new PartyOutView[0];
        [Tooltip("White lines between the panes; one per pane edge that is not the screen's.")]
        [SerializeField] private RectTransform[] dividers = new RectTransform[0];
        [Tooltip("The faint ink edge under each divider (drawn before every line, so crossings stay white).")]
        [SerializeField] private RectTransform[] dividerEdges = new RectTransform[0];
        [SerializeField] private float popSeconds = 0.3f;
        [SerializeField] private float popFromScale = 1.3f;

        [Header("Results")]
        [SerializeField] private PartyResultsView results;

        private PartyLobby _lobby;
        private PartyRace _race;
        private Panel _panel = Panel.None;
        private bool _lobbyDirty = true;
        private Canvas _soloCanvas;
        private bool _hidSolo;

        // What the race overlay shows now, so labels are written only when something changes.
        private int _count = -1;
        private int _number = -1;
        private float _popAt = -1f;
        private GateRow _row;
        private Data.CandyColorDef _rowColour;
        private bool _rowAvoid;
        private int _still = -1;
        private bool _paused;
        private readonly Rect[] _panes = new Rect[Seats];
        private readonly bool[] _out = new bool[Seats];

        /// <summary>Called by the Pocket Console controller once it has a lobby.</summary>
        public static void Bind(PartyLobby lobby, Func<PartyRace> race)
        {
            s_lobby = lobby;
            s_race = race;
        }

        /// <summary>
        /// The room's code ("400 282") and its QR, from the platform. The screen keeps the texture
        /// and destroys the one it replaces. An empty code and a null QR put the card back to its
        /// "join on your phone" fallback.
        /// </summary>
        public static void ShowRoom(string spacedCode, Texture2D qr)
        {
            if (s_qr != null && s_qr != qr) Destroy(s_qr);
            string code = spacedCode ?? "";
            if (code != s_code) s_soloChosen = false;
            s_code = code;
            s_qr = qr;
            s_roomVersion++;
        }

        private void ApplyRoom()
        {
            _roomVersion = s_roomVersion;
            if (joinQr != null)
            {
                joinQr.texture = s_qr;
                joinQr.enabled = s_qr != null;
            }
            if (joinCaption != null) joinCaption.gameObject.SetActive(s_qr == null);
            if (joinCodeLabel != null) joinCodeLabel.text = s_code.Length > 0 ? "CODE " + s_code : "Up to 4 racers";
        }

        private void Awake()
        {
            if (waitingLabel != null) waitingLabel.richText = false;
            ShowPanel(Panel.None);
        }

        private void OnDestroy()
        {
            Hook(null);
            RestoreSolo();
        }

        private void Update()
        {
            if (!ReferenceEquals(_lobby, s_lobby)) Hook(s_lobby);
            if (_roomVersion != s_roomVersion) ApplyRoom();
            if (_lobby != null && _lobby.Seated > 0) s_soloChosen = false;
            PartyRace race = s_race?.Invoke();
            Panel wanted = Wanted(_lobby, race);
            if (wanted != _panel) ShowPanel(wanted);

            switch (_panel)
            {
                case Panel.Lobby:
                    if (_lobbyDirty) FillLobby();
                    if (_lobby.Seated == 0 && !PocketConsoleController.PhonesOnly && ScreenPressed()) s_soloChosen = true;
                    break;
                case Panel.Garage:
                    if (_lobbyDirty) FillGarage();
                    break;
                case Panel.Race:
                    TickRace(race);
                    break;
                case Panel.Results:
                    if (_lobbyDirty || !ReferenceEquals(race, _race)) { _race = race; _lobbyDirty = false; results.Show(_lobby, race); }
                    break;
            }
        }

        private static Panel Wanted(PartyLobby lobby, PartyRace race)
        {
            if (lobby == null) return Panel.None;
            switch (lobby.Phase)
            {
                case PartyPhase.Lobby:
                    GameManager game = GameManager.Instance;
                    bool waitingForFirst = lobby.Seated == 0 && s_code.Length > 0 && !s_soloChosen;
                    return (lobby.Seated >= 1 || waitingForFirst) && game != null && game.State == GameState.Menu ? Panel.Lobby : Panel.None;
                case PartyPhase.Garage: return Panel.Garage;
                case PartyPhase.Racing: return race != null ? Panel.Race : Panel.None;
                case PartyPhase.Results: return race != null ? Panel.Results : Panel.None;
                default: return Panel.None;
            }
        }

        private void Hook(PartyLobby lobby)
        {
            if (_lobby != null) _lobby.Changed -= OnLobbyChanged;
            _lobby = lobby;
            if (_lobby != null) _lobby.Changed += OnLobbyChanged;
            _lobbyDirty = true;
        }

        private void OnLobbyChanged() => _lobbyDirty = true;

        private void ShowPanel(Panel panel)
        {
            _panel = panel;
            _lobbyDirty = true;
            _race = null;
            SetActive(lobbyPanel, panel == Panel.Lobby);
            SetActive(garagePanel, panel == Panel.Garage);
            SetActive(racePanel, panel == Panel.Race);
            SetActive(resultsPanel, panel == Panel.Results);
            bool up = panel != Panel.None;
            if (canvas != null) canvas.enabled = up;
            if (up) HideSolo();
            else RestoreSolo();
        }

        private static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        // ---- The solo UI -------------------------------------------------------------------

        private void HideSolo()
        {
            if (_soloCanvas == null && UIRoot.Instance != null) _soloCanvas = UIRoot.Instance.GetComponent<Canvas>();
            if (_soloCanvas == null || !_soloCanvas.enabled) return;
            _soloCanvas.enabled = false;
            _hidSolo = true;
        }

        private void RestoreSolo()
        {
            if (!_hidSolo) return;
            _hidSolo = false;
            if (_soloCanvas != null) _soloCanvas.enabled = true;
        }

        // ---- Lobby and garage --------------------------------------------------------------

        private void FillLobby()
        {
            _lobbyDirty = false;
            for (int i = 0; i < lobbyCards.Length; i++) lobbyCards[i].Show(_lobby.Seat(i + 1), i + 1 == _lobby.Host);
            // Words in kit pills are set with .text: the pill measures .text, and TMP's SetText
            // does not update it, so the pill would put its old words back.
            if (seatsLabel != null) seatsLabel.text = _lobby.Seated + " of 4 seats taken";
            if (waitingLabel != null)
                waitingLabel.text = _lobby.Seated == 0
                    ? "SCAN TO JOIN, OR " + (Mouse.current == null && Touchscreen.current != null ? "TAP" : "CLICK") + " TO PLAY SOLO"
                    : "WAITING FOR " + PartySeatCardView.Display(_lobby.Seat(_lobby.Host)?.Name, _lobby.Host) + " TO PRESS START";
        }

        /// <summary>Any click, tap or key on the big screen this frame.</summary>
        private static bool ScreenPressed()
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            return Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        }

        private void FillGarage()
        {
            _lobbyDirty = false;
            int ready = 0;
            for (int i = 0; i < garageCards.Length; i++)
            {
                PartySeat seat = _lobby.Seat(i + 1);
                garageCards[i].Show(seat);
                if (seat != null && seat.Joined && seat.Ready) ready++;
            }
            for (int i = 0; i < readyDots.Length; i++)
            {
                PartySeat seat = _lobby.Seat(i + 1);
                bool joined = seat != null && seat.Joined && !seat.Away;
                SetActive(readyDots[i].transform.parent.gameObject, joined);
                if (joined) readyDots[i].color = seat.Ready ? readyDot : waitingDot;
            }
            if (readyLabel != null) readyLabel.text = ready + " OF " + _lobby.Count + " READY";
        }

        // ---- Race --------------------------------------------------------------------------

        private void TickRace(PartyRace race)
        {
            if (!ReferenceEquals(race, _race))
            {
                _race = race;
                _count = _number = _still = -1;
                _row = null;
                _rowColour = null;
                _lobbyDirty = true;
                for (int i = 0; i < Seats; i++) { _panes[i] = new Rect(-1f, -1f, 0f, 0f); _out[i] = false; }
                foreach (PartyPaneTagView tag in tags) tag.Clear();
                foreach (PartyOutView view in outs) view.Clear();
            }

            bool counting = race.IsCountingDown;
            SetActive(shade, counting);
            SetActive(countdown, counting);
            if (counting) TickCountdown(race);

            int count = race.PlayerCount;
            bool looks = _lobbyDirty || count != _count;
            _lobbyDirty = false;
            bool layout = count != _count;
            _count = count;

            int alive = 0;
            for (int i = 0; i < Seats; i++)
            {
                int slot = i + 1;
                bool seated = slot <= count;
                bool isAlive = seated && race.IsSeatAlive(slot);
                if (isAlive) alive++;
                Rect pane = seated ? race.PaneRect(slot) : Rect.zero;
                if (pane != _panes[i]) { _panes[i] = pane; layout = true; }
                bool isOut = seated && !isAlive;

                PartyPaneTagView tag = i < tags.Length ? tags[i] : null;
                if (tag != null)
                {
                    SetActive(tag.gameObject, isAlive);
                    if (isAlive)
                    {
                        bool middle = pane.xMin > .01f && pane.xMax < .99f;
                        tag.Place(pane, pane.center.x > .5f + .001f, middle ? BelowSign : 0f);
                        tag.SetName(_lobby.Seat(slot)?.Name, slot);
                        tag.SetGates(race.Gates(slot), !counting);
                    }
                }

                PartyOutView view = i < outs.Length ? outs[i] : null;
                if (view != null)
                {
                    SetActive(view.gameObject, isOut);
                    if (isOut)
                    {
                        view.Place(pane);
                        view.Show(_lobby.Seat(slot)?.Name, slot, race.PlaceOf(slot), race.Gates(slot), race.SatOut(slot));
                    }
                }

                if (seated && (looks || isOut != _out[i])) SetLooks(i, slot);
                _out[i] = isOut;
            }
            if (layout) LayoutDividers(count);

            bool showSign = race.IsRunning && race.Prompt != null && race.Prompt.SignColour != null;
            SetActive(sign.gameObject, showSign);
            if (showSign) TickSign(race.Prompt);

            bool showStill = !counting && !race.IsOver;
            SetActive(stillPill, showStill);
            if (showStill && (alive != _still || race.IsPaused != _paused))
            {
                _still = alive;
                _paused = race.IsPaused;
                stillLabel.text = _paused ? "PAUSED" : alive + " STILL RACING";
            }
        }

        private void SetLooks(int index, int slot)
        {
            PartySeat seat = _lobby.Seat(slot);
            if (seat == null) return;
            var look = KartAppearance.For(seat.Profile, seat.BodyId, SeatColors.For(slot));
            if (index < tags.Length) tags[index].SetLook(look);
            if (index < outs.Length) outs[index].SetLook(look);
        }

        private void TickCountdown(PartyRace race)
        {
            int number = Mathf.Clamp(Mathf.CeilToInt(race.CountdownLeft), 1, 3);
            if (number != _number)
            {
                _number = number;
                countdownLabel.SetText("{0}", number);
                _popAt = Time.unscaledTime;
            }
            float t = popSeconds > 0f ? Mathf.Clamp01((Time.unscaledTime - _popAt) / popSeconds) : 1f;
            float eased = 1f - (1f - t) * (1f - t);
            countdownRing.localScale = Vector3.one * Mathf.Lerp(popFromScale, 1f, eased);
        }

        private void TickSign(GateRow row)
        {
            if (ReferenceEquals(row, _row) && ReferenceEquals(row.SignColour, _rowColour) && row.AsksToAvoid == _rowAvoid) return;
            _row = row;
            _rowColour = row.SignColour;
            _rowAvoid = row.AsksToAvoid;
            signCaption.text = _rowAvoid ? "AVOID THE GATE" : "TAKE THE GATE";
            signWord.text = _rowColour.DisplayWord;
            signSwatch.color = _rowColour.Paint;

            // The plate hugs its contents: 5 border, 14, the 40 swatch, 12, the word, 26, 5 border.
            float word = signWord.GetPreferredValues(signWord.text).x;
            float width = 5f + 14f + 40f + 12f + word + 26f + 5f;
            sign.sizeDelta = new Vector2(width, sign.sizeDelta.y);
            RectTransform swatch = signSwatchRoot;
            swatch.anchoredPosition = new Vector2(-width / 2f + 5f + 14f + 20f, swatch.anchoredPosition.y);
            RectTransform wordRect = signWord.rectTransform;
            wordRect.sizeDelta = new Vector2(word + 4f, wordRect.sizeDelta.y);
            wordRect.anchoredPosition = new Vector2(-width / 2f + 5f + 14f + 40f + 12f + word / 2f, wordRect.anchoredPosition.y);
        }

        /// <summary>A white line along each pane's left and top edge that is not the screen's edge.</summary>
        private void LayoutDividers(int count)
        {
            int used = 0;
            for (int i = 0; i < count && i < Seats; i++)
            {
                Rect pane = _panes[i];
                if (pane.width <= 0f) continue;
                if (pane.xMin > .001f && used < dividers.Length)
                    Line(used++, new Vector2(pane.xMin, pane.yMin), new Vector2(pane.xMin, pane.yMax), true);
                if (pane.yMax < .999f && used < dividers.Length)
                    Line(used++, new Vector2(pane.xMin, pane.yMax), new Vector2(pane.xMax, pane.yMax), false);
            }
            for (int i = used; i < dividers.Length; i++)
            {
                SetActive(dividers[i].gameObject, false);
                if (i < dividerEdges.Length) SetActive(dividerEdges[i].gameObject, false);
            }
        }

        private void Line(int index, Vector2 from, Vector2 to, bool vertical)
        {
            // 6 px of white centred on the edge, over 10 px of faint ink ("box-shadow: 0 0 0 2px").
            Place(dividers[index], from, to, vertical, 3f);
            if (index < dividerEdges.Length) Place(dividerEdges[index], from, to, vertical, 5f);
        }

        private static void Place(RectTransform line, Vector2 from, Vector2 to, bool vertical, float half)
        {
            SetActive(line.gameObject, true);
            line.anchorMin = from;
            line.anchorMax = to;
            line.pivot = new Vector2(.5f, .5f);
            line.offsetMin = vertical ? new Vector2(-half, 0f) : new Vector2(0f, -half);
            line.offsetMax = vertical ? new Vector2(half, 0f) : new Vector2(0f, half);
        }
    }
}
