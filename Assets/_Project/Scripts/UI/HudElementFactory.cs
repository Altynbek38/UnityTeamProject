using UnityEngine;
using UnityEngine.UI;

namespace BushPilot.UI
{
    /// <summary>
    /// Reusable UI primitive factory for building aviation HUD canvases, gauge sprites, panels, and labels.
    /// </summary>
    public static class HudElementFactory
    {
        private static Sprite _whiteSprite;

        public static Font ResolveAviationFont()
        {
            return Font.CreateDynamicFontFromOSFont("Consolas", 16)
                   ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Sprite LoadCrispGaugeSprite(string name)
        {
            Texture2D tex = Resources.Load<Texture2D>($"HUDGauges/{name}");
            if (tex == null) return GetWhiteSprite();

            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Canvas CreateOverlayCanvas(Transform parent, string name, int sortingOrder)
        {
            GameObject canvasObj = new GameObject(name);
            canvasObj.transform.SetParent(parent, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static RectTransform CreateGaugeRoot(RectTransform parent, string name, Vector2 anchoredPos, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(size, size);
            return rt;
        }

        public static RectTransform CreateGaugeLayer(RectTransform parent, string name, Sprite sprite, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return rt;
        }

        public static RectTransform CreatePanel(
            RectTransform parent, string name, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, Color color, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return rt;
        }

        public static Text CreateLabel(
            RectTransform parent, Font font, string name, string text, int fontSize,
            FontStyle style, Color color, Vector2 pos, Vector2 size, TextAnchor align = TextAnchor.MiddleCenter)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text t = go.GetComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = align;
            t.color = color;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            Texture2D tex = new Texture2D(2, 2);
            tex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            tex.Apply();
            _whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }
    }
}
