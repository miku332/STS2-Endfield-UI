using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Platform;

namespace SpireSelect.Modes;

internal readonly record struct PartyMember(ulong Id, string Name, CharacterModel Character, bool Ready, bool Connected = true)
{
    // Standard and daily hosts create four slots. Clients receive -1 for the private limit.
    public const int Capacity = 4;

    public static void RefreshLive(List<PartyMember> members, StartRunLobby lobby) =>
        SyncLive(members, lobby.Players, lobby.NetService.NetId, lobby.NetService.Platform, PlatformUtil.GetPlayerNameRaw);

    public static void SyncLive(List<PartyMember> members, List<StartRunLobbyPlayer> players, ulong localId,
        PlatformType platform, Func<PlatformType, ulong, string> playerName)
    {
        if (players.Count > Capacity) throw new InvalidOperationException("Unsupported party size");
        int index = 0;
        void Add(StartRunLobbyPlayer player)
        {
            string name = index < members.Count && members[index].Id == player.id
                ? members[index].Name : playerName(platform, player.id);
            var member = new PartyMember(player.id, name, player.character, player.isReady);
            if (index == members.Count) members.Add(member);
            else members[index] = member;
            index++;
        }
        // Pin the local player without reordering the game's roster. It may be empty during disconnect.
        foreach (var player in players)
            if (player.id == localId) { Add(player); break; }
        if (index != 0)
            foreach (var player in players)
                if (player.id != localId) Add(player);
        if (members.Count > index) members.RemoveRange(index, members.Count - index);
    }

    // The save owns the roster. The lobby only lists players who are currently connected.
    public static List<PartyMember> FromSave(LoadRunLobby lobby)
    {
        var local = lobby.NetService.NetId;
        var members = lobby.Run.Players.OrderByDescending(p => p.NetId == local)
            .Select(p => new PartyMember(p.NetId, PlatformUtil.GetPlayerNameRaw(lobby.NetService.Platform, p.NetId),
                ModelDb.GetById<CharacterModel>(p.CharacterId ?? throw new InvalidOperationException("Missing saved character")),
                Ready: false, Connected: false)).ToList();
        if (members.Count == 0 || members[0].Id != local) throw new InvalidOperationException("Missing local player");
        return members;
    }

    public static int RefreshSaved(List<PartyMember> members, List<LoadRunLobbyPlayer> players)
    {
        int connected = 0;
        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i] with { Connected = false, Ready = false };
            foreach (var player in players)
            {
                if (player.id != member.Id) continue;
                member = member with { Connected = true, Ready = player.isReady };
                connected++;
                break;
            }
            members[i] = member;
        }
        return connected;
    }
}
