using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Bao khi chuot re vao / ra khoi mot o UI (vd de phong to nhe icon).</summary>
public class HoverNotifier : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public Action<bool> Changed;

    public void OnPointerEnter(PointerEventData eventData) => Changed?.Invoke(true);

    public void OnPointerExit(PointerEventData eventData) => Changed?.Invoke(false);
}
