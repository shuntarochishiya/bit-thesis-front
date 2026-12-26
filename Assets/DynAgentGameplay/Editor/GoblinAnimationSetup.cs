using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Collections.Generic;

// A separate runtime controller leaves the asset's original controller untouched.
[InitializeOnLoad]
public static class GoblinAnimationSetup
{
    const string Dir = "Assets/DynAgentGameplay/Resources";
    const string Path = Dir + "/GoblinRealtime.controller";
    const string PrefabGuid = "f3f26804650d6ff4bbb724bb568ae6de";
    static readonly string[] Names = { "Idle", "Walk", "Attack", "Death" };
    static readonly string[] Guids = { "8ff305e9b2602d045b34747b9c84429e", "5f09becb7295b1e49bcf0ca4cc285fd0", "351953794c5bac948a7a407cafb72ca3", "b8c2236a561815c48b42e7cead4243ed" };
    static GoblinAnimationSetup() { EditorApplication.delayCall += Create; }
    static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        string prefabPath = AssetDatabase.GUIDToAssetPath(PrefabGuid);
        var prefab = string.IsNullOrEmpty(prefabPath) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) { Debug.LogWarning("Goblin animations: prefab not found; check that the Goblin asset and its .meta are in the project."); return; }
        // The animation curves start at rig/root/DEF-spine. Locate that actual skeleton,
        // even if the prefab renamed the rig object, and retain the root Animator.
        Transform skeletonRoot = null;
        foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "root" && t.Find("DEF-spine") != null)
            {
                if (skeletonRoot != null) { Debug.LogError("Goblin animations: more than one matching skeleton; cannot safely select one."); return; }
                skeletonRoot = t;
            }
        }
        if (skeletonRoot == null || skeletonRoot.parent == null)
        {
            Debug.LogError("Goblin animations: could not locate rig/root/DEF-spine under the goblin prefab.");
            return;
        }
        string rigPath = AnimationUtility.CalculateTransformPath(skeletonRoot.parent, prefab.transform);
        var sources = new AnimationClip[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(Guids[i]);
            sources[i] = string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
            if (sources[i] == null) { Debug.LogError("Goblin animations: missing " + Names[i] + " clip."); return; }
        }
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/DynAgentGameplay", "Resources");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Path);
        var machine = controller.layers[0].stateMachine;
        bool changed = false;
        for (int i = 0; i < Names.Length; i++)
        {
            string clipPath = Dir + "/GoblinBound_" + Names[i] + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = Object.Instantiate(sources[i]);
                clip.name = "GoblinBound_" + Names[i];
                if (rigPath != "rig") RebindRig(clip, rigPath);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = i < 2;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            AnimatorState state = null;
            foreach (var child in machine.states)
                if (child.state.name == Names[i]) { state = child.state; break; }
            if (state == null) { state = machine.AddState(Names[i]); changed = true; }
            if (state.motion != clip) { state.motion = clip; EditorUtility.SetDirty(state); changed = true; }
            if (i == 0 && machine.defaultState != state) { machine.defaultState = state; EditorUtility.SetDirty(machine); changed = true; }
        }
        if (changed) AssetDatabase.SaveAssets();
    }

    private static string NewPath(string path, string rigPath)
    {
        if (path == "rig") return rigPath;
        if (!path.StartsWith("rig/", System.StringComparison.Ordinal)) return path;
        return string.IsNullOrEmpty(rigPath) ? path.Substring(4) : rigPath + path.Substring(3);
    }
    private static void RebindRig(AnimationClip clip, string rigPath)
    {
        // Read curves first, then move them to prevent overwriting existing bindings.
        var floats = new List<KeyValuePair<EditorCurveBinding, AnimationCurve>>();
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            string path = NewPath(binding.path, rigPath);
            if (path == binding.path) continue;
            floats.Add(new KeyValuePair<EditorCurveBinding, AnimationCurve>(binding, AnimationUtility.GetEditorCurve(clip, binding)));
        }
        foreach (var item in floats) AnimationUtility.SetEditorCurve(clip, item.Key, null);
        foreach (var item in floats)
        {
            var binding = item.Key;
            binding.path = NewPath(binding.path, rigPath);
            AnimationUtility.SetEditorCurve(clip, binding, item.Value);
        }
        var objects = new List<KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>>();
        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
        {
            string path = NewPath(binding.path, rigPath);
            if (path == binding.path) continue;
            objects.Add(new KeyValuePair<EditorCurveBinding, ObjectReferenceKeyframe[]>(binding, AnimationUtility.GetObjectReferenceCurve(clip, binding)));
        }
        foreach (var item in objects) AnimationUtility.SetObjectReferenceCurve(clip, item.Key, null);
        foreach (var item in objects)
        {
            var binding = item.Key;
            binding.path = NewPath(binding.path, rigPath);
            AnimationUtility.SetObjectReferenceCurve(clip, binding, item.Value);
        }
    }
}
