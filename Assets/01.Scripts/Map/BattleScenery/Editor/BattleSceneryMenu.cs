using UnityEditor;
using UnityEngine;

namespace GameLab.Scenery.Editor
{
    internal static class BattleSceneryMenu
    {
        const string Apply = "GameLab/전투 맵/환경 적용";
        const string Restore = "GameLab/전투 맵/원본으로 복원";

        [MenuItem(Apply, false, 110)]
        static void On() => Select(true);

        [MenuItem(Restore, false, 111)]
        static void Off() => Select(false);

        [MenuItem(Apply, true)]
        static bool ValidateOn() => Available(true);

        [MenuItem(Restore, true)]
        static bool ValidateOff() => Available(false);

        static bool Available(bool value)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return false;
            var settings = Resources.Load<BattleScenerySettings>(BattleScenerySettings.Resource);
            Menu.SetChecked(value ? Apply : Restore, settings && settings.useScenery == value);
            return settings && settings.useScenery != value;
        }

        static void Select(bool value)
        {
            if (!Available(value)) return;
            var settings = Resources.Load<BattleScenerySettings>(BattleScenerySettings.Resource);
            Undo.RecordObject(settings, value ? "전투 맵 환경 적용" : "전투 맵 원본 복원");
            settings.useScenery = value;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }
    }
}
