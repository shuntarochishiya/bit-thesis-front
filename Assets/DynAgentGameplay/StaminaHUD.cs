using UnityEngine;

/// <summary>
/// Lightweight runtime stamina bar. PlayerController creates this component automatically.
/// It does not require editing the existing scene or Canvas hierarchy.
/// </summary>
[DisallowMultipleComponent]
public class StaminaHUD : MonoBehaviour
{
    private PlayerController player;
    private Texture2D whiteTexture;
    private Texture2D backgroundTexture;
    private GUIStyle labelStyle;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        whiteTexture = CreateTexture(Color.white);
        backgroundTexture = CreateTexture(new Color(0.035f, 0.045f, 0.055f, 0.88f));
    }

    private void OnGUI()
    {
        if (!Application.isPlaying ||
            player == null ||
            !player.showStaminaBar ||
            whiteTexture == null ||
            backgroundTexture == null)
        {
            return;
        }

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        float barWidth = Mathf.Clamp(Screen.width * 0.22f, 170f, 260f);
        const float barHeight = 15f;
        float x = (Screen.width - barWidth) * 0.5f;
        float y = Screen.height - 48f;
        float ratio = player.StaminaNormalized;

        Color previousColor = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x, y, barWidth, barHeight), backgroundTexture);

        Color fillColor = ratio <= 0.2f
            ? new Color(0.82f, 0.20f, 0.16f, 1f)
            : ratio <= 0.45f
                ? new Color(0.92f, 0.62f, 0.16f, 1f)
                : new Color(0.28f, 0.72f, 0.42f, 1f);

        GUI.color = fillColor;
        float fillWidth = Mathf.Max(0f, (barWidth - 4f) * ratio);
        if (fillWidth > 0f)
        {
            GUI.DrawTexture(
                new Rect(x + 2f, y + 2f, fillWidth, barHeight - 4f),
                whiteTexture
            );
        }

        GUI.color = Color.white;
        int current = Mathf.CeilToInt(player.CurrentStamina);
        int maximum = Mathf.CeilToInt(player.MaxStamina);
        string state = player.IsSprinting ? "SPRINT" : "STAMINA";
        GUI.Label(
            new Rect(x, y - 19f, barWidth, 18f),
            state + "  " + current + " / " + maximum,
            labelStyle
        );

        GUI.color = previousColor;
    }

    private Texture2D CreateTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void OnDestroy()
    {
        if (whiteTexture != null)
            Destroy(whiteTexture);

        if (backgroundTexture != null)
            Destroy(backgroundTexture);
    }
}
