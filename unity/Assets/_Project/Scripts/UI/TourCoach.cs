using System;
using StackIt.Client;
using StackIt.Client.Theming;
using StackIt.Game;
using StackIt.Services;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace StackIt.UI
{
    /// <summary>
    /// Blocky's tour on the overlay canvas. The intro: three cards for a brand-new player (what
    /// to tap, that a run can be sent to friends, where a friend's code goes). The tips: the screen
    /// dims except one button, ringed, with Blocky beside it saying what it does. A tap anywhere
    /// closes a tip; a tap on the lit button also presses it. What <see cref="Tour"/> decides,
    /// this shows. Blocky also stops the player before Instagram or TikTok opens, to say where the
    /// copied challenge link goes (<see cref="ShowNote"/>). Everything Blocky says sits on its own
    /// coach.* colours, a speech bubble that isn't one of the game's plain cards.
    /// </summary>
    public sealed class TourCoach : MonoBehaviour
    {
        private const float Pad = 8f;           // the lit hole around the button
        private const float Gap = 14f;          // between the hole and Blocky's card
        private const float GuideMax = 340f;
        private const float BlockyWidth = 60f;
        private const float CardPadX = 16f, CardPadY = 14f, CaptionHeight = 18f;
        private const float BubbleRadius = 18f, Edge = 2f;
        private const float TailSize = 16f, TailInset = 3f; // the inner tail covers the card's edge where they meet
        private const float TipDelay = 0.45f;   // the screen's own entrance settles first

        private static readonly (string Title, string Body, MascotMood Mood)[] IntroPages =
        {
            ("tour.intro.play_title", "tour.intro.play_body", MascotMood.Joy),
            ("tour.intro.share_title", "tour.intro.share_body", MascotMood.Rally),
            ("tour.intro.code_title", "tour.intro.code_body", MascotMood.Smug),
        };

        private RectTransform _root;
        private ITelemetry _telemetry;
        private Tour _tour;

        // The tip.
        private RectTransform _spot;
        private RoundedRect _top, _bottom, _left, _right, _ring;
        private RectTransform _guide, _card, _tail, _tailEdge;
        private Blocky _guideBlocky;
        private TextMeshProUGUI _line;
        private RectTransform _target;
        private Button _targetButton;
        private string _step;
        private readonly Vector3[] _corners = new Vector3[4];
        private UnityAction _pressed;

        // The intro.
        private RectTransform _intro;
        private Blocky _introBlocky;
        private TextMeshProUGUI _introTitle, _introBody;
        private RectTransform _dots;
        private Button _next, _skip;
        private int _page;
        private Action _introDone;
        private Action _noteGo;

        public bool Showing => _root.gameObject.activeSelf;

        public static TourCoach Create(Transform overlay, Tour tour, ITelemetry telemetry)
        {
            RectTransform root = UiKit.Stretch(UiKit.Rect("Tour", overlay));
            TourCoach coach = root.gameObject.AddComponent<TourCoach>();
            coach._root = root;
            coach._telemetry = telemetry;
            coach._tour = tour;
            coach._pressed = () => coach.Close("target");
            coach.BuildSpot();
            coach.BuildIntro();
            root.gameObject.SetActive(false);
            return coach;
        }

        // --- the tip ---------------------------------------------------------------------------------

        private void BuildSpot()
        {
            _spot = UiKit.Stretch(UiKit.Rect("Spot", _root));
            _top = Shade("Top");
            _bottom = Shade("Bottom");
            _left = Shade("Left");
            _right = Shade("Right");
            _ring = UiKit.Solid(_spot, "Ring", T.Accent, 20f, alpha: 0f, ring: T.Accent, ringWidth: 3f, glow: T.AccentGlow);
            Corner(_ring.rectTransform);

            _guide = UiKit.Rect("Guide", _spot);
            _guide.anchorMin = _guide.anchorMax = Vector2.zero;
            _guideBlocky = Blocky.Create(_guide, BlockyWidth);
            Corner((RectTransform)_guideBlocky.transform);

            // A speech bubble: its tail points back at Blocky, on the left.
            _card = UiKit.Rect("Bubble", _guide);
            Corner(_card);
            _tailEdge = Tail("TailEdge", 0f, ring: true);
            UiKit.Stretch(Bubble(_card, BubbleRadius).rectTransform);
            _tail = Tail("Tail", TailInset, ring: false);
            _line = UiKit.Text(_card, "", TextRole.Body, T.CoachText, TextAlignmentOptions.TopLeft);
            UiKit.Stretch(_line.rectTransform, CardPadX, CardPadY, CardPadX, CardPadY + CaptionHeight);
            TextMeshProUGUI hint = UiKit.Text(_card, L.T("tour.tap_to_close"), TextRole.Caption, T.CoachCaption, TextAlignmentOptions.BottomLeft);
            UiKit.Stretch(hint.rectTransform, CardPadX, CardPadY, CardPadX, CardPadY);
        }

        /// <summary>Blocky's card: coach colours, a 2 px edge and a soft glow.</summary>
        private static RoundedRect Bubble(Transform parent, float radius) =>
            UiKit.Solid(parent, "Face", T.CoachFill, radius, ring: T.CoachBorder, ringWidth: Edge, glow: T.CoachGlow);

        /// <summary>
        /// Half of a turned square sticking out of the card's left edge. The edged one goes under
        /// the card; a plain one, nudged in by <paramref name="inset"/>, goes over the card's edge.
        /// </summary>
        private RectTransform Tail(string name, float inset, bool ring)
        {
            RoundedRect tail = ring
                ? UiKit.Solid(_card, name, T.CoachFill, 3f, ring: T.CoachBorder, ringWidth: Edge)
                : UiKit.Solid(_card, name, T.CoachFill, 3f);
            RectTransform rt = tail.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(TailSize, TailSize);
            rt.anchoredPosition = new Vector2(inset, 0f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return rt;
        }

        /// <summary>One of the four dim panels around the hole; a tap on it closes the tip.</summary>
        private RoundedRect Shade(string name)
        {
            RoundedRect shade = UiKit.Solid(_spot, name, T.OverlayDim, 0f);
            Corner(shade.rectTransform);
            shade.raycastTarget = true;
            var tap = shade.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(() => Close("closed"));
            return shade;
        }

        private static void Corner(RectTransform rt) => rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;

        /// <summary>
        /// Lights <paramref name="target"/> once <paramref name="owner"/>'s entrance has settled. If
        /// that screen has gone by then, the tip stays due for next time.
        /// </summary>
        public void Point(UiScreen owner, RectTransform target, TourTip? tip)
        {
            if (!tip.HasValue) return;
            Tween.Run(this, TipDelay, _ => { }, () =>
            {
                if (owner.Visible && target != null && target.gameObject.activeInHierarchy) Show(target, tip.Value);
            });
        }

        private void Show(RectTransform target, TourTip tip)
        {
            Close(null);
            _intro.gameObject.SetActive(false);
            _spot.gameObject.SetActive(true);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _target = target;
            _step = tip.ToString();
            _targetButton = target.GetComponent<Button>();
            if (_targetButton != null) _targetButton.onClick.AddListener(_pressed);

            string line = L.T(Tour.LineKey(tip));
            _line.text = line;
            float guideWidth = Mathf.Min(_root.rect.width - 2f * Ui.Side, GuideMax);
            float cardWidth = guideWidth - BlockyWidth - 10f;
            float textHeight = _line.GetPreferredValues(line, cardWidth - 2f * CardPadX, 0f).y;
            float cardHeight = textHeight + 2f * CardPadY + CaptionHeight;
            _card.sizeDelta = new Vector2(cardWidth, cardHeight);
            _card.anchoredPosition = new Vector2(BlockyWidth + 10f, 0f);
            float blockyHeight = ((RectTransform)_guideBlocky.transform).sizeDelta.y;
            _guide.sizeDelta = new Vector2(guideWidth, Mathf.Max(cardHeight, blockyHeight));
            // The tail at Blocky's face, kept clear of the card's rounded corners.
            float tailY = Mathf.Clamp(blockyHeight * 0.62f, BubbleRadius, cardHeight - BubbleRadius);
            _tailEdge.anchoredPosition = new Vector2(0f, tailY);
            _tail.anchoredPosition = new Vector2(TailInset, tailY);
            _guideBlocky.SetMood(Tour.Mood(tip));
            if (!Look.ReduceMotion) Tween.PopIn(_card, 0.26f);
            Place();
            _tour.Done(tip);
            Track("shown");
        }

        // The screen under it may still be sliding or scrolling: the hole follows its button.
        private void LateUpdate()
        {
            if (!_spot.gameObject.activeSelf) return;
            if (_target == null || !_target.gameObject.activeInHierarchy) Close("gone");
            else Place();
        }

        private void Place()
        {
            _target.GetWorldCorners(_corners);
            Rect area = _root.rect;
            Vector2 min = Local(_corners[0]) - area.min - new Vector2(Pad, Pad);
            Vector2 max = Local(_corners[2]) - area.min + new Vector2(Pad, Pad);
            float w = area.width, h = area.height;
            Panel(_bottom, 0f, 0f, w, min.y);
            Panel(_top, 0f, max.y, w, h - max.y);
            Panel(_left, 0f, min.y, min.x, max.y - min.y);
            Panel(_right, max.x, min.y, w - max.x, max.y - min.y);
            Panel(_ring, min.x, min.y, max.x - min.x, max.y - min.y);
            _ring.Radius = Mathf.Min(24f, (max.y - min.y) / 2f);

            // Blocky's card on the side with more room, kept on screen.
            bool above = (min.y + max.y) / 2f < h / 2f;
            Vector2 size = _guide.sizeDelta;
            float x = Mathf.Clamp((min.x + max.x) / 2f, size.x / 2f + Ui.Side, Mathf.Max(size.x / 2f + Ui.Side, w - size.x / 2f - Ui.Side));
            _guide.pivot = new Vector2(0.5f, above ? 0f : 1f);
            _guide.anchoredPosition = new Vector2(x, above ? max.y + Gap : min.y - Gap);
        }

        private Vector2 Local(Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, RectTransformUtility.WorldToScreenPoint(null, world), null, out Vector2 p);
            return p;
        }

        private static void Panel(Graphic g, float x, float y, float width, float height)
        {
            g.rectTransform.anchoredPosition = new Vector2(x, y);
            g.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        /// <summary>Closes a tip; <paramref name="action"/> (closed, target, gone) goes to telemetry.</summary>
        private void Close(string action)
        {
            if (_targetButton != null) _targetButton.onClick.RemoveListener(_pressed);
            _targetButton = null;
            _target = null;
            if (!_spot.gameObject.activeSelf) return;
            _spot.gameObject.SetActive(false);
            if (!_intro.gameObject.activeSelf) _root.gameObject.SetActive(false);
            if (action != null) Track(action);
        }

        /// <summary>Another screen came up: a tip about the last one has nothing to point at.</summary>
        public void HideTip() => Close("gone");

        // --- the intro -------------------------------------------------------------------------------

        private void BuildIntro()
        {
            _intro = UiKit.Stretch(UiKit.Rect("Intro", _root));
            UiKit.Dim(_intro);
            RectTransform card = Bubble(_intro, Ui.SheetRadius).rectTransform;
            card.anchorMin = new Vector2(0f, 0.5f);
            card.anchorMax = new Vector2(1f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(-2f * Ui.Side, 0f);
            UiKit.Column(card, 14, new RectOffset(22, 22, 26, 24), TextAnchor.UpperCenter);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            RectTransform stage = UiKit.Rect("Stage", card);
            UiKit.Size(stage, height: 140);
            HorizontalLayoutGroup row = UiKit.Row(stage, 0);
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.LowerCenter;
            _introBlocky = Blocky.Create(stage, 92f);

            _introTitle = UiKit.Text(card, "", TextRole.Title, T.CoachText);
            UiKit.OneLine(_introTitle, 20f);
            UiKit.Size(_introTitle.rectTransform, height: 36);
            _introBody = UiKit.Text(card, "", TextRole.Body, T.CoachText);

            _dots = UiKit.Rect("Dots", card);
            UiKit.Size(_dots, height: 8);
            HorizontalLayoutGroup dots = UiKit.Row(_dots, 8);
            dots.childForceExpandWidth = false;

            _next = UiKit.Primary(card, "", Icons.Play, NextPage);
            _skip = UiKit.CenteredPill(card, L.T("tour.skip"), null, () =>
            {
                if (_noteGo != null) EndNote("cancel");
                else FinishIntro("skipped");
            });
        }

        /// <summary>The intro, from its first card; <paramref name="done"/> runs when it closes either way.</summary>
        public void ShowIntro(Action done)
        {
            Close(null);
            _introDone = done;
            _noteGo = null;
            _spot.gameObject.SetActive(false);
            _intro.gameObject.SetActive(true);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            ShowPage(0);
            Track("shown", "intro");
        }

        private void ShowPage(int page)
        {
            _page = page;
            (string title, string body, MascotMood mood) = IntroPages[page];
            _introTitle.text = L.T(title);
            _introBody.text = L.T(body);
            _introBlocky.SetMood(mood);
            bool last = page == IntroPages.Length - 1;
            UiKit.SetLabel(_next, L.T(last ? "tour.start" : "tour.next"));
            UiKit.SetLabel(_skip, L.T("tour.skip"));
            _skip.transform.parent.gameObject.SetActive(!last);
            _dots.gameObject.SetActive(true);
            UiKit.Clear(_dots);
            for (int i = 0; i < IntroPages.Length; i++)
            {
                RoundedRect dot = UiKit.Solid(_dots, "Dot", i == page ? T.Accent : T.CoachCaption, 4f, alpha: i == page ? 1f : 0.4f);
                UiKit.Size(dot.rectTransform, 8, 8);
            }
        }

        private void NextPage()
        {
            if (_noteGo != null) EndNote("go");
            else if (_page < IntroPages.Length - 1) ShowPage(_page + 1);
            else FinishIntro("finished");
        }

        private void FinishIntro(string action)
        {
            _intro.gameObject.SetActive(false);
            if (!_spot.gameObject.activeSelf) _root.gameObject.SetActive(false);
            Track(action, "intro");
            Action done = _introDone;
            _introDone = null;
            done?.Invoke();
        }

        // --- the share note ----------------------------------------------------------------------------

        /// <summary>
        /// Blocky, on the intro's card, says the challenge link is copied and where to paste it.
        /// It waits for a tap: <paramref name="go"/> (opening Instagram or TikTok) runs only on the
        /// main button, and Cancel shares nothing.
        /// </summary>
        public void ShowNote(ShareNote note, Action go)
        {
            Close(null);
            _introDone = null;
            _noteGo = go;
            _spot.gameObject.SetActive(false);
            _intro.gameObject.SetActive(true);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _introTitle.text = L.T(ShareNote.TitleKey);
            _introBody.text = L.T(note.BodyKey);
            _introBlocky.SetMood(MascotMood.Joy);
            _dots.gameObject.SetActive(false);
            UiKit.SetLabel(_next, L.T(note.GoKey));
            UiKit.SetLabel(_skip, L.T("common.cancel"));
            _skip.transform.parent.gameObject.SetActive(true);
            if (!Look.ReduceMotion) Tween.PopIn(_introBlocky.transform, 0.3f);
            Track("shown", NoteStep);
        }

        private const string NoteStep = "share_note";

        /// <summary>Closes the note; <paramref name="action"/> is go or cancel.</summary>
        private void EndNote(string action)
        {
            Action go = _noteGo;
            _noteGo = null;
            _intro.gameObject.SetActive(false);
            if (!_spot.gameObject.activeSelf) _root.gameObject.SetActive(false);
            Track(action, NoteStep);
            if (action == "go") go?.Invoke();
        }

        private void Track(string action, string step = null) =>
            _telemetry.Track(TelemetryEvents.TourStep, ("step", step ?? _step), ("action", action));
    }
}
