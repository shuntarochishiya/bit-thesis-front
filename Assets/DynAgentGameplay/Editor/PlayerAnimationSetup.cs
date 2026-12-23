using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.Linq;

// Builds a separate controller from the supplied imported clips. Never rewrites the existing controller.
[InitializeOnLoad]
public static class PlayerAnimationSetup
{
    const string Dir = "Assets/DynAgentGameplay/Resources";
    const string ControllerPath = Dir + "/PlayerAnimationGenerated.controller";
    static readonly string[,] Clips = {
        {"Idle", "de222228da0340849a36b1d76637c4b4", "1"},
        {"Idle2", "4d644a897df180b41977f7b25e333845", "1"},
        {"Idle3", "adc5db4c0b4ec1940af61d4ce228fc02", "1"},
        {"Idle4", "08c87891c52ecd34f97da0281c18448c", "1"},
        {"Walk", "be23b5f8164e62d4988906054215514a", "1"},
        {"Run", "6bc91678e0e9f944181e7fc5fc3e4d93", "1"},
        {"CrouchIdle", "6629b12d40646144e903a0b2a1ad0a59", "1"},
        {"CrouchWalk", "a78a11f77615e1244bf39e226cbd5db3", "1"},
        {"Jump", "8b8801fa7262532439977357d452ac1e", "0"},
        {"Landing", "6c66b719bc711424c88020cd3d0c2100", "0"},
        {"Attack", "81742806eb5f01f44bb7c0517d0fefe5", "0"},
        {"Hit", "9eacbada556d6e4409da51a8530bf88a", "0"},
        {"Death", "95d4b506af9bc5f459c2a313a6414eb8", "0"}
    };
    static PlayerAnimationSetup() { EditorApplication.delayCall += CreateIfMissing; }
    private static void CreateIfMissing()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath) == null)
            Build();
        RepairLocomotionStates();
    }
    [MenuItem("Tools/Player Animations/Create Missing Controller")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath) != null)
        {
            Debug.Log("Player animation controller already exists.");
            return;
        }
        var sources = new AnimationClip[Clips.GetLength(0)];
        for (int i = 0; i < sources.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(Clips[i, 1]);
            if (!string.IsNullOrEmpty(path))
                sources[i] = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (sources[i] == null)
            {
                Debug.LogError("Player animations: missing clip " + Clips[i, 0] + ". Check that the supplied PlayerAnims folder and its .meta files are in the project.");
                return;
            }
        }
        if (!AssetDatabase.IsValidFolder("Assets/DynAgentGameplay/Resources"))
            AssetDatabase.CreateFolder("Assets/DynAgentGameplay", "Resources");
        var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;
        for (int i = 0; i < sources.Length; i++)
        {
            string clipPath = Dir + "/PlayerGenerated_" + Clips[i, 0] + ".anim";
            var copy = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (copy == null)
            {
                copy = Object.Instantiate(sources[i]);
                copy.name = Clips[i, 0];
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = Clips[i, 2] == "1";
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                AssetDatabase.CreateAsset(copy, clipPath);
            }
            var state = machine.AddState(Clips[i, 0]);
            state.motion = copy;
            if (i == 0) machine.defaultState = state;
        }
        AssetDatabase.SaveAssets();
        RepairLocomotionStates();
        Debug.Log("Player animations: generated a separate controller. The existing PlayerAnimator and scene were not changed.");
    }
    // Existing generated copies used the two sources backwards. Make new copies
    // without modifying the original FBX files or the user's controller.
    private static void RepairLocomotionStates()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null || controller.layers.Length == 0) return;
        var idle = GetCorrectedClip("Idle", "de222228da0340849a36b1d76637c4b4");
        var walk = GetCorrectedClip("Walk", "be23b5f8164e62d4988906054215514a");
        if (idle == null || walk == null) return;
        bool changed = false;
        foreach (var child in controller.layers[0].stateMachine.states)
        {
            var state = child.state;
            var correct = state.name == "Idle" ? idle : state.name == "Walk" ? walk : null;
            if (correct == null || (state.motion == correct && Mathf.Approximately(state.speed, 1f))) continue;
            state.motion = correct;
            state.speed = 1f;
            EditorUtility.SetDirty(state);
            changed = true;
        }
        if (changed) AssetDatabase.SaveAssets();
    }

    private static AnimationClip GetCorrectedClip(string name, string guid)
    {
        string path = Dir + "/PlayerCorrected_" + name + ".anim";
        var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (existing != null) return existing;
        string sourcePath = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(sourcePath))
        {
            Debug.LogError("Player animations: missing " + name + " FBX (GUID " + guid + ").");
            return null;
        }
        var source = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (source == null)
        {
            Debug.LogError("Player animations: no animation clip in " + sourcePath);
            return null;
        }
        var copy = Object.Instantiate(source);
        copy.name = name;
        var settings = AnimationUtility.GetAnimationClipSettings(copy);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }
}
