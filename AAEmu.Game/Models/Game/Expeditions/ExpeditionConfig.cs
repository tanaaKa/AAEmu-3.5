namespace AAEmu.Game.Models.Game.Expeditions;

public class ExpeditionConfig
{
    public ExpeditionConfigCreate Create { get; set; }
    public string NameRegex { get; set; }

    /// <summary>
    /// Sends the level and the experience to the guild window.
    /// Off is for a client that loses the connection because of this packet.
    /// </summary>
    public bool SendDescription { get; set; } = true;

    /// <summary>
    /// Tells the leader's client that the guild was founded. Switch it off if leaders lose the connection when they found a guild.
    /// </summary>
    public bool SendCreated { get; set; } = true;

    public ExpeditionRolePolicy[] RolePolicies { get; set; }
}

public class ExpeditionConfigCreate
{
    public int Cost { get; set; }
    public byte Level { get; set; }
    public byte PartyMemberCount { get; set; }
}
