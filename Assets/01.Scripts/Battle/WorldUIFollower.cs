using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[DefaultExecutionOrder(100)]
public sealed class WorldUIFollower : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Camera targetCamera;

    private void LateUpdate()
    {
        if (!target || !targetCamera) return;

        transform.SetPositionAndRotation(target.position, targetCamera.transform.rotation);
    }
}
