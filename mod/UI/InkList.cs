using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TheLongingDecrypted.UI
{
    /// <summary>One entry of an <see cref="InkList"/>.</summary>
    internal sealed class InkLine
    {
        public string Text;
        public bool Heading;
        public bool Chosen;
        public Action Clicked;
    }

    /// <summary>A dark board of written lines that scrolls. Only the lines in view exist as objects.</summary>
    internal sealed class InkList : MonoBehaviour, IScrollHandler, IPointerDownHandler, IDragHandler
    {
        private const float Pad = 18f;
        private const float Gap = 7f;
        private const float BarWidth = 8f;
        private const float WheelStep = 90f;
        private const float TextSize = 22f;
        private const float HeadingSize = 25f;
        private static readonly Color TextColor = new Color32(0xCD, 0xB3, 0xA4, 0xFF);
        private static readonly Color HoverColor = new Color(0.74f, 0.54f, 0.46f, 0.14f);
        private static readonly Color ChosenColor = new Color(0.74f, 0.54f, 0.46f, 0.30f);

        private sealed class Row
        {
            public RectTransform Rect;
            public Image Shade;
            public Text Words;
            public NativeButton Button;
            public InkLine Line;
            public bool Hovered;
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<float> _tops = new List<float>();
        private readonly Dictionary<string, float> _heights = new Dictionary<string, float>();
        private IList<InkLine> _lines = new InkLine[0];
        private RectTransform _view;
        private RectTransform _bar;
        private Text _ruler;
        private float _width;
        private float _height;
        private float _total;
        private float _offset;

        public static InkList Create(Transform parent, float x, float y, float width, float height)
        {
            var board = NativeUi.Image("Board", parent, NativeUi.DarkPlank(), true);
            NativeUi.Place(board.rectTransform, x, y, width, height);
            var list = board.gameObject.AddComponent<InkList>();
            list._width = width - Pad * 2f - BarWidth - 6f;
            list._height = height - Pad * 2f;
            list._view = NativeUi.Place(NativeUi.Rect("View", board.transform), Pad, Pad, list._width, list._height);
            list._view.gameObject.AddComponent<RectMask2D>();
            list._ruler = NativeUi.Handwriting("Ruler", list._view, TextSize, Color.clear);
            var bar = NativeUi.Image("Bar", board.transform, FrameHud.SolidSprite());
            bar.color = NativeUi.Muted;
            list._bar = bar.rectTransform;
            return list;
        }

        private bool AtEnd => _offset >= Limit - 2f;
        private float Limit => Mathf.Max(0f, _total - _height);

        /// <summary>Replaces the lines. A list that follows its end stays there, unless it was scrolled back.</summary>
        public void Show(IList<InkLine> lines, bool follow = false)
        {
            bool stay = follow && (AtEnd || _lines.Count == 0);
            _lines = lines;
            _tops.Clear();
            if (_heights.Count > 1500)
            {
                _heights.Clear();
            }
            float y = 0f;
            foreach (var line in lines)
            {
                if (line.Heading && y > 0f)
                {
                    y += Gap * 2f;
                }
                _tops.Add(y);
                y += HeightOf(line) + Gap;
            }
            _total = y;
            _offset = stay ? Limit : Mathf.Clamp(_offset, 0f, Limit);
            Arrange();
        }

        public void ToTop()
        {
            _offset = 0f;
            Arrange();
        }

        private float HeightOf(InkLine line)
        {
            string key = (line.Heading ? "#" : " ") + line.Text;
            if (!_heights.TryGetValue(key, out float height))
            {
                _ruler.fontSize = Mathf.RoundToInt(line.Heading ? HeadingSize : TextSize);
                height = _heights[key] = NativeUi.HeightOf(_ruler, line.Text, _width - 12f) + 2f;
            }
            return height;
        }

        private void Arrange()
        {
            int used = 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                float top = _tops[i] - _offset, height = HeightOf(_lines[i]);
                if (top + height < 0f)
                {
                    continue;
                }
                if (top > _height)
                {
                    break;
                }
                if (used == _rows.Count)
                {
                    _rows.Add(AddRow());
                }
                Fill(_rows[used++], _lines[i], top, height);
            }
            for (int i = used; i < _rows.Count; i++)
            {
                _rows[i].Line = null;
                _rows[i].Rect.gameObject.SetActive(false);
            }

            _bar.gameObject.SetActive(Limit > 0f);
            if (Limit > 0f)
            {
                float thumb = Mathf.Max(30f, _height * _height / _total);
                NativeUi.Place(_bar, Pad + _width + 6f, Pad + (_height - thumb) * (_offset / Limit), BarWidth, thumb);
            }
        }

        private Row AddRow()
        {
            var row = new Row { Shade = NativeUi.Image("Row", _view, FrameHud.SolidSprite()) };
            row.Rect = row.Shade.rectTransform;
            row.Words = NativeUi.Handwriting("Words", row.Rect, TextSize, TextColor);
            row.Button = row.Rect.gameObject.AddComponent<NativeButton>();
            row.Button.Entered = () => Hover(row, true);
            row.Button.Exited = () => Hover(row, false);
            return row;
        }

        private static void Hover(Row row, bool hovered)
        {
            row.Hovered = hovered;
            Tint(row);
        }

        private static void Tint(Row row)
        {
            row.Shade.color = row.Line == null ? Color.clear
                : row.Line.Chosen ? ChosenColor
                : row.Hovered && row.Line.Clicked != null ? HoverColor : Color.clear;
        }

        private void Fill(Row row, InkLine line, float top, float height)
        {
            row.Line = line;
            row.Rect.gameObject.SetActive(true);
            NativeUi.Place(row.Rect, 0f, top, _width, height);
            NativeUi.Place(row.Words.rectTransform, 6f, 0f, _width - 12f, height);
            row.Words.text = line.Text;
            row.Words.fontSize = Mathf.RoundToInt(line.Heading ? HeadingSize : TextSize);
            row.Words.color = line.Heading ? NativeUi.Accent : TextColor;
            row.Button.Clicked = line.Clicked;
            row.Shade.raycastTarget = line.Clicked != null;
            Tint(row);
        }

        // ---- scrolling ------------------------------------------------------------------------------------------------

        private void ScrollTo(float offset)
        {
            _offset = Mathf.Clamp(offset, 0f, Limit);
            Arrange();
        }

        public void OnScroll(PointerEventData eventData) => ScrollTo(_offset - eventData.scrollDelta.y * WheelStep);

        public void OnPointerDown(PointerEventData eventData) => OnDrag(eventData);

        /// <summary>The bar at the right edge can be dragged.</summary>
        public void OnDrag(PointerEventData eventData)
        {
            var board = (RectTransform)transform;
            if (Limit <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(board, eventData.position, eventData.pressEventCamera, out var point)
                || !RectTransformUtility.ScreenPointToLocalPointInRectangle(board, eventData.pressPosition, eventData.pressEventCamera, out var pressed)
                || pressed.x < board.rect.xMax - Pad - BarWidth - 8f)
            {
                return;
            }
            ScrollTo((board.rect.yMax - Pad - point.y) / _height * Limit);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.PageUp))
            {
                ScrollTo(_offset - _height * 0.8f);
            }
            else if (Input.GetKeyDown(KeyCode.PageDown))
            {
                ScrollTo(_offset + _height * 0.8f);
            }
        }
    }
}
