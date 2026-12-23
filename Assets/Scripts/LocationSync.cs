using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class LocationSync : MonoBehaviour
{
    // A successful location handshake means the backend is reachable again.
    // Read-only UI panels may update their displayed state at this point.
    public static event System.Action BackendLocationSynchronized;

    [Header("Backend")]
    [SerializeField]
    private string locationUrl = "http://127.0.0.1:8000/location";

    [Header("Unity Location")]
    [Tooltip("Backend location represented by this Unity scene, e.g. tavern.")]
    public string locationName = "tavern";

    [Tooltip("Synchronize automatically when this object starts.")]
    public bool syncOnStart = true;

    [System.Serializable]
    private class LocationRequest
    {
        public string location;
    }

    [System.Serializable]
    private class LocationResponse
    {
        public bool success;
        public string previous_location;
        public string location;
        public int state_version;
    }

    [Header("Connection Recovery")]
    [Tooltip("Poll the backend identity so restarting Python while Unity runs restores the Unity scene.")]
    [SerializeField] private float reconnectCheckSeconds = 3f;
    private string knownBackendInstance;

    [System.Serializable]
    private class HealthResponse
    {
        public string instance_id;
    }

    private void OnEnable()
    {
        StartCoroutine(WatchBackendRestart());
    }

    private IEnumerator WatchBackendRestart()
    {
        // Avoid synchronized polling bursts from multiple objects.
        while (enabled && gameObject.activeInHierarchy)
        {
            string healthUrl = locationUrl.Replace("/location", "/health");
            using (UnityWebRequest request = UnityWebRequest.Get(healthUrl))
            {
                request.timeout = 3;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    HealthResponse health = null;
                    try { health = JsonUtility.FromJson<HealthResponse>(request.downloadHandler.text); }
                    catch (System.Exception) { /* Older server versions lack this field. */ }
                    if (health != null && !string.IsNullOrEmpty(health.instance_id))
                    {
                        if (knownBackendInstance != null && knownBackendInstance != health.instance_id)
                        {
                            Debug.Log("LocationSync: backend restarted; restoring current Unity scene.");
                            yield return EnsureCurrentLocation(null);
                        }
                        knownBackendInstance = health.instance_id;
                    }
                }
            }
            yield return new WaitForSecondsRealtime(Mathf.Max(1f, reconnectCheckSeconds));
        }
    }

    private void Start()
    {
        if (syncOnStart)
        {
            SyncCurrentLocation();
        }
    }

    // Called before gameplay requests as well as at scene startup. Re-posting
    // an unchanged location is an idempotent backend operation.
    public IEnumerator EnsureCurrentLocation(System.Action<bool> completed)
    {
        if (string.IsNullOrWhiteSpace(locationName))
        {
            Debug.LogError("LocationSync: locationName is empty.");
            completed?.Invoke(false);
            yield break;
        }
        yield return PostLocation(locationName.Trim().ToLower(), completed);
    }

    public void SyncCurrentLocation()
    {
        if (string.IsNullOrWhiteSpace(locationName))
        {
            Debug.LogError("LocationSync: locationName is empty.");
            return;
        }

        StartCoroutine(PostLocation(locationName.Trim().ToLower()));
    }

    private IEnumerator PostLocation(string location, System.Action<bool> completed = null)
    {
        LocationRequest data = new LocationRequest
        {
            location = location
        };

        string json = JsonUtility.ToJson(data);
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest request = new UnityWebRequest(locationUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 15;

            Debug.Log("Synchronizing Unity location with backend: " + location);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                LocationResponse response =
                    JsonUtility.FromJson<LocationResponse>(
                        request.downloadHandler.text
                    );

                if (response != null && response.success)
                {
                    completed?.Invoke(true);
                    BackendLocationSynchronized?.Invoke();
                    Debug.Log(
                        "Location synchronized: "
                        + response.previous_location
                        + " -> "
                        + response.location
                        + " | state version="
                        + response.state_version
                    );
                }
                else
                {
                    completed?.Invoke(false);
                    Debug.LogError(
                        "LocationSync: backend response could not be parsed."
                    );
                }
            }
            else
            {
                string body =
                    request.downloadHandler != null
                        ? request.downloadHandler.text
                        : "";

                completed?.Invoke(false);
                Debug.LogError(
                    "LocationSync API error: "
                    + request.error
                    + " | "
                    + body
                );
            }
        }
    }
}
