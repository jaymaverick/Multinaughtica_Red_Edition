using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NitroxClient.MonoBehaviours.Cyclops;

/// <summary>
/// The countdown of the Scout Drone on the pilot's screen while it flies: "SIGNAL 74 s", red for the last seconds (<see cref="Nitrox.Model.Subnautica.DataStructures.GameLogic.ScoutDroneRules.WARNING_SECONDS" />).
/// A line of the game's camera HUD under its distance line (see <see cref="TryShowInGameHud" />), or, when that line is not found, a canvas of its own low on the screen. Made when the flight begins and gone when
/// it ends.
/// </summary>
public sealed class DroneCountdown
{
    private static readonly Color Normal = new(0.85f, 0.95f, 1f, 0.95f);
    private static readonly Color Warning = new(1f, 0.35f, 0.25f, 1f);

    private readonly GameObject root;
    private readonly TextMeshProUGUI text;
    private int shownSeconds = -1;
    private bool shownWarning;

    private readonly Color normal;

    private DroneCountdown(GameObject root, TextMeshProUGUI text, Color normal)
    {
        this.root = root;
        this.text = text;
        this.normal = normal;
    }

    public static DroneCountdown Show()
    {
        try
        {
            if (TryShowInGameHud(out DroneCountdown inHud))
            {
                return inHud;
            }
            return ShowOnOwnCanvas();
        }
        catch (System.Exception exception)
        {
            Log.Error(exception, "[VehicleUpgrades] scout drone: the countdown could not be shown");
            return null;
        }
    }

    /// <summary>
    /// The countdown as one more line of the game's own camera HUD: right under the line that reads the camera's distance, in its font and size, so it lines up with what the game shows. The fields are found
    /// by name (the HUD's texts are not part of its public face); when none is found the countdown goes on a canvas of its own.
    /// </summary>
    private static bool TryShowInGameHud(out DroneCountdown countdown)
    {
        countdown = null;
        uGUI_CameraDrone hud = uGUI_CameraDrone.main;
        if (!hud)
        {
            return false;
        }
        TextMeshProUGUI anchor = null;
        string found = string.Empty;
        foreach (string name in new[] { "textDistance", "textTitle" })
        {
            FieldInfo field = typeof(uGUI_CameraDrone).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null && field.GetValue(hud) is TextMeshProUGUI candidate && candidate)
            {
                anchor = candidate;
                found = name;
                break;
            }
        }
        if (!anchor)
        {
            List<string> names = [];
            foreach (FieldInfo field in typeof(uGUI_CameraDrone).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (typeof(Graphic).IsAssignableFrom(field.FieldType))
                {
                    names.Add($"{field.Name}:{field.FieldType.Name}");
                }
            }
            Log.Warn($"[VehicleUpgrades] scout drone: no distance line on the camera HUD (texts: {string.Join(", ", names)}); the countdown goes on a canvas of its own");
            return false;
        }

        GameObject textObject = Object.Instantiate(anchor.gameObject, anchor.transform.parent, false);
        textObject.name = "NitroxDroneCountdown";
        // a copy of the HUD's line brings what the game put on it (a localizer, a layout element): only the text stays
        foreach (Component component in textObject.GetComponents<Component>())
        {
            if (component is not Transform && component is not CanvasRenderer && component is not TextMeshProUGUI)
            {
                Object.DestroyImmediate(component);
            }
        }
        for (int i = textObject.transform.childCount - 1; i >= 0; i--)
        {
            Object.Destroy(textObject.transform.GetChild(i).gameObject);
        }
        RectTransform anchorRect = (RectTransform)anchor.transform;
        RectTransform rect = (RectTransform)textObject.transform;
        float lineHeight = Mathf.Max(anchorRect.rect.height, anchor.fontSize * 1.2f, 24f);
        rect.anchoredPosition = anchorRect.anchoredPosition - new Vector2(0f, lineHeight);
        textObject.transform.SetSiblingIndex(anchor.transform.GetSiblingIndex() + 1);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.raycastTarget = false;
        text.text = string.Empty;
        textObject.SetActive(true);
        Log.Info($"[VehicleUpgrades] scout drone: the countdown is a line of the camera HUD, under its {found} (at {rect.anchoredPosition}, font size {text.fontSize:F0})");
        countdown = new DroneCountdown(textObject, text, anchor.color);
        return true;
    }

    private static DroneCountdown ShowOnOwnCanvas()
    {
        GameObject root = new("NitroxDroneCountdown");
        Object.DontDestroyOnLoad(root);
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;

        GameObject textObject = new("Countdown", typeof(RectTransform));
        textObject.transform.SetParent(root.transform, false);
        RectTransform rect = (RectTransform)textObject.transform;
        // low on the screen, clear of the game's camera HUD at the top
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 140f);
        rect.sizeDelta = new Vector2(600f, 60f);
        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        // the game's own font, from any text of its HUD
        TextMeshProUGUI anyText = Object.FindObjectOfType<TextMeshProUGUI>();
        if (anyText && anyText != text && anyText.font)
        {
            text.font = anyText.font;
        }
        text.fontSize = 30f;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        text.color = Normal;
        text.text = string.Empty;
        return new DroneCountdown(root, text, Normal);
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
        text.text = $"SIGNAL {seconds} s";
        text.color = warning ? Warning : normal;
    }

    public void Hide()
    {
        if (root)
        {
            Object.Destroy(root);
        }
    }
}
