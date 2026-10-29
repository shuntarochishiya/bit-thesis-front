using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class LocationSync : MonoBehaviour
{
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

    private void Start()
    {
        if (syncOnStart)
        {
            SyncCurrentLocation();
        }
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

    private IEnumerator PostLocation(string location)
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
