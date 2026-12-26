using UnityEngine;
using UnityEngine.SceneManagement;

namespace DynAgentGameplay
{
    // Attach to matching gates at runtime; no scene or prefab is rewritten.
    [DisallowMultipleComponent]
    public sealed class AutomaticIronGate : MonoBehaviour
    {
        [Min(0.5f)] public float openDistance = 6f;
        [Min(0.5f)] public float closeDistance = 8f;
        [Min(0.1f)] public float liftSpeed = 2.5f;
        private Vector3 closedLocalPosition, openLocalPosition, closedCenter;
        private Transform player;
        private bool wantsOpen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            InstallForScene();
        }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { InstallForScene(); }
        private static void InstallForScene()
        {
            foreach (var t in FindObjectsOfType<Transform>())
                if (t.name == "SM_Bld_Castle_Iron_Gate_02" && t.GetComponent<AutomaticIronGate>() == null)
                    t.gameObject.AddComponent<AutomaticIronGate>();
        }
        private void Start()
        {
            closedLocalPosition = transform.localPosition;
            var renderers = GetComponentsInChildren<Renderer>();
            Bounds bounds = new Bounds(transform.position, Vector3.zero);
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (!r.enabled) continue;
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            closedCenter = hasBounds ? bounds.center : transform.position;
            float lift = hasBounds ? Mathf.Clamp(bounds.size.y + 0.3f, 2f, 8f) : 3.5f;
            Vector3 localLift = transform.parent != null
                ? transform.parent.InverseTransformVector(Vector3.up * lift)
                : Vector3.up * lift;
            openLocalPosition = closedLocalPosition + localLift;
        }
        private void Update()
        {
            if (player == null)
            {
                var movement = FindObjectOfType<PlayerController>();
                if (movement != null) player = movement.transform;
                if (player == null) return;
            }
            Vector3 offset = player.position - closedCenter;
            offset.y = 0f; // Works from either side and on raised ground.
            float distance = offset.magnitude;
            float closeAt = Mathf.Max(openDistance + 0.5f, closeDistance);
            if (distance <= openDistance) wantsOpen = true;
            else if (distance >= closeAt) wantsOpen = false;
            Vector3 desired = wantsOpen ? openLocalPosition : closedLocalPosition;
            // speed is in world units despite parent scaling.
            Vector3 worldDesired = transform.parent != null ? transform.parent.TransformPoint(desired) : desired;
            transform.position = Vector3.MoveTowards(transform.position, worldDesired, liftSpeed * Time.deltaTime);
        }
    }
}
