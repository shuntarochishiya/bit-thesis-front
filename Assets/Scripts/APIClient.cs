using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class APIClient : MonoBehaviour
{
    [Header("Dialogue UI")]
    public TMP_InputField inputField;
    public TMP_Text responseText;
    public ScrollRect scrollRect;

    [Header("Backend")]
    [SerializeField]
    private string apiUrl = "http://127.0.0.1:8000/interact";

    [Header("Developer Reset (local testing only)")]
    [SerializeField]
    private string dialogueResetUrl = "http://127.0.0.1:8000/reset/dialogue";
    [SerializeField]
    private string fullResetUrl = "http://127.0.0.1:8000/reset/all";
    [SerializeField]
    private string loadedSceneLocation = "prototype_hub";

    private string currentNPC = "bartender";
    private bool requestInProgress = false;

    private readonly Dictionary<string, string> npcTranscripts =
        new Dictionary<string, string>();

    [System.Serializable]
    public class RequestData
    {
        public string text;
        public string target;
    }

    [System.Serializable]
    public class InteractionContext
    {
        public string active_location;
        public string active_target;
        public string active_intent;
        public string active_conversation;
        public string last_player_input;
        public string last_system_result;
    }

    [System.Serializable]
    public class ResponseData
    {
        public bool success;
        public string player_input;
        public string requested_target;
        public string response;
        public InteractionContext context;
    }

    public void SetCurrentNPC(string npcName)
    {
        if (string.IsNullOrWhiteSpace(npcName))
            return;

        SaveCurrentTranscript();

        currentNPC = npcName.Trim().ToLower();

        Debug.Log("APIClient current NPC set to: " + currentNPC);

        RestoreCurrentTranscript();
    }

    public string CurrentNPC => currentNPC;
    public bool IsRequestInProgress => requestInProgress;

    /// <summary>
    /// Sends a predefined gameplay command through the same backend
    /// pipeline as the player's typed dialogue.
    /// Returns true only when the request was accepted for sending.
    /// </summary>
    public bool SendPresetMessageToServer(string message)
    {
        if (requestInProgress)
        {
            Debug.LogWarning("A backend request is already in progress.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(message))
            return false;

        if (string.IsNullOrWhiteSpace(currentNPC))
        {
            Debug.LogWarning("No NPC is currently selected.");
            return false;
        }

        string playerMessage = message.Trim();
        string requestNPC = currentNPC;

        AppendDialogueLineForNPC(
            requestNPC,
            "<b><color=#7CFF7C>Player:</color></b> " + playerMessage
        );

        StartCoroutine(PostRequest(playerMessage, requestNPC));

        return true;
    }

    
    public bool SendPresetMessageToNPC(string message, string npcName)
    {
        if (requestInProgress)
        {
            Debug.LogWarning("A backend request is already in progress.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(message) ||
            string.IsNullOrWhiteSpace(npcName))
        {
            return false;
        }

        string playerMessage = message.Trim();
        string requestNPC = npcName.Trim().ToLower();

        AppendDialogueLineForNPC(
            requestNPC,
            "<b><color=#7CFF7C>Player:</color></b> " + playerMessage
        );

        StartCoroutine(PostRequest(playerMessage, requestNPC));

        return true;
    }

    public void SendMessageToServer()
    {
        if (requestInProgress)
        {
            Debug.LogWarning("A backend request is already in progress.");
            return;
        }

        if (inputField == null || string.IsNullOrWhiteSpace(inputField.text))
            return;

        string playerMessage = inputField.text.Trim();
        inputField.text = "";

        AppendDialogueLineForNPC(
            currentNPC,
            "<b><color=#7CFF7C>Player:</color></b> " + playerMessage
        );

        StartCoroutine(PostRequest(playerMessage, currentNPC));
    }

    private IEnumerator PostRequest(string playerMessage, string requestNPC)
    {
        requestInProgress = true;

        // A backend restart can restore an older location while Unity keeps
        // running. Synchronize the scene BEFORE checking NPC presence.
        LocationSync sceneSync = FindObjectOfType<LocationSync>();
        if (sceneSync != null)
        {
            bool locationReady = false;
            yield return sceneSync.EnsureCurrentLocation(ok => locationReady = ok);
            if (!locationReady)
            {
                AppendSystemError(requestNPC,
                    "Cannot contact the backend to synchronize the current scene. Please retry.");
                requestInProgress = false;
                yield break;
            }
        }
        else
        {
            Debug.LogWarning("APIClient: LocationSync missing; current backend location was not verified.");
        }

        RequestData data = new RequestData
        {
            text = playerMessage,
            target = requestNPC
        };

        string json = JsonUtility.ToJson(data);
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);

        using (UnityWebRequest request = new UnityWebRequest(apiUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 180;

            Debug.Log(
                "Sending to DynAgentGame backend | target="
                + requestNPC
                + " | text="
                + playerMessage
            );

            yield return request.SendWebRequest();

            Debug.Log(
                "Backend HTTP result | npc="
                + requestNPC
                + " | result="
                + request.result
                + " | code="
                + request.responseCode
            );

            if (request.result == UnityWebRequest.Result.Success)
            {
                string rawJson = request.downloadHandler.text;

                Debug.Log("Backend raw response: " + rawJson);

                ResponseData response =
                    JsonUtility.FromJson<ResponseData>(rawJson);

                if (response == null)
                {
                    AppendSystemError(
                        requestNPC,
                        "Could not parse backend response."
                    );
                }
                else
                {
                    string npcDisplayName =
                        GetNpcDisplayName(response, requestNPC);

                    string reply = response.response ?? "";

                    Debug.Log(
                        "Parsed NPC response | npc="
                        + requestNPC
                        + " | length="
                        + reply.Length
                        + " | text="
                        + reply
                    );

                    AppendDialogueLineForNPC(
                        requestNPC,
                        "<b><color=#FFD37C>"
                        + npcDisplayName
                        + ":</color></b> "
                        + reply
                    );

                    if (response.context != null)
                    {
                        Debug.Log(
                            "Backend context | location="
                            + response.context.active_location
                            + " | target="
                            + response.context.active_target
                            + " | intent="
                            + response.context.active_intent
                        );
                    }
                }
            }
            else
            {
                string backendBody =
                    request.downloadHandler != null
                        ? request.downloadHandler.text
                        : "";

                AppendSystemError(
                    requestNPC,
                    "API error: "
                    + request.error
                    + (
                        string.IsNullOrWhiteSpace(backendBody)
                            ? ""
                            : "\n" + backendBody
                    )
                );

                Debug.LogError(
                    "DynAgentGame API error: "
                    + request.error
                    + " | "
                    + backendBody
                );
            }
        }

        requestInProgress = false;
    }

    private string GetNpcDisplayName(
        ResponseData response,
        string fallbackNPC
    )
    {
        if (
            response != null
            && response.context != null
            && !string.IsNullOrWhiteSpace(response.context.active_target)
            && response.context.active_target != "unknown"
        )
        {
            return Capitalize(response.context.active_target);
        }

        return Capitalize(fallbackNPC);
    }

    private void AppendDialogueLineForNPC(string npcId, string line)
    {
        if (string.IsNullOrWhiteSpace(npcId))
            return;

        string normalizedNPC = npcId.Trim().ToLower();

        npcTranscripts.TryGetValue(normalizedNPC, out string transcript);
        transcript = transcript ?? "";

        if (!string.IsNullOrEmpty(transcript))
            transcript += "\n\n";

        transcript += line;
        npcTranscripts[normalizedNPC] = transcript;

        Debug.Log(
            "Transcript updated | npc="
            + normalizedNPC
            + " | currentNPC="
            + currentNPC
            + " | chars="
            + transcript.Length
        );

        if (responseText != null && normalizedNPC == currentNPC)
        {
            responseText.text = transcript;

            // TMP must calculate its preferred height before the ScrollRect
            // can know the new content height.
            responseText.ForceMeshUpdate();

            if (responseText.rectTransform != null)
            {
                Vector2 size = responseText.rectTransform.sizeDelta;
                size.y = responseText.preferredHeight;
                responseText.rectTransform.sizeDelta = size;
            }

            Canvas.ForceUpdateCanvases();

            if (scrollRect != null && scrollRect.content != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(
                    scrollRect.content
                );
            }

            // Scroll on the next frame, after Unity has completed layout.
            StartCoroutine(ScrollToBottomNextFrame());
        }
    }

    private void AppendSystemError(string npcId, string message)
    {
        AppendDialogueLineForNPC(
            npcId,
            "<b><color=#FF7C7C>System:</color></b> " + message
        );
    }

    private void SaveCurrentTranscript()
    {
        if (responseText == null || string.IsNullOrWhiteSpace(currentNPC))
            return;

        npcTranscripts[currentNPC] = responseText.text ?? "";
    }

    private void RestoreCurrentTranscript()
    {
        if (responseText == null)
            return;

        npcTranscripts.TryGetValue(currentNPC, out string transcript);
        responseText.text = transcript ?? "";

        responseText.ForceMeshUpdate();

        if (responseText.rectTransform != null)
        {
            Vector2 size = responseText.rectTransform.sizeDelta;
            size.y = responseText.preferredHeight;
            responseText.rectTransform.sizeDelta = size;
        }

        Canvas.ForceUpdateCanvases();

        if (scrollRect != null && scrollRect.content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                scrollRect.content
            );
        }

        StartCoroutine(ScrollToBottomNextFrame());
    }

    private IEnumerator ScrollToBottomNextFrame()
    {
        yield return null;

        Canvas.ForceUpdateCanvases();

        if (scrollRect != null && scrollRect.content != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(
                scrollRect.content
            );
        }

        yield return new WaitForEndOfFrame();

        if (scrollRect != null)
        {
            scrollRect.verticalNormalizedPosition = 0f;
            scrollRect.velocity = Vector2.zero;
        }
    }

    public void ClearCurrentNPCTranscript()
    {
        if (string.IsNullOrWhiteSpace(currentNPC))
            return;

        npcTranscripts[currentNPC] = "";

        if (responseText != null)
        {
            responseText.text = "";
            responseText.ForceMeshUpdate();
        }
    }

    public void ClearAllNPCTranscripts()
    {
        npcTranscripts.Clear();

        if (responseText != null)
        {
            responseText.text = "";
            responseText.ForceMeshUpdate();
        }
    }


    [System.Serializable]
    private class ResetRequestData
    {
        public string location;
    }

    // Bind these two methods to Unity Button -> On Click() in the Inspector.
    public void ClearDialogueFromServer()
    {
        if (requestInProgress)
        {
            Debug.LogWarning("Wait for the current backend request to finish.");
            return;
        }
        StartCoroutine(PostReset(dialogueResetUrl, false));
    }

    public void ResetGameFromServer()
    {
        if (requestInProgress)
        {
            Debug.LogWarning("Wait for the current backend request to finish.");
            return;
        }
        StartCoroutine(PostReset(fullResetUrl, true));
    }

    private IEnumerator PostReset(string url, bool fullReset)
    {
        requestInProgress = true;

        string payload = fullReset
            ? JsonUtility.ToJson(new ResetRequestData
              {
                  location = loadedSceneLocation.Trim().ToLower()
              })
            : "{}";

        byte[] body = System.Text.Encoding.UTF8.GetBytes(payload);
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(body);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 60;

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                ClearAllNPCTranscripts();
                if (inputField != null)
                    inputField.text = "";
                Debug.Log(
                    fullReset
                        ? "FULL GAME RESET succeeded. NPC transcripts cleared."
                        : "DIALOGUE RESET succeeded. NPC transcripts cleared."
                );
                RestoreCurrentTranscript();
            }
            else
            {
                string detail = request.downloadHandler != null
                    ? request.downloadHandler.text : "";
                Debug.LogError("Backend reset failed: " + request.error + " | " + detail);
                // Preserve UI transcripts when backend reset fails.
            }
        }

        requestInProgress = false;
    }

    private static string Capitalize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "NPC";

        if (value.Length == 1)
            return value.ToUpper();

        return char.ToUpper(value[0]) + value.Substring(1);
    }
}
