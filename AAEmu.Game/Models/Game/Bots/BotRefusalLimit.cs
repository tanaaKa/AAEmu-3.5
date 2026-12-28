namespace AAEmu.Game.Models.Game.Bots;

/// <summary>
/// Keeps a player from getting a wall of whispers when many bots decline at the same moment
/// </summary>
/// <param name="most">Whispers a player gets within the window</param>
/// <param name="window">Time after which the count starts again</param>
public sealed class BotRefusalLimit(int most, TimeSpan window)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<uint, (DateTime Since, int Count)> _players = [];

    /// <returns>True when the player may get one more whisper</returns>
    public bool TryTake(uint playerId, DateTime now)
    {
        lock (_lock)
        {
            foreach (var old in _players.Where(entry => now - entry.Value.Since >= window).Select(entry => entry.Key).ToList())
                _players.Remove(old);

            var (since, count) = _players.GetValueOrDefault(playerId, (now, 0));
            if (count >= most)
                return false;

            _players[playerId] = (since, count + 1);
            return true;
        }
    }
}
