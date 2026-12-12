using Bunkum.Core.Responses;
using Refresh.Core.Configuration;
using Refresh.Core.Types.Data;
using Refresh.Database.Models.Users;

namespace Refresh.Core.Types.Matching.MatchMethods;

public class UpdatePlayersInRoomMethod : IMatchMethod
{
    public IEnumerable<string> MethodNames => new[] { "UpdatePlayersInRoom" };

    public Response Execute(DataContext dataContext, SerializedRoomData body, GameServerConfig gameServerConfig)
    {
        if (body.Players == null) return BadRequest;

        NatType natType = body.NatType == null ? NatType.Open : body.NatType[0];
        GameRoom room = dataContext.Match.GetOrCreateRoomByPlayer(dataContext.User!, dataContext.Platform, dataContext.Game, natType, body.PassedNoJoinPoint);

        // The reported players are the full membership of the sender's room. If the sender's current room also holds
        // players they did NOT report, the sender has split away from them (e.g. left a shared session), so move the
        // sender into a fresh room rather than leaving everyone merged. Previously this method only ever added players,
        // so a player who left was never removed and lingered as a phantom occupant - inflating the room's size and
        // blocking future matches ("no free slots"). Splitting the sender out leaves the remaining players behind in
        // the old room, so it cannot kick the wrong player.
        bool someoneLeft = room.PlayerIds.Any(p => p.Username != null && !body.Players.Contains(p.Username));
        if (someoneLeft)
            room = dataContext.Match.SplitUserIntoNewRoom(dataContext.User!, dataContext.Platform, dataContext.Game, natType, body.PassedNoJoinPoint);

        foreach (string playerUsername in body.Players)
        {
            GameUser? player = dataContext.Database.GetUserByUsername(playerUsername);
            
            if (player != null)
                dataContext.Match.AddPlayerToRoom(player, room, dataContext.Platform, dataContext.Game);
            else
                dataContext.Match.AddPlayerToRoom(playerUsername, room);
        }

        dataContext.Database.UpdatePlayTimeOnUserMetric(dataContext.User!, dataContext.Game!, dataContext.Platform!);
        return OK;
    }
}