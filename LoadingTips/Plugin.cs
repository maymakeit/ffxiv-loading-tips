using System.IO;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using LoadingTips.Core;
using LoadingTips.Windows;

namespace LoadingTips;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/tips";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IAetheryteList AetheryteList { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;

    public Configuration Configuration { get; }
    public TipRepository Repository { get; }
    public TipService TipService { get; }

    /// <summary>UI font with ő/ű etc. filled in, for tip text in the overlay and the settings window.</summary>
    internal static TipFont TipFont { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("LoadingTips");
    private readonly ConfigWindow configWindow;
    private readonly TipOverlay tipOverlay;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        Repository = new TipRepository(Path.Combine(PluginInterface.ConfigDirectory.FullName, "packs"));
        Repository.Load();
        TipService = new TipService(Configuration, Repository);

        TipFont = new TipFont();
        configWindow = new ConfigWindow(this);
        tipOverlay = new TipOverlay(TipService);
        windowSystem.AddWindow(configWindow);
        windowSystem.AddWindow(tipOverlay);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open the Loading Tips settings.",
        });

        // Keep drawing while the game hides its own UI, which includes loading screens.
        PluginInterface.UiBuilder.DisableAutomaticUiHide = true;
        PluginInterface.UiBuilder.Draw += windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleConfigUi;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= windowSystem.Draw;
        PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi;
        PluginInterface.UiBuilder.OpenMainUi -= ToggleConfigUi;

        windowSystem.RemoveAllWindows();
        configWindow.Dispose();
        TipFont.Dispose();
        TipService.Dispose();

        CommandManager.RemoveHandler(CommandName);
    }

    private void OnCommand(string command, string args) => ToggleConfigUi();

    public void ToggleConfigUi() => configWindow.Toggle();
}
