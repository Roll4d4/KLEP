using Roll4d4.Klep.Unity;
using UnityEditor;
using UnityEngine;

namespace Roll4d4.Klep.Unity.Editor
{
    /// <summary>
    /// Keeps symbolic identity tied to Unity's stable asset GUID. Duplicating a
    /// Key asset therefore creates a new Key identity instead of copying one.
    /// </summary>
    [CustomEditor(typeof(KLEPKeyAsset))]
    public sealed class KLEPKeyAssetEditor : UnityEditor.Editor
    {
        private SerializedProperty stableId;

        private void OnEnable()
        {
            KLEPKeyAssetIdentity.Synchronize((KLEPKeyAsset)target);
            stableId = serializedObject.FindProperty(KLEPKeyAssetIdentity.StableIdField);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(stableId, new GUIContent("Stable ID"));
            }

            DrawPropertiesExcluding(serializedObject, "m_Script", KLEPKeyAssetIdentity.StableIdField);
            serializedObject.ApplyModifiedProperties();
        }
    }

    internal static class KLEPKeyAssetIdentity
    {
        internal const string StableIdField = "stableId";

        internal static bool Synchronize(KLEPKeyAsset asset)
        {
            if (asset == null)
            {
                return false;
            }

            string path = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }

            string assetGuid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(assetGuid))
            {
                return false;
            }

            var serializedAsset = new SerializedObject(asset);
            SerializedProperty stableId = serializedAsset.FindProperty(StableIdField);
            if (stableId == null)
            {
                throw new MissingReferenceException(
                    $"KLEPKeyAsset no longer contains its '{StableIdField}' field.");
            }

            if (stableId.stringValue == assetGuid)
            {
                return false;
            }

            stableId.stringValue = assetGuid;
            serializedAsset.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return true;
        }
    }

    public sealed class KLEPKeyAssetIdentityPostprocessor : AssetPostprocessor
    {
        private static bool saveScheduled;

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            bool changed = Synchronize(importedAssets);
            changed |= Synchronize(movedAssets);

            if (changed && !saveScheduled)
            {
                saveScheduled = true;
                EditorApplication.delayCall += SaveChangedIdentities;
            }
        }

        private static bool Synchronize(string[] assetPaths)
        {
            bool changed = false;
            foreach (string path in assetPaths)
            {
                KLEPKeyAsset key = AssetDatabase.LoadAssetAtPath<KLEPKeyAsset>(path);
                changed |= KLEPKeyAssetIdentity.Synchronize(key);
            }

            return changed;
        }

        private static void SaveChangedIdentities()
        {
            saveScheduled = false;
            AssetDatabase.SaveAssets();
        }
    }
}
