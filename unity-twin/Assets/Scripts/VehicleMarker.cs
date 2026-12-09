using UnityEngine;

/// <summary>차량 마커. 수신 좌표로 부드럽게 이동하고 VIN 라벨을 표시한다. 검사 NG(수리 대기) 차량은 빨간색.</summary>
public class VehicleMarker : MonoBehaviour
{
    public float speed = 5f;
    public TextMesh label;
    public Color normalColor = new(0.08f, 0.4f, 0.75f);
    public Color defectColor = new(0.78f, 0.16f, 0.16f);

    private Vector3 target;
    private Renderer body;

    private void Awake()
    {
        target = transform.localPosition;
        body = GetComponentInChildren<Renderer>();
        SetDefect(false);
    }

    public void SetDefect(bool defect)
    {
        if (body != null) body.material.color = defect ? defectColor : normalColor;
    }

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
