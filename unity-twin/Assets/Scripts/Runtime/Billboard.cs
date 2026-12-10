using UnityEngine;

namespace SmartFactory.Twin
{
    /// <summary>라벨이 항상 카메라를 향하게 한다.</summary>
    public sealed class Billboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
