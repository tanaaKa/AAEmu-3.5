using System.Collections.Concurrent;
using AAEmu.Game.GameData;
using AAEmu.Game.Models.Game.DoodadObj;
using AAEmu.Game.Models.Game.World;

namespace AAEmu.Game.Models.Game.Indun.Events;

internal class IndunEventNoAliveChInRooms : IndunEvent
{
    public uint RoomId { get; set; }

    private readonly ConcurrentDictionary<uint, uint> _playerRoomCount = [];
    private readonly ConcurrentDictionary<uint, Doodad> _doodads = [];

    public override void Subscribe(WorldInstance worldInstance)
    {
        _playerRoomCount[worldInstance.Id] = 0;
        _doodads.TryRemove(worldInstance.Id, out _);
    }

    public override void UnSubscribe(WorldInstance worldInstance)
    {
        _doodads.TryRemove(worldInstance.Id, out _);
        _playerRoomCount.TryRemove(worldInstance.Id, out _);
    }

    public uint GetRoomPlayerCount(uint instanceId) => _playerRoomCount.GetValueOrDefault(instanceId);

    public void SetRoomPlayerCount(uint instanceId, uint count)
    {
        _playerRoomCount[instanceId] = count;
    }

    /// <summary>
    /// The object in the middle of the room. The events are registered before anything is spawned, so it is looked up when needed.
    /// </summary>
    public Doodad GetRoomDoodad(WorldInstance world)
    {
        if (_doodads.TryGetValue(world.Id, out var known) && world.GetDoodad(known.ObjId) == known)
            return known;

        var room = IndunGameData.Instance.GetRoom(RoomId);
        var doodad = room == null ? null : world.GetAllDoodads().Find(d => d.TemplateId == room.DoodadId);
        if (doodad != null)
            _doodads[world.Id] = doodad;

        return doodad;
    }
}
