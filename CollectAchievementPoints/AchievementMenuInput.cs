using Nivalis.Localization;
using NivalisModKit;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CollectAchievementPoints;

public sealed class AchievementMenuInput : MonoBehaviour
{
    private string? _configuredKey;
    private Key _key;
    private bool _validKey;
    private KitWindow? _window;

    public AchievementMenuInput(IntPtr pointer) : base(pointer) { }

    public void CloseForGameEnd()
    {
        CloseMenu();
    }

    public void Update()
    {
        var keyName = Plugin.Instance.MenuKey.Value;
        if (_configuredKey != keyName)
        {
            _configuredKey = keyName;
            _validKey = Enum.TryParse(keyName, true, out _key)
                && Enum.IsDefined(typeof(Key), _key)
                && _key != Key.None;
            if (!_validKey)
                Plugin.Instance.Log.LogError($"Invalid MenuKey '{keyName}'. Use a Unity Input System key name, such as F7.");
        }

        if (!_validKey || Keyboard.current == null || !Keyboard.current[_key].wasPressedThisFrame)
            return;

        if (!GameEvents.IsInGame)
            return;

        if (_window != null)
        {
            CloseMenu();
            return;
        }

        if (Ui.IsMenuOpen || Ui.IsDialogOpen || Ui.IsMenuModeRequested)
            return;

        Open();
    }

    private void Open()
    {
        bool japanese = LocObjectsDB.CurrentLanguage == Language.Japanese;
        var window = Ui.CreateWindow(japanese ? "実績ポイント" : "Achievement Points", WindowStyle.Popup);
        if (window == null)
        {
            Plugin.Instance.Log.LogError("Could not create the achievement menu.");
            return;
        }

        _window = window;
        window.Closed += () =>
        {
            if (_window == window)
                _window = null;
            if (window.Root != null)
                UnityEngine.Object.Destroy(window.Root, 0.5f);
        };

        try
        {
            if (window.AddText(japanese
                ? "解除する実績を選択してください。"
                : "Choose the achievements to unlock.") == null)
                throw new InvalidOperationException("Could not create the achievement menu description.");

            AchievementMenuButtons.Add(window, japanese ? "アパートの実績を解除する" : "Unlock apartment achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockApartments); });
            AchievementMenuButtons.Add(window, japanese ? "グラフィティの実績を解除する" : "Unlock graffiti achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockGraffiti); });
            AchievementMenuButtons.Add(window, japanese ? "メニューの実績を解除する" : "Unlock menu achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockMenus); });
            AchievementMenuButtons.Add(window, japanese ? "ポストカードの実績を解除する" : "Unlock postcard achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockPostcards); });
            AchievementMenuButtons.Add(window, japanese ? "ベンダーの実績を解除する" : "Unlock vendor achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockVendors); });
            AchievementMenuButtons.Add(window, japanese ? "飲食店の実績を解除する" : "Unlock visited venue achievements",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockVenues); });
            AchievementMenuButtons.Add(window, japanese ? "上記すべての実績を解除する" : "Unlock all of the above",
                () => { CloseMenu(); AchievementMenuButtons.Run(japanese, AchievementUnlocker.UnlockAll); });
            window.Show();
        }
        catch (Exception ex)
        {
            Plugin.Instance.Log.LogError($"Could not create the achievement menu: {ex}");
            CloseMenu();
        }
    }

    private void CloseMenu()
    {
        var window = _window;
        _window = null;
        window?.Close();
    }
}

internal static class AchievementMenuButtons
{
    public static void Add(KitWindow window, string label, Action action)
    {
        var button = window.AddButton(label, action)
            ?? throw new InvalidOperationException($"Could not create achievement menu button '{label}'.");

        if (button.GetComponent<Button>() == null && button.GetComponentInChildren<Button>(true) == null)
            throw new InvalidOperationException($"Achievement menu button '{label}' has no Button component.");

        foreach (var text in button.GetComponentsInChildren<TMP_Text>(true))
            text.enabled = false;

        var buttonLabel = window.AddText(label)
            ?? throw new InvalidOperationException($"Could not create achievement menu label '{label}'.");
        buttonLabel.transform.SetParent(button.transform, false);
        var layout = buttonLabel.GetComponent<LayoutElement>();
        if (layout != null)
            layout.ignoreLayout = true;
        var rect = buttonLabel.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        buttonLabel.alignment = TextAlignmentOptions.Center;
        buttonLabel.raycastTarget = false;
    }

    public static void Run(bool japanese, Action<Action> unlock)
    {
        int completed = 0;
        try
        {
            unlock(() => completed++);
        }
        catch (Exception ex)
        {
            Plugin.Instance.Log.LogError($"Achievement unlocking failed after {completed} confirmed entries: {ex}");
            Notify(japanese, japanese
                ? $"解除処理に失敗しました。{completed} 件の達成を確認済みです。他にも状態が変更された可能性があります。ログを確認してください。"
                : $"Unlocking failed after {completed} confirmed entries. Other state may have changed. Check the log.");
            return;
        }
        Notify(japanese, japanese
            ? $"実績を {completed} 件解除しました。"
            : $"Unlocked {completed} achievements.");
    }

    private static void Notify(bool japanese, string message)
    {
        if (!Ui.Notify(japanese ? "実績ポイント" : "Achievement Points", message))
            Plugin.Instance.Log.LogWarning($"Could not show achievement notification: {message}");
    }
}
