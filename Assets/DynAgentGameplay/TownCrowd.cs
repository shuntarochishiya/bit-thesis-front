using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DynAgentGameplay
{
    // These are newly instantiated extras, never the existing merchant or bartender.
    public sealed class TownCrowd : MonoBehaviour
    {
        private const string RootName = "TownCrowd (runtime)";
        private readonly List<Vector3> roads = new List<Vector3>();
        private const float BodyRadius = 0.28f;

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
            if (GameObject.Find(RootName) != null || GameObject.Find("TownScreenshot") == null) return;
            if (Resources.Load<TownCrowdConfig>("TownCrowdConfig") == null) return;
            new GameObject(RootName).AddComponent<TownCrowd>();
        }
        private IEnumerator Start()
        {
            yield return new WaitForFixedUpdate();
            var town = GameObject.Find("TownScreenshot");
            var config = Resources.Load<TownCrowdConfig>("TownCrowdConfig");
            var animationController = Resources.Load<RuntimeAnimatorController>("PlayerAnimationGenerated");
            if (town == null || config == null || config.prefabs == null || config.prefabs.Length == 0) yield break;
            if (animationController == null)
            {
                Debug.LogWarning("Town crowd: the player's animation controller was not found; no pedestrians were spawned.");
                yield break;
            }
            foreach (Transform t in town.GetComponentsInChildren<Transform>())
            {
                if (!t.name.StartsWith("SM_Env_Path_Tile") && !t.name.StartsWith("SM_Env_Path_Cobble")) continue;
                Vector3 ground;
                if (!FindGround(t.position, out ground)) continue;
                bool duplicate = false;
                foreach (Vector3 existing in roads)
                    if ((existing - ground).sqrMagnitude < 0.8f * 0.8f) { duplicate = true; break; }
                if (!duplicate) roads.Add(ground);
            }
            if (roads.Count == 0)
            {
                Debug.LogWarning("Town crowd: no usable street surfaces found. Check that the town ground has colliders.");
                yield break;
            }
            // Shuffle a copy so crowd does not always start in the first street.
            var candidates = new List<Vector3>(roads);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Vector3 temp = candidates[i]; candidates[i] = candidates[j]; candidates[j] = temp;
            }
            var positions = new List<Vector3>();
            var player = FindObjectOfType<PlayerController>();
            int limit = Mathf.Clamp(config.population, 0, 30);
            for (int n = 0; n < candidates.Count && positions.Count < limit; n++)
            {
                Vector3 pos = candidates[n];
                if (player != null && (player.transform.position - pos).sqrMagnitude < 9f) continue;
                bool nearby = false;
                foreach (Vector3 other in positions)
                    if ((other - pos).sqrMagnitude < 4f) { nearby = true; break; }
                if (nearby || !ClearSpace(pos)) continue;
                var prefab = config.prefabs[positions.Count % config.prefabs.Length];
                if (prefab == null) continue;
                GameObject actor = Instantiate(prefab, pos + Vector3.up * 0.03f, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                actor.name = "Town pedestrian " + (positions.Count + 1);
                actor.transform.SetParent(transform, true);
                var animator = actor.GetComponentInChildren<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                {
                    Debug.LogWarning("Town crowd: skipped a prefab without a valid Humanoid avatar: " + prefab.name);
                    Destroy(actor);
                    continue;
                }
                animator.runtimeAnimatorController = animationController;
                animator.applyRootMotion = false;
                actor.AddComponent<TownWalker>().Initialize(roads, animator);
                positions.Add(pos);
            }
            if (positions.Count < limit)
                Debug.LogWarning("Town crowd: placed " + positions.Count + " of " + limit + " requested pedestrians; some road points were blocked.");
            SpawnMarketCrowd(config, animationController, player);
        }

        private void SpawnMarketCrowd(TownCrowdConfig config, RuntimeAnimatorController animationController, PlayerController player)
        {
            // Locate the existing merchant only as a landmark. Do not modify its object or components.
            Transform merchant = null;
            foreach (var target in FindObjectsOfType<RpgWorldTarget>())
                if (target.kind == RpgWorldTarget.TargetKind.Merchant) { merchant = target.transform; break; }
            if (merchant == null)
            {
                var named = GameObject.Find("Merchant");
                if (named != null) merchant = named.transform;
            }
            if (merchant == null)
            {
                Debug.LogWarning("Market crowd: merchant landmark not found; market pedestrians were not spawned.");
                return;
            }

            // A small local grid allows walking on any supported open ground, not only path assets.
            var marketNodes = new List<Vector3>();
            const float spacing = 2.4f;
            for (int x = -3; x <= 3; x++)
                for (int z = -3; z <= 3; z++)
                {
                    Vector3 offset = new Vector3(x * spacing, 0f, z * spacing);
                    if (offset.sqrMagnitude < 2.5f * 2.5f || offset.sqrMagnitude > 7.5f * 7.5f) continue;
                    Vector3 surface;
                    if (FindGround(merchant.position + offset, out surface) && ClearSpace(surface))
                        marketNodes.Add(surface);
                }
            if (marketNodes.Count < 2)
            {
                Debug.LogWarning("Market crowd: not enough free grounded positions around the merchant.");
                return;
            }
            // The previous config contains Adventure peasants and Knights soldiers.
            GameObject adventure = null, knights = null;
            foreach (var prefab in config.prefabs)
            {
                if (prefab == null) continue;
                if (adventure == null && prefab.name.StartsWith("Character_Peasant")) adventure = prefab;
                if (knights == null && prefab.name.StartsWith("Character_Soldier")) knights = prefab;
            }
            var selected = new[] { adventure, knights };
            var candidates = new List<Vector3>(marketNodes);
            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Vector3 temp = candidates[i]; candidates[i] = candidates[j]; candidates[j] = temp;
            }
            var placed = new List<Vector3>();
            foreach (var prefab in selected)
            {
                if (prefab == null)
                {
                    Debug.LogWarning("Market crowd: an Adventure peasant or Knights soldier prefab is missing from TownCrowdConfig.");
                    continue;
                }
                foreach (var position in candidates)
                {
                    if ((position - merchant.position).sqrMagnitude < 3.5f * 3.5f) continue;
                    if (player != null && (player.transform.position - position).sqrMagnitude < 3f * 3f) continue;
                    bool occupied = false;
                    foreach (var other in placed)
                        if ((other - position).sqrMagnitude < 2.5f * 2.5f) { occupied = true; break; }
                    if (occupied || !ClearSpace(position)) continue;
                    GameObject actor = Instantiate(prefab, position + Vector3.up * 0.03f,
                        Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                    actor.name = "Market pedestrian " + (placed.Count + 1);
                    actor.transform.SetParent(transform, true);
                    var animator = actor.GetComponentInChildren<Animator>();
                    if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                    {
                        Debug.LogWarning("Market crowd: prefab has no valid Humanoid avatar: " + prefab.name);
                        Destroy(actor);
                        break;
                    }
                    animator.runtimeAnimatorController = animationController;
                    animator.applyRootMotion = false;
                    actor.AddComponent<TownWalker>().Initialize(marketNodes, animator);
                    placed.Add(position);
                    break;
                }
            }
            if (placed.Count < selected.Length)
                Debug.LogWarning("Market crowd: placed " + placed.Count + " of 2 pedestrians; some free grounded positions or prefabs were missing.");
        }
        private static bool ClearSpace(Vector3 pos)
        {
            return !Physics.CheckCapsule(pos + Vector3.up * 0.4f, pos + Vector3.up * 1.45f,
                BodyRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }
        public static bool FindGround(Vector3 point, out Vector3 ground)
        {
            // Road pieces can be non-colliding decals; use the actual supporting collider.
            var hits = Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            ground = point;
            bool found = false;
            foreach (var hit in hits)
            {
                if (hit.collider == null || hit.normal.y < 0.7f) continue;
                float diff = Mathf.Abs(hit.point.y - point.y);
                if (diff > 1.2f || diff >= best) continue;
                // Ignore characters and dynamic props as walking surfaces.
                if (hit.collider.GetComponentInParent<CharacterController>() != null ||
                    hit.collider.GetComponentInParent<Rigidbody>() != null) continue;
                best = diff;
                ground = hit.point;
                found = true;
            }
            return found;
        }
    }
}
