
using UnityEngine;

public class BartenderMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private APIClient apiClient;
    [SerializeField] private GameObject drinksPanel;

    public void OpenDrinksMenu()
    {
        if (apiClient == null || drinksPanel == null)
        {
            Debug.LogError(
                "BartenderMenuUI: APIClient or DrinksPanel is missing."
            );
            return;
        }

        if (apiClient.CurrentNPC != "bartender")
        {
            Debug.LogWarning(
                "Drink ordering is only available when interacting " +
                "with the bartender."
            );
            return;
        }

        drinksPanel.SetActive(true);
    }

    public void CloseDrinksMenu()
    {
        if (drinksPanel != null)
            drinksPanel.SetActive(false);
    }

    public void OrderDrink(string drinkName)
    {
        if (apiClient == null)
        {
            Debug.LogError("BartenderMenuUI: APIClient is missing.");
            return;
        }

        if (apiClient.CurrentNPC != "bartender")
        {
            Debug.LogWarning(
                "Cannot order drinks from another NPC."
            );
            CloseDrinksMenu();
            return;
        }

        if (apiClient.IsRequestInProgress)
        {
            Debug.LogWarning(
                "Please wait for the previous action to finish."
            );
            return;
        }

        string drink = (drinkName ?? "").Trim().ToLowerInvariant();

        // Only known backend menu items may be submitted.
        switch (drink)
        {
            case "water":
            case "ale":
            case "beer":
            case "mead":
            case "wine":
            case "finest drink":
            case "royal wine":
                break;

            default:
                Debug.LogWarning(
                    "Unknown drink requested: " + drinkName
                );
                return;
        }

        string article = "a";

        if (drink == "ale")
            article = "an";

        string command =
            "I would like to order " + article + " " + drink + ".";

        bool sent = apiClient.SendPresetMessageToServer(command);

        if (sent)
        {
            Debug.Log("Drink order sent: " + drink);
            CloseDrinksMenu();
        }
    }

    public void OrderFood()
    {
        if (apiClient == null || apiClient.CurrentNPC != "bartender")
            return;

        if (apiClient.SendPresetMessageToServer(
            "I would like to order a meal."
        ))
        {
            CloseDrinksMenu();
        }
    }

    public void RentRoom()
    {
        if (apiClient == null || apiClient.CurrentNPC != "bartender")
            return;

        if (apiClient.SendPresetMessageToServer(
            "I would like to rent a room."
        ))
        {
            CloseDrinksMenu();
        }
    }
}
