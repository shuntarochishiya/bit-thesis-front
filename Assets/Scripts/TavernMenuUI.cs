using UnityEngine;
using UnityEngine.UI;

public class TavernMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private APIClient apiClient;
    [SerializeField] private GameObject drinkMenuPanel;

    [Header("Drink buttons — all 7 drinks")]
    [SerializeField] private Button[] drinkButtons;

    private const string TavernNpcId = "bartender";

    private bool IsBartenderSelected()
    {
        return apiClient != null &&
               string.Equals(apiClient.CurrentNPC, TavernNpcId,
                   System.StringComparison.OrdinalIgnoreCase);
    }

    private void Start()
    {
        if (drinkMenuPanel != null)
            drinkMenuPanel.SetActive(false);
    }

    private void Update()
    {
        bool bartenderSelected = IsBartenderSelected();
        bool canOrder = bartenderSelected && !apiClient.IsRequestInProgress;

        if (!bartenderSelected && drinkMenuPanel != null && drinkMenuPanel.activeSelf)
            drinkMenuPanel.SetActive(false);

        if (drinkButtons == null)
            return;

        foreach (Button button in drinkButtons)
        {
            if (button != null)
                button.interactable = canOrder;
        }
    }

    public void OpenDrinkMenu()
    {
        if (!IsBartenderSelected())
        {
            Debug.LogWarning("TavernMenuUI: Drink menu is only available when talking to the bartender.");
            return;
        }

        if (apiClient.IsRequestInProgress)
            return;

        if (drinkMenuPanel != null)
            drinkMenuPanel.SetActive(true);
    }

    public void CloseDrinkMenu()
    {
        if (drinkMenuPanel != null)
            drinkMenuPanel.SetActive(false);
    }

    public void OrderWater() { OrderDrink("I would like to order water."); }
    public void OrderAle() { OrderDrink("I would like to order an ale."); }
    public void OrderBeer() { OrderDrink("I would like to order a beer."); }
    public void OrderMead() { OrderDrink("I would like to order mead."); }
    public void OrderWine() { OrderDrink("I would like to order wine."); }
    public void OrderFinestDrink() { OrderDrink("I would like to order the finest drink."); }
    public void OrderRoyalWine() { OrderDrink("I would like to order royal wine."); }

    private void OrderDrink(string command)
    {
        if (apiClient == null)
        {
            Debug.LogError("TavernMenuUI: APIClient reference is missing.");
            return;
        }

        if (!IsBartenderSelected())
        {
            Debug.LogWarning("TavernMenuUI: Drink order blocked because the current NPC is not the bartender.");
            CloseDrinkMenu();
            return;
        }

        if (apiClient.IsRequestInProgress)
            return;

        apiClient.SendPresetMessageToServer(command);
    }
}
