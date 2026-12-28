using UnityEngine;
using UnityEngine.EventSystems;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Touch joystick for Android. Attach this to the joystick background Image.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour,
        IPointerDownHandler,
        IDragHandler,
        IPointerUpHandler
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField, Range(0.1f, 1f)] private float handleRange = 0.62f;

        public Vector2 Value { get; private set; }

        private void Awake()
        {
            if (background == null)
            {
                background = transform as RectTransform;
            }
        }

        public void SetHandle(RectTransform value)
        {
            handle = value;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (background == null)
            {
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    background,
                    eventData.position,
                    eventData.pressEventCamera,
                    out var localPoint))
            {
                return;
            }

            var half = background.rect.size * 0.5f;
            if (half.x <= 0f || half.y <= 0f)
            {
                return;
            }

            var normalized = new Vector2(localPoint.x / half.x, localPoint.y / half.y);
            Value = Vector2.ClampMagnitude(normalized, 1f);

            if (handle != null)
            {
                handle.anchoredPosition = Vector2.Scale(
                    Value,
                    half * handleRange);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            ResetValue();
        }

        private void OnDisable()
        {
            ResetValue();
        }

        private void ResetValue()
        {
            Value = Vector2.zero;
            if (handle != null)
            {
                handle.anchoredPosition = Vector2.zero;
            }
        }
    }
}