using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Read-only developer panel for inspecting the authoritative Python game state.
/// Attach to any active GameObject, assign a TMP_Text, and optionally wire a
/// UI Button OnClick to RefreshState(). Does not mutate backend state.
/// </summary>
public class BackendStateDebugPanel : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private TMP_Text debugText;

    [Header("Backend")]
    [SerializeField] private string stateUrl = "http://127.0.0.1:8000/state";
    [SerializeField] private bool refreshOnEnable = true;
    [SerializeField] private bool autoRefresh = false;
    [SerializeField, Min(1f)] private float refreshIntervalSeconds = 3f;

    private bool requestInProgress;
    private bool retryAfterConnectionError;
    private bool pendingRefresh;
    private float nextRefreshTime;

    [System.Serializable]
    private class StateEnvelope
    {
        public GameState state;
    }

    [System.Serializable]
    private class GameState
    {
        public string location;
        public int player_health;
        public int gold;
        public int enemy_health;
        public int merchant_health;
        public int bartender_health;
        public int relationship_with_merchant;
        public int relationship_with_bartender;
        public string bartender_mood;
        public int tavern_reputation;
        public int player_reputation;
        public string world_mood;
        public int world_danger;
        public int guard_alert_level;
        public int trade_activity;
        public int crime_level;
    }

    private void OnEnable()
    {
        LocationSync.BackendLocationSynchronized += OnLocationSynchronized;
        nextRefreshTime = Time.unscaledTime + refreshIntervalSeconds;
        if (refreshOnEnable)
            RefreshState();
    }

    private void OnDisable()
    {
        LocationSync.BackendLocationSynchronized -= OnLocationSynchronized;
    }

    private void OnLocationSynchronized()
    {
        // Another GET may be in flight while /location completes.
        // Queue a refresh instead of losing this reconnect notification.
        pendingRefresh = true;
    }

    private void Update()
    {
        if (pendingRefresh && !requestInProgress)
        {
            pendingRefresh = false;
            RefreshState();
            return;
        }

        // When a one-shot inspection fails during a Python restart, keep
        // retrying until the panel shows real state again. Serialized
        // autoRefresh=false must not leave a permanent connection error.
        if ((!autoRefresh && !retryAfterConnectionError) ||
            Time.unscaledTime < nextRefreshTime)
            return;

        nextRefreshTime = Time.unscaledTime + refreshIntervalSeconds;
        RefreshState();
    }

    // Assign this method to a UI Button's OnClick event.
    public void RefreshState()
    {
        if (!isActiveAndEnabled || requestInProgress)
            return;

        StartCoroutine(GetState());
    }

    private IEnumerator GetState()
    {
        requestInProgress = true;
        using (UnityWebRequest request = UnityWebRequest.Get(stateUrl))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                retryAfterConnectionError = true;
                nextRefreshTime = Time.unscaledTime + refreshIntervalSeconds;
                Show("<b>BACKEND STATE</b>\nReconnecting: " + request.error);
                Debug.LogWarning("BackendStateDebugPanel: " + request.error);
            }
            else
            {
                StateEnvelope result = null;
                try
                {
                    result = JsonUtility.FromJson<StateEnvelope>(request.downloadHandler.text);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("BackendStateDebugPanel JSON: " + ex.Message);
                }

                if (result == null || result.state == null)
                    Show("<b>BACKEND STATE</b>\nCould not parse /state response.");
                else
                {
                    retryAfterConnectionError = false;
                    Show(FormatState(result.state));
                    Debug.Log("BackendStateDebugPanel: state display restored.");
                }
            }
        }
        requestInProgress = false;
    }

    private static string FormatState(GameState s)
    {
        return
            "<b>BACKEND STATE (Python)</b>\n" +
            "<b>Location:</b> " + s.location + "\n\n" +
            "<b>PLAYER</b>\n" +
            "Health: " + s.player_health + " | Gold: " + s.gold + "\n" +
            "Reputation: " + s.player_reputation + "\n\n" +
            "<b>MERCHANT</b>\n" +
            "Health: " + s.merchant_health + "\n" +
            "Relationship: " + s.relationship_with_merchant + "\n\n" +
            "<b>BARTENDER</b>\n" +
            "Health: " + s.bartender_health + "\n" +
            "Relationship: " + s.relationship_with_bartender + "\n" +
            "Mood: " + s.bartender_mood + "\n" +
            "Tavern reputation: " + s.tavern_reputation + "\n\n" +
            "<b>WORLD</b>\n" +
            "Mood: " + s.world_mood + "\n" +
            "Danger: " + s.world_danger + "\n" +
            "Guard alert: " + s.guard_alert_level + "\n" +
            "Trade activity: " + s.trade_activity + "\n" +
            "Crime level: " + s.crime_level + "\n" +
            "Enemy health: " + s.enemy_health;
    }

    private void Show(string message)
    {
        if (debugText != null)
            debugText.text = message;
    }
}
