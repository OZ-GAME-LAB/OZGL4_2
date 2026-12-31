using UnityEngine;

// Attach to WingRoot. The two pivot objects should be direct children.
[DisallowMultipleComponent]
public sealed class CielWingMotion : MonoBehaviour
{
    [SerializeField] Transform leftPivot;
    [SerializeField] Transform rightPivot;
    [SerializeField, Range(0f, 20f)] float amplitude = 7f;
    [SerializeField, Min(0.2f)] float cycleSeconds = 2.4f;

    Quaternion leftRest, rightRest;
    float phase;
    bool ready;

    void Awake()
    {
        if (!leftPivot) leftPivot = transform.Find("Wing_L");
        if (!rightPivot) rightPivot = transform.Find("Wing_R");
        if (!leftPivot || !rightPivot || leftPivot == rightPivot)
        {
            Debug.LogWarning("CielWingMotion requires Wing_L and Wing_R under WingRoot.", this);
            enabled = false;
            return;
        }

        leftRest = leftPivot.localRotation;
        rightRest = rightPivot.localRotation;
        ready = true;
    }

    void LateUpdate()
    {
        if (!ready || !leftPivot || !rightPivot) return;
        phase = Mathf.Repeat(phase + Time.deltaTime / Mathf.Max(0.2f, cycleSeconds), 1f);
        float angle = amplitude * Mathf.Sin(phase * 2f * Mathf.PI);
        leftPivot.localRotation = Quaternion.AngleAxis(-angle, Vector3.up) * leftRest;
        rightPivot.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * rightRest;
    }

    void OnDisable()
    {
        if (!ready) return;
        phase = 0f;
        if (leftPivot) leftPivot.localRotation = leftRest;
        if (rightPivot) rightPivot.localRotation = rightRest;
    }
}
