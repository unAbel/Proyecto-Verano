using UnityEngine;
using UnityEngine.UI;

namespace ChainFall.Features.Puzzle.Presentation
{
    internal static class PieceBadge
    {
        public static Text Create(RectTransform parent, string name, Vector2 min, Vector2 max, string caption)
        {
            var badge = Rect(parent, name, min, max).gameObject.AddComponent<Text>();
            badge.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            badge.text = caption;
            badge.alignment = TextAnchor.MiddleCenter;
            badge.fontStyle = FontStyle.Bold;
            badge.fontSize = 48;
            badge.resizeTextForBestFit = true;
            badge.resizeTextMinSize = 8;
            badge.resizeTextMaxSize = 64;
            badge.raycastTarget = false;
            return badge;
        }

        public static Text CreateLock(RectTransform parent, Vector2 min, Vector2 max, Color accent)
        {
            var root = Rect(parent, "Padlock", min, max);
            Bar(root, "ShackleTop", new Vector2(.32f,.83f), new Vector2(.68f,.98f), accent);
            Bar(root, "ShackleLeft", new Vector2(.27f,.5f), new Vector2(.41f,.88f), accent);
            Bar(root, "ShackleRight", new Vector2(.59f,.5f), new Vector2(.73f,.88f), accent);
            Bar(root, "LockFace", new Vector2(.15f,.03f), new Vector2(.85f,.60f), accent);
            var count = Create(root, "Remaining", new Vector2(.20f,.04f), new Vector2(.80f,.57f), "");
            count.color = new Color(.12f,.09f,.15f);
            return count;
        }

        public static Image Bar(RectTransform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var image = Rect(parent, name, min, max).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Rect(RectTransform parent, string name, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
