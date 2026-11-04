using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Utility {
    [CustomEditor(typeof(DataAsset), true)]
    public class DataAssetEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            SerializedProperty id = serializedObject.FindProperty("m_id");
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(id, new GUIContent("Guid"));

            string warning = DataAssetGuidCheck.Warning(target as DataAsset, id.stringValue);
            if (!string.IsNullOrEmpty(warning))
                EditorGUILayout.HelpBox(warning, MessageType.Warning);

            if (GUILayout.Button("Generate GUID")) {
                string path = AssetDatabase.GetAssetPath(target);
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid))
                    Debug.LogWarning("Save the asset before generating its GUID.", target);
                else
                    id.stringValue = guid;
            }

            DrawPropertiesExcluding(serializedObject, "m_Script", "m_id");
            serializedObject.ApplyModifiedProperties();
        }
    }

    public static class DataAssetGuidCheck {
        private static readonly List<DataAsset> s_empty = new();
        private static Dictionary<string, List<DataAsset>> s_shared = new();
        private static bool s_dirty = true;
        private static bool s_queued;

        [InitializeOnLoadMethod]
        private static void CheckAfterLoad() {
            EditorApplication.projectChanged += () => s_dirty = true;
            QueueCheck();
        }

        public static void QueueCheck() {
            s_dirty = true;
            if (s_queued)
                return;

            s_queued = true;
            EditorApplication.delayCall += () => {
                s_queued = false;
                CheckAll();
            };
        }

        public static string Warning(DataAsset _asset, string _guid) {
            if (_asset == null)
                return null;

            if (string.IsNullOrWhiteSpace(_guid))
                return "Guid is empty.";

            Rebuild();
            if (!s_shared.TryGetValue(_guid, out List<DataAsset> assets))
                return null;

            string others = Names(assets, _asset);
            return string.IsNullOrEmpty(others) ? null : "Guid is already used by " + others + ".";
        }

        private static void CheckAll() {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            Rebuild();

            for (int i = 0; i < s_empty.Count; i++)
                Debug.LogWarning($"DataAsset '{s_empty[i].name}' has an empty guid.", s_empty[i]);

            foreach (KeyValuePair<string, List<DataAsset>> pair in s_shared) {
                List<DataAsset> assets = pair.Value;
                if (assets.Count < 2)
                    continue;

                for (int i = 0; i < assets.Count; i++)
                    Debug.LogWarning($"DataAsset '{assets[i].name}' uses guid '{pair.Key}', also used by {Names(assets, assets[i])}.", assets[i]);
            }
        }

        private static void Rebuild() {
            if (!s_dirty)
                return;

            s_dirty = false;
            s_empty.Clear();
            s_shared = new Dictionary<string, List<DataAsset>>();

            string[] ids = AssetDatabase.FindAssets("t:DataAsset");
            for (int i = 0; i < ids.Length; i++) {
                DataAsset asset = AssetDatabase.LoadAssetAtPath<DataAsset>(AssetDatabase.GUIDToAssetPath(ids[i]));
                if (asset == null)
                    continue;

                if (string.IsNullOrWhiteSpace(asset.guid)) {
                    s_empty.Add(asset);
                    continue;
                }

                if (!s_shared.TryGetValue(asset.guid, out List<DataAsset> group)) {
                    group = new List<DataAsset>();
                    s_shared.Add(asset.guid, group);
                }

                group.Add(asset);
            }
        }

        private static string Names(List<DataAsset> _assets, DataAsset _except) {
            string names = "";
            for (int i = 0; i < _assets.Count; i++) {
                if (_assets[i] == _except)
                    continue;

                if (names.Length > 0)
                    names += ", ";

                names += _assets[i].name;
            }

            return names;
        }
    }

    public class DataAssetGuidPostprocessor : AssetPostprocessor {
        private static void OnPostprocessAllAssets(string[] _imported, string[] _deleted, string[] _moved, string[] _movedFrom) {
            for (int i = 0; i < _imported.Length; i++) {
                System.Type type = AssetDatabase.GetMainAssetTypeAtPath(_imported[i]);
                if (type == null || !typeof(DataAsset).IsAssignableFrom(type))
                    continue;

                DataAssetGuidCheck.QueueCheck();
                return;
            }
        }
    }
}
