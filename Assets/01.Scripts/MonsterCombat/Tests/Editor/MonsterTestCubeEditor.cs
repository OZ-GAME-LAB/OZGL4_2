using System.Linq;
using OZGL4.Monsters;
using UnityEditor;
using UnityEngine;

namespace OZGL4.MonsterTest.Editor
{
    [CustomEditor(typeof(MonsterTestCube)), CanEditMultipleObjects]
    internal sealed class MonsterTestCubeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "kind", "maxHp", "attackDamage");
            serializedObject.ApplyModifiedProperties();

            MonsterUnit[] units = targets.Select(FindUnit).ToArray();
            EditorGUILayout.Space();
            if (units.All(unit => unit == null))
            {
                EditorGUILayout.LabelField("Legacy Cube Stats", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(serializedObject.FindProperty("kind"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("maxHp"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("attackDamage"));
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (units.Any(unit => unit == null))
            {
                EditorGUILayout.HelpBox("Select monsters that use the same stats source to inspect them together.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Stats from Monster Unit", EditorStyles.boldLabel);
            using var unitStats = new SerializedObject(units);
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(unitStats.FindProperty("type"));
                EditorGUILayout.PropertyField(unitStats.FindProperty("maxHp"));
                EditorGUILayout.PropertyField(unitStats.FindProperty("attackDamage"));
            }
        }

        private static MonsterUnit FindUnit(Object targetObject)
        {
            var cube = (MonsterTestCube)targetObject;
            using var cubeProperties = new SerializedObject(cube);
            var assigned = (MonsterUnit)cubeProperties.FindProperty("unit").objectReferenceValue;
            return assigned != null ? assigned : cube.GetComponent<MonsterUnit>();
        }
    }
}
