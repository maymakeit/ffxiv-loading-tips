using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace LoadingTips.GameData;

/// <summary>Title-screen state from the game's lobby agent.</summary>
public static class LobbyLookup
{
    // The lobby's update stage while waiting in the login queue ("The server is currently congested").
    private const int LoginQueueStage = 31;

    // Leaving the queue goes 31 -> 1 -> 16 -> 1 before the first loading screen starts.
    private const int IdleStage = 1;
    private const int LoggingInStage = 16;

    public static unsafe int UpdateStage()
    {
        var agent = AgentLobby.Instance();
        return agent == null ? -1 : agent->LobbyUpdateStage;
    }

    public static bool InLoginQueue() => UpdateStage() == LoginQueueStage;

    public static bool LoggingIn() => UpdateStage() == LoggingInStage;

    public static bool Idle() => UpdateStage() == IdleStage;
}
