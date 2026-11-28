using UnityEngine;
using UnityEngine.EventSystems;

namespace CustomCharacters
{
    /// <summary>
    /// Прокрутка сетки персонажей: колесо мыши над сеткой и перетаскивание ползунка.
    /// Своя, а не ScrollRect: так поведение полностью предсказуемо.
    /// </summary>
    internal class GridScroller : MonoBehaviour
    {
        public RectTransform viewport, content, track, handle;
        public float step = 100f;

        private float target, current;

        private float MaxScroll => Mathf.Max(0f, content.rect.height - viewport.rect.height);

        private Camera Cam
        {
            get
            {
                var canvas = viewport.GetComponentInParent<Canvas>();
                canvas = canvas != null ? canvas.rootCanvas : null;
                return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            }
        }

        private void Update()
        {
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && RectTransformUtility.RectangleContainsScreenPoint(viewport, Input.mousePosition, Cam))
                target -= wheel * step;
            target = Mathf.Clamp(target, 0f, MaxScroll);
            current = Mathf.Lerp(current, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
            if (Mathf.Abs(current - target) < 0.5f) current = target;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, current);
            UpdateHandle();
        }

        private void UpdateHandle()
        {
            if (track == null || handle == null) return;
            float trackH = track.rect.height;
            float frac = Mathf.Clamp01(viewport.rect.height / Mathf.Max(1f, content.rect.height));
            float h = Mathf.Max(trackH * frac, 24f);
            float t = MaxScroll > 0f ? current / MaxScroll : 0f;
            handle.sizeDelta = new Vector2(0f, h);
            handle.anchoredPosition = new Vector2(0f, -(trackH - h) * t);
        }

        /// <summary>Перетаскивание ползунка: смещение мыши по экрану -> прокрутка.</summary>
        public void DragBy(float screenDeltaY)
        {
            if (track == null) return;
            var c = new Vector3[4];
            track.GetWorldCorners(c);
            Camera cam = Cam;
            float trackScreenH = Mathf.Abs(RectTransformUtility.WorldToScreenPoint(cam, c[1]).y - RectTransformUtility.WorldToScreenPoint(cam, c[0]).y);
            float frac = Mathf.Clamp01(viewport.rect.height / Mathf.Max(1f, content.rect.height));
            float free = trackScreenH * (1f - frac);
            if (free <= 1f) return;
            target = Mathf.Clamp(target - screenDeltaY / free * MaxScroll, 0f, MaxScroll);
            current = target;
        }
    }

    internal class GridScrollHandle : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        public GridScroller scroller;
        public void OnBeginDrag(PointerEventData e) { }
        public void OnDrag(PointerEventData e) => scroller?.DragBy(e.delta.y);
    }
}
