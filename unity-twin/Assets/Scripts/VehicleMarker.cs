using UnityEngine;

/// <summary>차량 마커. 수신 좌표로 부드럽게 이동하고 VIN 라벨을 표시한다.</summary>
public class VehicleMarker : MonoBehaviour
{
    public float speed = 5f;
    public TextMesh label;

    private Vector3 target;

    private void Awake() => target = transform.localPosition;

    public void SetLabel(string text)
    {
        if (label != null) label.text = text;
    }

    public void MoveTo(Vector3 position) => target = position;

    private void Update()
    {
        transform.localPosition = Vector3.Lerp(transform.localPosition, target, Time.deltaTime * speed);
    }
}
