using UnityEngine;

/// <summary>
/// 월드 공간 UI 를 대상 위치에 붙이고 항상 카메라를 바라보게 한다.
/// 체력바처럼 3D 오브젝트 머리 위에 띄우는 UI 에 쓴다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
[DefaultExecutionOrder(100)]
public sealed class WorldUIFollower : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Camera targetCamera;

    /// <summary>따라갈 대상을 바꾼다. 실행 중에 생성한 오브젝트에 UI 를 붙일 때 쓴다.</summary>
    public void SetTarget(Transform newTarget) => target = newTarget;

    /// <summary>UI 가 바라볼 카메라를 바꾼다.</summary>
    public void SetCamera(Camera newCamera) => targetCamera = newCamera;

    private void LateUpdate()
    {
        if (!target || !targetCamera) return;

        transform.SetPositionAndRotation(target.position, targetCamera.transform.rotation);
    }
}
