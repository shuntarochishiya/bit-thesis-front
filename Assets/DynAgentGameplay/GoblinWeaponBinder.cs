using UnityEngine;

namespace DynAgentGameplay
{
    // The scene puts SWORD (1) directly under the goblin root. Reparent it at runtime
    // to the nearest animated hand while keeping the placement authored in the scene.
    [DisallowMultipleComponent]
    public sealed class GoblinWeaponBinder : MonoBehaviour
    {
        private Transform sword;

        private void Start()
        {
            Transform left = null, right = null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "DEF-hand.L") left = t;
                else if (t.name == "DEF-hand.R") right = t;
                else if (t.parent == transform &&
                    (t.name == "SWORD (1)" || t.name == "SWORD" || t.name == "SWORD (1)(Clone)")) sword = t;
            }
            // A sword already attached to a bone is already animated; leave it alone.
            if (sword == null) return;
            if (left == null && right == null)
            {
                Debug.LogWarning("Goblin weapon: neither DEF-hand.L nor DEF-hand.R was found; sword kept in its original place.", this);
                return;
            }
            Transform hand = left == null ? right : right == null ? left :
                ((sword.position - left.position).sqrMagnitude <= (sword.position - right.position).sqrMagnitude ? left : right);
            sword.SetParent(hand, true);
        }
        // The sword is owned by the goblin hierarchy and is destroyed with it.
        // Do not reparent while Unity tears down the scene.
    }
}
