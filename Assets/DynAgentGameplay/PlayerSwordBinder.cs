using UnityEngine;

namespace DynAgentGameplay
{
    [DisallowMultipleComponent]
    public sealed class PlayerSwordBinder : MonoBehaviour
    {
        private Animator animator;
        private Renderer[] swordRenderers;
        private bool[] originallyEnabled;
        private bool? visible;

        private void Start()
        {
            Transform hand = null;
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid)
                hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name == "Hand_R") { hand = t; break; }
            if (hand == null) { Debug.LogWarning("Player sword: right hand bone was not found.", this); return; }
            Transform sword = null;
            int matches = 0;
            foreach (var t in FindObjectsOfType<Transform>())
            {
                if (t.name != "SM_Wep_Broadsword_01" && t.name != "SM_Wep_Broadsword_01(Clone)") continue;
                if (t.IsChildOf(hand)) { sword = t; matches = 1; break; }
                sword = t;
                matches++;
            }
            if (matches != 1)
            {
                Debug.LogWarning("Player sword: expected one SM_Wep_Broadsword_01 in the scene, found " + matches + ".", this);
                return;
            }
            if (!sword.IsChildOf(hand))
            {
                sword.SetParent(hand, true);
                sword.localPosition = Vector3.zero;
                sword.localRotation = Quaternion.identity;
            }
            // The prefab has a solid collider. It must not collide with its owner's body.
            foreach (var c in sword.GetComponentsInChildren<Collider>())
                if (!c.isTrigger) c.enabled = false;
            swordRenderers = sword.GetComponentsInChildren<Renderer>(true);
            originallyEnabled = new bool[swordRenderers.Length];
            for (int i = 0; i < swordRenderers.Length; i++)
                originallyEnabled[i] = swordRenderers[i].enabled;
            SetVisible(false);
        }

        private void LateUpdate()
        {
            bool attacking = false;
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null && animator.layerCount > 0)
            {
                attacking = animator.GetCurrentAnimatorStateInfo(0).IsName("Attack");
                if (animator.IsInTransition(0))
                    attacking |= animator.GetNextAnimatorStateInfo(0).IsName("Attack");
            }
            SetVisible(attacking);
        }

        private void SetVisible(bool show)
        {
            if (swordRenderers == null || visible == show) return;
            visible = show;
            for (int i = 0; i < swordRenderers.Length; i++)
                if (swordRenderers[i] != null) swordRenderers[i].enabled = show && originallyEnabled[i];
        }
        private void OnDisable() { SetVisible(false); }
    }
}
