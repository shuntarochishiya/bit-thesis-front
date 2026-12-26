using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace DynAgentGameplay
{
    // The Python state is authoritative; this component only presents and requests actions.
    [DisallowMultipleComponent]
    public sealed class RealtimeCombat : MonoBehaviour
    {
        [Serializable] private class Health { public int player_health, enemy_health; }
        [Serializable] private class Snapshot { public Health state; public int version; }
        [Serializable] private class Hit { public string attacker, request_id; }
        [Serializable] private class RespawnRequest { public string request_id; }
        public static RealtimeCombat Instance { get; private set; }
        public bool Ready { get; private set; }
        public int PlayerHealth { get; private set; }
        public int EnemyHealth { get; private set; }
        public bool PlayerAlive => Ready && PlayerHealth > 0;
        public bool EnemyAlive => Ready && EnemyHealth > 0;
        public bool UiLocked => player == null || !player.canMove;
        private PlayerController player;
        private RpgGameplayPanel panel;
        private GoblinBrain goblin;
        private bool pendingHit, pendingRespawn;
        private StaminaHUD originalStaminaHud;
        private bool originalStaminaEnabled;
        private bool lockedForDeath;
        private int version = -1;
        private float nextAttack;
        private float nextPoll;
        private string error;
        private string Url => panel != null ? panel.BackendUrl : "http://127.0.0.1:8000";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var player = FindObjectOfType<PlayerController>();
            if (player != null)
            {
                if (player.GetComponent<RealtimeCombat>() == null) player.gameObject.AddComponent<RealtimeCombat>();
                if (player.GetComponent<PlayerSwordBinder>() == null) player.gameObject.AddComponent<PlayerSwordBinder>();
            }
            foreach (var target in FindObjectsOfType<RpgWorldTarget>())
            {
                if (target.kind != RpgWorldTarget.TargetKind.Enemy) continue;
                string name = (target.name + " " + target.displayName).ToLowerInvariant();
                if (!name.Contains("goblin") && !name.Contains("гоблин")) continue;
                if (target.GetComponent<GoblinBrain>() == null) target.gameObject.AddComponent<GoblinBrain>();
                if (target.GetComponent<GoblinWeaponBinder>() == null) target.gameObject.AddComponent<GoblinWeaponBinder>();
            }
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            player = GetComponent<PlayerController>();
            panel = GetComponent<RpgGameplayPanel>();
        }
        private void Start()
        {
            originalStaminaHud = GetComponent<StaminaHUD>();
            if (originalStaminaHud != null)
            {
                originalStaminaEnabled = originalStaminaHud.enabled;
                originalStaminaHud.enabled = false;
            }
        }
        private void Update()
        {
            if (Ready && EnemyHealth <= 0 && !pendingRespawn && !pendingHit && Input.GetKeyDown(KeyCode.R))
                StartCoroutine(RespawnGoblin());
            if (Time.unscaledTime >= nextPoll)
            {
                nextPoll = Time.unscaledTime + 1.5f;
                StartCoroutine(Fetch());
            }
            if (goblin == null) goblin = FindObjectOfType<GoblinBrain>();
            if (!PlayerAlive || !EnemyAlive || UiLocked || pendingHit || goblin == null ||
                Cursor.lockState != CursorLockMode.Locked || Time.time < nextAttack || !Input.GetMouseButtonDown(0)) return;
            nextAttack = Time.time + 0.9f;
            StartCoroutine(PlayerStrike());
        }
        private IEnumerator PlayerStrike()
        {
            yield return new WaitForSeconds(0.3f);
            if (goblin == null || UiLocked || !PlayerAlive || !EnemyAlive) yield break;
            Vector3 delta = goblin.transform.position - transform.position;
            delta.y = 0;
            if (delta.magnitude <= 2.4f && (delta.sqrMagnitude < 0.01f || Vector3.Dot(transform.forward, delta.normalized) > 0.25f) &&
                GoblinBrain.ClearLine(transform, goblin.transform))
                yield return SendHit("player");
        }
        public void GoblinStrike() { if (PlayerAlive && EnemyAlive && !pendingHit) StartCoroutine(SendHit("goblin")); }
        private IEnumerator SendHit(string attacker)
        {
            if (pendingHit) yield break;
            pendingHit = true;
            var payload = new Hit { attacker = attacker, request_id = Guid.NewGuid().ToString() };
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload));
            using (var request = new UnityWebRequest(Url.TrimEnd('/') + "/realtime-combat/hit", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) Accept(request.downloadHandler.text);
                else error = "Combat connection error; refreshing health.";
            }
            pendingHit = false;
            nextPoll = 0f;
        }
        private IEnumerator RespawnGoblin()
        {
            if (pendingRespawn || pendingHit || !Ready || EnemyHealth > 0) yield break;
            pendingRespawn = true;
            byte[] body = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new RespawnRequest { request_id = Guid.NewGuid().ToString() }));
            using (var request = new UnityWebRequest(Url.TrimEnd('/') + "/realtime-combat/respawn-goblin", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 10;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) Accept(request.downloadHandler.text);
                else error = "Goblin respawn failed; refreshing health.";
            }
            pendingRespawn = false;
            nextPoll = 0f;
        }
        private IEnumerator Fetch()
        {
            using (var request = UnityWebRequest.Get(Url.TrimEnd('/') + "/realtime-combat/state"))
            {
                request.timeout = 5;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) Accept(request.downloadHandler.text);
                else { Ready = false; error = "Combat server unavailable"; }
            }
        }
        private void Accept(string json)
        {
            try
            {
                var result = JsonUtility.FromJson<Snapshot>(json);
                if (result == null || result.state == null || result.version < version) return;
                version = result.version;
                PlayerHealth = result.state.player_health;
                EnemyHealth = result.state.enemy_health;
                if (PlayerHealth <= 0 && !lockedForDeath && player != null && player.canMove)
                {
                    player.canMove = false;
                    lockedForDeath = true;
                }
                else if (PlayerHealth > 0 && lockedForDeath && player != null)
                {
                    player.canMove = true;
                    lockedForDeath = false;
                }
                Ready = true;
                error = null;
            }
            catch (Exception ex) { error = "Invalid combat response"; Debug.LogWarning(ex.Message); }
        }
        private void OnGUI()
        {
            if (Instance != this) return;
            float w = Mathf.Min(240f, Screen.width * 0.32f);
            float x = 20f;
            float bottom = Screen.height - 24f;
            DrawBar(new Rect(x, bottom - 20f, w, 14f), Ready ? PlayerHealth / 100f : 0f,
                new Color(0.82f, 0.16f, 0.14f, 1f));
            if (player != null && player.showStaminaBar)
                DrawBar(new Rect(x, bottom, w, 14f), player.StaminaNormalized,
                    new Color(0.25f, 0.72f, 0.38f, 1f));
            if (error != null) GUI.Label(new Rect(x, bottom - 50f, 300f, 22f), error);
            if (Ready && PlayerHealth <= 0)
                GUI.Label(new Rect(Screen.width / 2f - 70f, 40f, 200f, 30f), "Player defeated");
            if (Ready && EnemyHealth <= 0)
            {
                GUI.Label(new Rect(Screen.width / 2f - 130f, 80f, 260f, 24f), "Press R to respawn the goblin");
                bool wasEnabled = GUI.enabled;
                GUI.enabled = wasEnabled && !pendingRespawn && !pendingHit;
                if (GUI.Button(new Rect(Screen.width / 2f - 80f, 108f, 160f, 28f), "Respawn goblin"))
                    StartCoroutine(RespawnGoblin());
                GUI.enabled = wasEnabled;
            }
            if (goblin == null || !EnemyAlive || Camera.main == null || player == null) return;
            const float healthBarRange = 10f;
            if ((goblin.transform.position - player.transform.position).sqrMagnitude > healthBarRange * healthBarRange) return;
            Vector3 p = Camera.main.WorldToScreenPoint(goblin.transform.position + Vector3.up * 2.8f);
            if (p.z <= 0 || p.x < 0 || p.x > Screen.width || p.y < 0 || p.y > Screen.height) return;
            DrawBar(new Rect(p.x - 55f, Screen.height - p.y, 110f, 10f), EnemyHealth / 60f,
                new Color(0.82f, 0.16f, 0.14f, 1f));
        }
        private static void DrawBar(Rect rect, float fraction, Color fill)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = new Color(0.15f, 0.15f, 0.15f, 0.95f);
            Rect inside = new Rect(rect.x + 2f, rect.y + 2f, Mathf.Max(0f, rect.width - 4f), Mathf.Max(0f, rect.height - 4f));
            GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = fill;
            inside.width *= Mathf.Clamp01(fraction);
            if (inside.width > 0f) GUI.DrawTexture(inside, Texture2D.whiteTexture);
            GUI.color = previous;
        }
        private void OnDestroy()
        {
            if (originalStaminaHud != null) originalStaminaHud.enabled = originalStaminaEnabled;
            if (lockedForDeath && player != null) player.canMove = true;
            if (Instance == this) Instance = null;
        }
    }
}
