using System;
using System.Collections.Generic;
using UnityEngine;

namespace Guild
{
    public class PageButton
    {
        public string Text = "", Count = "", Hint;
        public Action Press;
        public bool Enabled = true, Selected;
        public int Icon = -1;
        public Rect Area;       // only on a canvas: from the top left corner, metres
        public Color Tint = Color.white;
    }

    public class PageText
    {
        public string Text;
        public Vector2 Place;
        public float Scale = 1f;
        public TextAnchor Anchor;
        public Color Color;
    }

    /// <summary>One screen of the menu. Usual pages are a text with rows of buttons; a canvas puts everything where it wants.</summary>
    public class Page
    {
        public string Title = "", Body = "";
        public int Columns = 2;
        public Vector2? Canvas;
        public readonly List<PageButton> Buttons = new();
        public readonly List<PageText> Texts = new();
        public readonly List<(Vector2 From, Vector2 To, Color Color)> Lines = new();

        public void Add(string text, Action press, bool enabled = true) => Buttons.Add(new PageButton { Text = text, Press = press, Enabled = enabled });

        public PageButton Cell(float x, float y, float width, float height, string text, Action press, bool enabled = true, int icon = -1, string count = "")
        {
            var made = new PageButton { Text = text, Press = press, Enabled = enabled, Icon = icon, Count = count, Area = new Rect(x, y, width, height) };
            Buttons.Add(made);
            return made;
        }

        public void Write(float x, float y, string text, float scale = 1f, TextAnchor anchor = TextAnchor.UpperLeft, Color? color = null) =>
            Texts.Add(new PageText { Text = text, Place = new Vector2(x, y), Scale = scale, Anchor = anchor, Color = color ?? new Color(0.92f, 0.9f, 0.84f) });
    }

    /// <summary>The only menu of the game: a board that appears in front of the player and keeps itself up to date.</summary>
    public class Panel : MonoBehaviour
    {
        const float Width = 0.84f, Gap = 0.015f, RowHeight = 0.075f, CloseDistance = 3f, RefreshTime = 0.2f;

        [SerializeField] GameObject board;
        [SerializeField] Transform plate;
        [SerializeField] Transform rim;
        [SerializeField] TextMesh title;
        [SerializeField] TextMesh body;
        [SerializeField] TextMesh hint;
        [SerializeField] TextMesh[] texts;
        [SerializeField] LineRenderer[] lines;
        [SerializeField] PanelButton[] buttons;
        [SerializeField] PanelButton close;
        [SerializeField] Texture2D icons;

        Func<Page> build;
        float refreshAt;

        public static Panel Instance { get; private set; }
        public bool IsOpen => board.activeSelf;
        public Page Current { get; private set; }
        public Texture2D Icons => icons;

        readonly PageButton closing = new PageButton { Text = "Закрыть", Press = Close };

        void Awake()
        {
            Instance = this;
            board.SetActive(false);
        }

        /// <summary>Opens a menu. The function returns null when the menu makes no sense any more.</summary>
        public static void Open(Func<Page> page)
        {
            if (Instance == null || PlayerBody.Local == null) return;
            bool wasOpen = Instance.IsOpen;
            Instance.build = page;
            Instance.refreshAt = 0f;
            Instance.board.SetActive(true);
            if (!wasOpen) Instance.Place();
            Instance.Refresh();
        }

        public static void Close()
        {
            if (Instance != null) Instance.board.SetActive(false);
        }

        void Place()
        {
            Transform head = Camera.main.transform;
            Vector3 forward = Victims.Flat(head.forward).normalized;
            transform.SetPositionAndRotation(head.position + forward * (DesktopControls.Active ? 1.02f : 0.9f) + Vector3.down * (DesktopControls.Active ? 0.06f : 0.14f), Quaternion.LookRotation(forward));
        }

        void Update()
        {
            if (!IsOpen) return;
            if (World.Instance == null || PlayerBody.Local == null || Vector3.Distance(PlayerBody.Local.HeadPosition, transform.position) > CloseDistance)
            {
                Close();
                return;
            }
            if (Time.time >= refreshAt) Refresh();
            string about = "";
            foreach (PanelButton button in buttons) if (button.gameObject.activeSelf && button.Hot) about = button.Hint;
            if (hint.text != about) hint.text = about;
        }

        void Refresh()
        {
            refreshAt = Time.time + RefreshTime;
            Page page = build();
            if (page == null)
            {
                Close();
                return;
            }
            Current = page;
            title.text = page.Title;
            body.text = page.Body;
            if (page.Canvas is { } size) Draw(page, size);
            else List(page);
        }

        void List(Page page)
        {
            int rowsOfText = page.Body == "" ? 0 : page.Body.Split('\n').Length;
            int rows = (page.Buttons.Count + page.Columns - 1) / page.Columns;
            float textHeight = rowsOfText * 0.034f, height = 0.1f + textHeight + rows * (RowHeight + Gap) + RowHeight + 0.05f;
            float top = height / 2f;
            Frame(Width + 0.08f, height);
            body.transform.localPosition = new Vector3(0f, top - 0.085f, -0.015f);
            float y = top - 0.1f - textHeight - RowHeight / 2f;
            float cell = Width / page.Columns;
            Show(page, i => new Rect((i % page.Columns) * cell - Width / 2f + Gap / 2f, y - i / page.Columns * (RowHeight + Gap), cell - Gap, RowHeight));
            close.Place(new Vector3(0f, -top + RowHeight / 2f + 0.015f, -0.02f), 0.3f, RowHeight * 0.8f);
            closing.Text = "Закрыть";
            close.Show(closing);
        }

        void Draw(Page page, Vector2 size)
        {
            Frame(size.x, size.y);
            Vector3 corner = new Vector3(-size.x / 2f, size.y / 2f, 0f);
            Show(page, i => new Rect(corner.x + page.Buttons[i].Area.x, corner.y - page.Buttons[i].Area.y - page.Buttons[i].Area.height / 2f, page.Buttons[i].Area.width, page.Buttons[i].Area.height));
            close.Place(corner + new Vector3(size.x - 0.04f, -0.04f, -0.02f), 0.05f, 0.05f);
            closing.Text = "X";
            close.Show(closing);
            for (int i = 0; i < page.Texts.Count && i < texts.Length; i++)
            {
                PageText text = page.Texts[i];
                texts[i].text = text.Text;
                texts[i].anchor = text.Anchor;
                texts[i].alignment = text.Anchor is TextAnchor.UpperCenter or TextAnchor.MiddleCenter ? TextAlignment.Center : TextAlignment.Left;
                texts[i].color = text.Color;
                texts[i].transform.localPosition = corner + new Vector3(text.Place.x, -text.Place.y, -0.033f);
                texts[i].transform.localScale = Vector3.one * text.Scale;
            }
            for (int i = 0; i < page.Lines.Count && i < lines.Length; i++)
            {
                lines[i].SetPosition(0, corner + new Vector3(page.Lines[i].From.x, -page.Lines[i].From.y, -0.012f));
                lines[i].SetPosition(1, corner + new Vector3(page.Lines[i].To.x, -page.Lines[i].To.y, -0.012f));
                lines[i].startColor = lines[i].endColor = page.Lines[i].Color;
            }
        }

        void Frame(float width, float height)
        {
            plate.localScale = new Vector3(width, height, 0.02f);
            rim.localPosition = new Vector3(0f, 0f, 0.006f);
            rim.localScale = new Vector3(width + 0.014f, height + 0.014f, 0.012f);
            title.transform.localPosition = new Vector3(0f, height / 2f - 0.04f, -0.015f);
            hint.transform.localPosition = new Vector3(0f, -height / 2f - 0.03f, -0.015f);
            bool canvas = Current.Canvas != null;
            for (int i = 0; i < texts.Length; i++) Switch(texts[i].gameObject, canvas && i < Current.Texts.Count);
            for (int i = 0; i < lines.Length; i++) Switch(lines[i].gameObject, canvas && i < Current.Lines.Count);
        }

        /// <param name="area">x is the left side, y is the middle.</param>
        void Show(Page page, Func<int, Rect> area)
        {
            if (page.Buttons.Count > buttons.Length) Debug.LogError($"Too many buttons on {page.Title}: {page.Buttons.Count}");
            for (int i = 0; i < buttons.Length; i++)
            {
                bool used = i < page.Buttons.Count;
                Switch(buttons[i].gameObject, used);
                if (!used) continue;
                Rect place = area(i);
                buttons[i].Place(new Vector3(place.x + place.width / 2f, place.y, -0.02f), place.width, place.height);
                buttons[i].Show(page.Buttons[i]);
            }
        }

        static void Switch(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }

        /// <summary>The next frame after a press shows the result.</summary>
        public void RefreshSoon() => refreshAt = 0f;
    }
}
