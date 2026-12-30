#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class PlayerHeightTool
{
    private const float TargetHeight = 1.7f;

    [MenuItem("Tools/Player/선택한 캐릭터 키 재기")]
    private static void LogSelectedHeight()
    {
        GameObject selected = Selection.activeGameObject;

        if (selected == null)
        {
            Debug.LogWarning("캐릭터를 먼저 선택하세요.");
            return;
        }

        if (TryMeasureHeight(selected, out float height) == false)
        {
            Debug.LogWarning("Renderer 가 없어 키를 잴 수 없습니다.", selected);
            return;
        }

        Debug.Log(selected.name + " 키: " + height.ToString("0.00") + "m (루트 크기 " + selected.transform.localScale.y.ToString("0.###") + ")", selected);
    }

    [MenuItem("Tools/Player/선택한 캐릭터 키 맞추기 (1.7m)")]
    private static void FitSelectedHeight()
    {
        GameObject selected = Selection.activeGameObject;

        if (selected == null)
        {
            Debug.LogWarning("캐릭터를 먼저 선택하세요.");
            return;
        }

        if (TryMeasureHeight(selected, out float height) == false || height <= 0.01f)
        {
            Debug.LogWarning("Renderer 가 없어 키를 잴 수 없습니다.", selected);
            return;
        }

        float ratio = TargetHeight / height;
        Transform root = selected.transform;
        Undo.RecordObject(root, "Fit Player Height");
        root.localScale = root.localScale * ratio;
        EditorUtility.SetDirty(root);
        Debug.Log(selected.name + " 키 " + height.ToString("0.00") + "m → " + TargetHeight + "m (크기 x" + ratio.ToString("0.###") + ")", selected);
    }

    private static bool TryMeasureHeight(GameObject target, out float height)
    {
        height = 0f;
        Renderer[] rendererArray = target.GetComponentsInChildren<Renderer>(false);
        bool hasBounds = false;
        Bounds bounds = default;

        foreach (Renderer renderer in rendererArray)
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
            {
                continue;
            }

            if (hasBounds == false)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        if (hasBounds == false)
        {
            return false;
        }

        height = bounds.size.y;
        return true;
    }
}
#endif
