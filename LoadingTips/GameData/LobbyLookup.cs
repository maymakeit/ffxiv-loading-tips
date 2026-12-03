using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace LoadingTips.GameData;

/// <summary>Title-screen state from the game's lobby agent.</summary>
public static class LobbyLookup
{
    // The lobby's update stage while waiting in the login queue ("The server is currently congested").
    // Same check Waitingway uses; works in every client language, unlike matching the dialog text.
    private const int LoginQueueStage = 31;

    public static unsafe int UpdateStage()
    {
        var agent = AgentLobby.Instance();
        return agent == null ? -1 : agent->LobbyUpdateStage;
    }

    public static bool InLoginQueue() => UpdateStage() == LoginQueueStage;
}
