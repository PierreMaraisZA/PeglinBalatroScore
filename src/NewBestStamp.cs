using TMPro;
using UnityEngine;

namespace PeglinBalatroScore
{
    /// <summary>
    /// A gold "NEW BEST!" sticker slapped on the result's top corner when a shot beats the run's best. Smaller and
    /// calmer than the OVERKILL stamp: it slams in, then gently pulses while the total is on show.
    /// </summary>
    internal class NewBestStamp
    {
        private const string Word = "NEW BEST!";
        private const float StampTime = 0.16f;
        private const float StampFromScale = 2.2f;
        private const float RestAngle = 7f;

        private static readonly Color32 Gold = new Color32(255, 214, 72, 255);
        private static readonly Color32 GoldDeep = new Color32(232, 150, 30, 255);

        private readonly RectTransform _rect;
        private readonly CanvasGroup _group;
        private readonly TextMeshProUGUI _text;
        private readonly TextMeshProUGUI _shadow;
        private float _age = -1f;

        public bool Showing => _age >= 0f;

        public NewBestStamp(Transform parent)
        {
            _rect = ScoreBox.NewRect("NewBest", parent);
            _group = _rect.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _shadow = NewText("Shadow", ScoreColours.Outline);
            _shadow.rectTransform.anchoredPosition = new Vector2(3f, -3f);
            _text = NewText("Text", Gold);
            _text.enableVertexGradient = true;
            _text.colorGradient = new VertexGradient(Gold, Gold, GoldDeep, GoldDeep);
            Hide();
        }

        public void Layout(Vector2 position, Vector2 size)
        {
            _rect.anchoredPosition = position;
            _rect.sizeDelta = size;
        }

        public void SetFont(TMP_FontAsset font)
        {
            if (font != null)
            {
                _text.font = font;
                _shadow.font = font;
            }
        }

        public void Show()
        {
            if (Showing)
            {
                return;
            }
            _age = 0f;
            _group.alpha = 1f;
        }

        public void SetAlpha(float alpha)
        {
            if (Showing)
            {
                _group.alpha = alpha;
            }
        }

        public void Hide()
        {
            _age = -1f;
            _group.alpha = 0f;
        }

        public void Tick(float deltaTime, float time)
        {
            if (!Showing)
            {
                return;
            }
            _age += deltaTime;
            float t = Mathf.Clamp01(_age / StampTime);
            float scale = Mathf.Lerp(StampFromScale, 1f, 1f - (1f - t) * (1f - t));
            if (t >= 1f)
            {
                scale *= 1f + 0.05f * Mathf.Sin(time * 6f);
            }
            _rect.localScale = Vector3.one * scale;
            _rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(RestAngle + 14f, RestAngle, t));
        }

        private TextMeshProUGUI NewText(string name, Color colour)
        {
            RectTransform rect = ScoreBox.NewRect(name, _rect);
            ScoreBox.Stretch(rect);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = Word;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMax = 60f;
            text.fontSizeMin = 12f;
            text.color = colour;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
