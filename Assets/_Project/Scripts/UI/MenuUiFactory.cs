using System;
using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// High-DPI aviation UI factory using 2x oversampled typography (razor-sharp on all displays)
    /// and 4x-supersampled HD MenuUI sprites (logo & sectional topo map).
    /// </summary>
    public static class MenuUiFactory
    {
        public static readonly Color GlassDark = new Color(0.05f, 0.07f, 0.10f, 0.86f);
        public static readonly Color CardBg = new Color(0.09f, 0.12f, 0.17f, 0.90f);
        public static readonly Color CardSelected = new Color(0.24f, 0.17f, 0.08f, 0.96f);
        public static readonly Color Gold = new Color(0.95f, 0.68f, 0.20f, 1f);
        public static readonly Color GoldHover = new Color(1f, 0.78f, 0.34f, 1f);
        public static readonly Color Cream = new Color(0.96f, 0.95f, 0.92f, 1f);
        public static readonly Color Muted = new Color(0.68f, 0.75f, 0.82f, 1f);
        public static readonly Color Green = new Color(0.32f, 0.90f, 0.50f, 1f);
        public static readonly Color DarkText = new Color(0.07f, 0.08f, 0.10f, 1f);
        public static readonly Color Scrim = new Color(0.03f, 0.04f, 0.07f, 0.65f);

        private static Font _crispFont;

        public static Font GetCrispFont()
        {
            if (_crispFont != null) return _crispFont;
            _crispFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Bahnschrift", "Segoe UI", "Arial" }, 32)
                         ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return _crispFont;
        }

        public static Sprite LoadMenuSprite(string name)
        {
            Texture2D tex = Resources.Load<Texture2D>($"MenuUI/{name}");
            if (tex == null) return HudElementFactory.GetWhiteSprite();
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        public static GameObject CreatePanel(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            return go;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void CreateSpriteRect(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        /// <summary>
        /// Renders text at 2x font size inside a 0.5x scaled RectTransform so glyphs stay razor-sharp without blur.
        /// </summary>
        public static Text CreateCrispText(
            Transform parent, string name, string content, int logicalSize, Color color,
            Vector2 anchor, Vector2 pos, Vector2 logicalDims, FontStyle style = FontStyle.Normal,
            TextAnchor align = TextAnchor.MiddleLeft, bool dropShadow = true)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = logicalDims * 2f;
            rt.localScale = new Vector3(0.5f, 0.5f, 1f);

            Text txt = go.GetComponent<Text>();
            txt.font = GetCrispFont();
            txt.text = content;
            txt.fontSize = logicalSize * 2;
            txt.color = color;
            txt.alignment = align;
            txt.fontStyle = style;
            txt.supportRichText = true;
            txt.raycastTarget = false;

            if (dropShadow)
            {
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
                sh.effectDistance = new Vector2(2f, -2f);
            }
            return txt;
        }

        public static Button CreateButton(
            Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size,
            bool primary, Action onClick, int fontSize = 18, TextAnchor align = TextAnchor.MiddleCenter, Color? bgOverride = null)
        {
            Color bg = bgOverride ?? (primary ? Gold : CardBg);
            GameObject obj = CreatePanel("Btn_" + label, parent, bg);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Outline border = obj.AddComponent<Outline>();
            border.effectColor = primary ? new Color(1f, 0.85f, 0.45f, 0.6f) : new Color(1f, 1f, 1f, 0.14f);
            border.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = obj.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = primary ? GoldHover : new Color(1.22f, 1.25f, 1.32f, 1f);
            cb.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;
            btn.targetGraphic = obj.GetComponent<Image>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateCrispText(obj.transform, "Lbl", label, fontSize, primary ? DarkText : Cream,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x - 28f, size.y - 6f),
                FontStyle.Bold, align, !primary);
            return btn;
        }
    }
}
