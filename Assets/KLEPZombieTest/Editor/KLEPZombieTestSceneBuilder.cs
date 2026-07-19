using System;
using System.Collections.Generic;
using Roll4d4.Klep.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Roll4d4.Klep.ZombieTest.Editor
{
    /// <summary>
    /// Recreates only the dedicated KLEP zombie demo assets. SampleScene and
    /// unrelated project content are never touched.
    /// </summary>
    public static class KLEPZombieTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/KLEPZombieTest.unity";
        private const string KeyFolder =
            "Assets/KLEPZombieTest/Resources/KLEPZombieTest/Keys";

        [MenuItem("KLEP/Open Zombie Test Scene")]
        public static void OpenScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                RebuildScene();
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("KLEP/Rebuild Zombie Test Scene")]
        public static void RebuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureKeyFolder();
            EnsureLayer("KLEPGround");
            EnsureLayer("KLEPEntity");
            EnsureKey(
                "Ground",
                "The agent ground probe found supporting terrain this Tick.");
            EnsureKey(
                "EnemyDetected",
                "One sampled hostile entity with stable handle and spatial data.");
            EnsureKey(
                "MoveTarget",
                "The nearest hostile outside attack range.");
            EnsureKey(
                "AttackTarget",
                "The nearest hostile inside attack range.");
            EnsureKey(
                "EdgeDanger",
                "The fixed-order ground ring found missing support and copied its inward avoidance direction.");
            EnsureKey(
                "WanderDirection",
                "The deterministic wander router selected this local heading for the current Tick.");
            EnsureKey(
                "W_Hold",
                "The target's W key is held for this Tick.");
            EnsureKey(
                "A_Hold",
                "The target's A key is held for this Tick.");
            EnsureKey(
                "S_Hold",
                "The target's S key is held for this Tick.");
            EnsureKey(
                "D_Hold",
                "The target's D key is held for this Tick.");
            EnsureKey(
                "MouseAim",
                "The finite world-space mouse aim point sampled for this Tick.");

            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                NewSceneMode.Single);
            var root = new GameObject("KLEP Zombie Test Bootstrap");
            root.AddComponent<KLEPZombieTestBootstrap>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureBuildScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeGameObject = root;
            Debug.Log($"Rebuilt deterministic KLEP zombie test at '{ScenePath}'.");
        }

        private static void EnsureLayer(string layerName)
        {
            if (LayerMask.NameToLayer(layerName) >= 0)
            {
                return;
            }

            UnityEngine.Object tagManager =
                AssetDatabase.LoadAllAssetsAtPath(
                    "ProjectSettings/TagManager.asset")[0];
            var serialized = new SerializedObject(tagManager);
            SerializedProperty layers = serialized.FindProperty("layers");
            for (int index = 8; index < 32; index++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(index);
                if (string.IsNullOrEmpty(layer.stringValue))
                {
                    layer.stringValue = layerName;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }

            throw new InvalidOperationException(
                $"No free Unity user layer remains for '{layerName}'.");
        }

        private static void EnsureKey(string name, string description)
        {
            string path = $"{KeyFolder}/{name}.asset";
            KLEPKeyAsset key = AssetDatabase.LoadAssetAtPath<KLEPKeyAsset>(path);
            if (key == null)
            {
                key = ScriptableObject.CreateInstance<KLEPKeyAsset>();
                AssetDatabase.CreateAsset(key, path);
            }

            var serialized = new SerializedObject(key);
            serialized.FindProperty("stableId").stringValue =
                AssetDatabase.AssetPathToGUID(path);
            serialized.FindProperty("displayName").stringValue =
                name == "EnemyDetected" ? "Enemy Detected" :
                name == "MoveTarget" ? "Move Target" :
                name == "AttackTarget" ? "Attack Target" :
                name == "EdgeDanger" ? "Edge Danger" :
                name == "WanderDirection" ? "Wander Direction" :
                name == "W_Hold" ? "W" :
                name == "A_Hold" ? "A" :
                name == "S_Hold" ? "S" :
                name == "D_Hold" ? "D" :
                name == "MouseAim" ? "Mouse Aim" : name;
            serialized.FindProperty("description").stringValue = description;
            serialized.FindProperty("scope").enumValueIndex = 0;
            serialized.FindProperty("defaultLifetime").enumValueIndex = 0;
            serialized.FindProperty("baseAttractiveness").floatValue = 0f;
            serialized.FindProperty("defaultPayload").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(key);
        }

        private static void EnsureKeyFolder()
        {
            EnsureAssetFolder("Assets/KLEPZombieTest");
            EnsureAssetFolder("Assets/KLEPZombieTest/Resources");
            EnsureAssetFolder("Assets/KLEPZombieTest/Resources/KLEPZombieTest");
            EnsureAssetFolder(KeyFolder);
        }

        private static void EnsureAssetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int separatorIndex = path.LastIndexOf('/');
            if (separatorIndex <= 0 || separatorIndex == path.Length - 1)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity asset folder path '{path}'.");
            }

            string parentPath = path.Substring(0, separatorIndex);
            string folderName = path.Substring(separatorIndex + 1);
            string guid = AssetDatabase.CreateFolder(parentPath, folderName);
            if (string.IsNullOrEmpty(guid))
            {
                throw new InvalidOperationException(
                    $"Unity could not create asset folder '{path}'.");
            }
        }

        private static void EnsureBuildScene()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (!string.Equals(
                        scene.path,
                        ScenePath,
                        StringComparison.Ordinal))
                {
                    scenes.Add(scene);
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
