using TMPro;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// The countdown of the Scout Drone on the pilot's screen while it flies: "SCOUT DRONE 74 s" at the top of the screen, red for the last seconds (<see cref="Nitrox.Model.Subnautica.DataStructures.GameLogic.ScoutDroneRules.WARNING_SECONDS" />).
/// A canvas of its own over everything (the game's drone HUD is left as it is), made when the flight begins and gone when it ends.
/// </summary>
public sealed class DroneCountdown
{
    private static readonly Color Normal = new(0.85f, 0.95f, 1f, 0.95f);
    private static readonly Color Warning = new(1f, 0.35f, 0.25f, 1f);

    private readonly GameObject root;
    private readonly TextMeshProUGUI text;
    private int shownSeconds = -1;
    private bool shownWarning;

    private DroneCountdown(GameObject root, TextMeshProUGUI text)
    {
        this.root = root;
        this.text = text;
    }

    public static DroneCountdown Show()
    {
        try
        {
            GameObject root = new("NitroxDroneCountdown");
            Object.DontDestroyOnLoad(root);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;

            GameObject textObject = new("Countdown", typeof(RectTransform));
            textObject.transform.SetParent(root.transform, false);
            RectTransform rect = (RectTransform)textObject.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -90f);
            rect.sizeDelta = new Vector2(600f, 60f);
            TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
            // the game's own font, from any text of its HUD
            TextMeshProUGUI anyText = Object.FindObjectOfType<TextMeshProUGUI>();
            if (anyText && anyText != text && anyText.font)
            {
                text.font = anyText.font;
            }
            text.fontSize = 34f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.color = Normal;
            text.text = string.Empty;
            return new DroneCountdown(root, text);
        }
        catch (System.Exception exception)
        {
            Log.Error(exception, "[VehicleUpgrades] scout drone: the countdown could not be shown");
            return null;
        }
    }

    public void Set(float secondsLeft, bool warning)
    {
        if (!text)
        {
            return;
        }
        int seconds = Nitrox.Model.Subnautica.DataStructures.GameLogic.ScoutDroneRules.CountdownSeconds(secondsLeft);
        if (seconds == shownSeconds && warning == shownWarning)
        {
            return;
        }
        shownSeconds = seconds;
        shownWarning = warning;
        text.text = $"SCOUT DRONE  {seconds} s";
        text.color = warning ? Warning : Normal;
    }

    public void Hide()
    {
        if (root)
        {
            Object.Destroy(root);
        }
    }
}
