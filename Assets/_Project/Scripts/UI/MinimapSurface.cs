using UnityEngine;
using UnityEngine.EventSystems;

namespace GameTycoon.UI
{
/// <summary>Permukaan ketuk/seret pada area minimap.</summary>
public class MinimapSurface : MonoBehaviour, IPointerClickHandler,
    IPointerDownHandler, IBeginDragHandler, IDragHandler,
    IEndDragHandler
{
    public MinimapUI Owner;
    float _dragDistance;

    Vector2 ToNormalized(PointerEventData eventData)
    {
        var rect = (RectTransform)transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            rect, eventData.position, eventData.pressEventCamera,
            out Vector2 local);
        // Jepit 0..1: seretan keluar minimap tetap di tepi
        // peta 1200, tidak melompat keluar batas.
        return new Vector2(
            Mathf.Clamp01(local.x / rect.rect.width + 0.5f),
            Mathf.Clamp01(local.y / rect.rect.height + 0.5f));
    }

    // Sentuhan baru: jarak seret lama tidak boleh membatalkan
    // ketukan berikutnya.
    public void OnPointerDown(PointerEventData eventData) =>
        _dragDistance = 0f;

    public void OnBeginDrag(PointerEventData eventData) =>
        _dragDistance = 0f;

    public void OnEndDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        _dragDistance += eventData.delta.magnitude;
        if (Owner != null) Owner.HandleDragNormalized(
            ToNormalized(eventData));
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        // Klik sesudah seretan panjang bukan ketukan lompat.
        if (_dragDistance > 8f) return;
        if (Owner != null) Owner.HandleTapNormalized(
            ToNormalized(eventData));
    }
}
}
