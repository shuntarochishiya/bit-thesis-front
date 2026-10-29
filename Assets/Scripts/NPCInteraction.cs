using TMPro;
using UnityEngine;

public class NPCInteraction : MonoBehaviour
{
    [Header("NPC Identity")]
    [Tooltip("Stable backend ID, e.g. merchant, bartender, guard_01.")]
    [SerializeField]
    private string npcId = "npc";

    [Header("Interaction UI")]
    public GameObject dialogueCanvas;
    public APIClient apiClient;
    public TMP_Text npcPromptText;

    private bool playerIsNear = false;

    private void Start()
    {
        npcId = NormalizeNpcId(npcId);

        if (apiClient == null)
        {
            apiClient = FindObjectOfType<APIClient>();
        }

        if (string.IsNullOrWhiteSpace(npcId) || npcId == "npc")
        {
            Debug.LogWarning(
                gameObject.name +
                ": NPC Id is not configured. Set a stable backend ID in the Inspector."
            );
        }
    }

    private void Update()
    {
        if (playerIsNear && Input.GetKeyDown(KeyCode.E))
        {
            StartDialogue();
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseDialogue();
        }
    }

    private void StartDialogue()
    {
        if (string.IsNullOrWhiteSpace(npcId))
        {
            Debug.LogError(gameObject.name + ": Cannot interact because NPC Id is empty.");
            return;
        }

        Debug.Log(
            "Starting dialogue | object=" + gameObject.name +
            " | npcId=" + npcId +
            " | tag=" + gameObject.tag
        );

        if (apiClient != null)
        {
            apiClient.SetCurrentNPC(npcId);
        }
        else
        {
            Debug.LogError(gameObject.name + ": APIClient was not found.");
            return;
        }

        if (dialogueCanvas != null)
        {
            dialogueCanvas.SetActive(true);
        }

        PlayerController player = FindObjectOfType<PlayerController>();

        if (player != null)
        {
            player.canMove = false;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }

        playerIsNear = true;

        Debug.Log(
            "Player is near NPC | object=" + gameObject.name +
            " | npcId=" + npcId
        );

        if (npcPromptText != null)
        {
            npcPromptText.text = "Press E to talk to " + GetDisplayName();
            npcPromptText.gameObject.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player"))
        {
            return;
        }

        playerIsNear = false;

        Debug.Log(
            "Player left NPC | object=" + gameObject.name +
            " | npcId=" + npcId
        );

        if (npcPromptText != null)
        {
            npcPromptText.gameObject.SetActive(false);
        }

        CloseDialogue();
    }

    private void CloseDialogue()
    {
        if (dialogueCanvas != null)
        {
            dialogueCanvas.SetActive(false);
        }

        PlayerController player = FindObjectOfType<PlayerController>();

        if (player != null)
        {
            player.canMove = true;
        }
    }

    private string GetDisplayName()
    {
        if (string.IsNullOrWhiteSpace(npcId))
        {
            return "NPC";
        }

        string value = npcId.Replace("_", " ");

        if (value.Length == 1)
        {
            return value.ToUpper();
        }

        return char.ToUpper(value[0]) + value.Substring(1);
    }

    private static string NormalizeNpcId(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? ""
            : value.Trim().ToLower();
    }
}
