using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace DynAgentGameplay
{
    // Creates only a small reference asset; does not touch the scene or NPC prefabs.
    [InitializeOnLoad]
    public static class TownCrowdSetup
    {
        const string Dir = "Assets/DynAgentGameplay/Resources";
        const string Path = Dir + "/TownCrowdConfig.asset";
        static readonly string[] PrefabGuids = {
            "a680ac69aa15dce4ca3d34bc515f671d", // peasant black
            "100dded3f80a43846a29e6fdf0e82019", // peasant brown
            "0925457c2b2fe9f4a8747c59013d56d4", // peasant white
            "10b8f8b81a78d2b488d260466a8883d3", // knight black
            "6724992a26d21854798810e3993415be", // knight brown
            "aa03ca6a3953ccc4397f5f35d2aa0a6d", // soldier blue
            "ef3c7a6cdd822654c9ff74c4222fa2b9"  // soldier black
        };
        static TownCrowdSetup() { EditorApplication.delayCall += Create; }
        private static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || AssetDatabase.LoadAssetAtPath<TownCrowdConfig>(Path) != null) return;
            var prefabs = new List<GameObject>();
            foreach (string guid in PrefabGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null) prefabs.Add(prefab);
            }
            if (prefabs.Count == 0)
            {
                Debug.LogWarning("Town crowd: none of the selected character prefabs were found. Check that the asset packs and their .meta files are in the project.");
                return;
            }
            if (!AssetDatabase.IsValidFolder("Assets/DynAgentGameplay")) AssetDatabase.CreateFolder("Assets", "DynAgentGameplay");
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/DynAgentGameplay", "Resources");
            var config = ScriptableObject.CreateInstance<TownCrowdConfig>();
            config.prefabs = prefabs.ToArray();
            AssetDatabase.CreateAsset(config, Path);
            AssetDatabase.SaveAssets();
        }
    }
}
