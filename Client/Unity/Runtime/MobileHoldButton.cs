using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace IranLifeOnline.UnityClient
{
    /// <summary>
    /// Converts a UI pointer press into a held boolean state.
    /// It also releases safely when the pointer leaves the button or the object is disabled.
    /// </summary>
    public sealed class MobileHoldButton : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerExitHandler
    {
        private Action<bool> stateChanged;
        private bool isHeld;

        public void Initialize(Action<bool> callback)
        {
            stateChanged = callback;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            SetHeld(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetHeld(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHeld(false);
        }

        private void OnDisable()
        {
            SetHeld(false);
        }

        private void SetHeld(bool value)
        {
            if (isHeld == value)
            {
                return;
            }

            isHeld = value;
            stateChanged?.Invoke(isHeld);
        }
    }
}