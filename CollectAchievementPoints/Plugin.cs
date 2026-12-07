using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using NivalisModKit;

namespace CollectAchievementPoints;

[BepInPlugin("com.nivalisnights.collectachievementpoints", "Collect Achievement Points", "0.1.0")]
[BepInDependency(ModKit.Guid, ">=0.6.2")]
public sealed class Plugin : BasePlugin
{
    internal const string Guid = "com.nivalisnights.collectachievementpoints";
    private static Plugin? _instance;

    internal static Plugin Instance =>
        _instance ?? throw new InvalidOperationException("Plugin has not been loaded.");

    internal ConfigEntry<string> MenuKey { get; private set; } = null!;

    public override void Load()
    {
        _instance = this;
        MenuKey = Config.Bind(
            "General",
            "MenuKey",
            "F7",
            "Key to open the achievement menu (Unity Input System key name; default: F7).");
        ModMenu.ListSettings(Guid);
        var menuInput = AddComponent<AchievementMenuInput>();
        GameEvents.GameEnded += menuInput.CloseForGameEnd;
    }
}
