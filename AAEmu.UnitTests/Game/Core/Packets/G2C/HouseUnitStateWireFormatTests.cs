using System.Numerics;

using AAEmu.Commons.Network;
using AAEmu.Game.Core.Managers;
using AAEmu.Game.Core.Packets.G2C;
using AAEmu.Game.Models.Game.Expeditions;
using AAEmu.Game.Models.StaticValues;
using AAEmu.Game.Models.Game.Housing;
using AAEmu.UnitTests.Utils;

namespace AAEmu.UnitTests.Game.Core.Packets.G2C;

/// <summary>
/// Reads the state of a house in the order of the 3.5 client
/// </summary>
[NotInParallel]
public class HouseUnitStateWireFormatTests
{
    private const uint FinishedModel = 1125;

    private readonly SingletonScope _managers = new();

    [Before(Test)]
    public void Setup()
    {
        var guilds = _managers.Install(new ExpeditionManager(null, null, null, null));
        SingletonScope.SetField(guilds, "_expeditions", new System.Collections.Concurrent.ConcurrentDictionary<FactionsEnum, Expedition>());
    }

    [After(Test)]
    public void Teardown() => _managers.Dispose();

    [Test]
    [Arguments(0, -6, 1083u)]
    [Arguments(1, -5, 1084u)]
    [Arguments(2, -4, 1084u)]
    [Arguments(3, -3, 1084u)]
    [Arguments(4, -2, 1085u)]
    [Arguments(5, -1, 1085u)]
    [Arguments(6, 0, FinishedModel)]
    public async Task EveryStage_HasItsModelAndTheActionsLeft(int packs, int actionsLeft, uint model)
    {
        var house = CreateHouse();
        for (var i = 0; i < packs; i++)
            house.AddBuildAction();

        var state = Read(house);

        await Assert.That((int)state.BuildStep).IsEqualTo(actionsLeft);
        await Assert.That(state.ModelId).IsEqualTo(model);
    }

    [Test]
    public async Task House_ArrivesWithItsRotationAndNothingLeftOver()
    {
        var house = CreateHouse();
        house.Transform.Local.SetRotation(0f, 0f, 1.25f);

        var state = Read(house);
        Console.WriteLine(state);

        await Assert.That(state.DoorsAndWindows).IsEqualTo((byte)0xFF);
        await Assert.That(state.Skills).IsEqualTo((byte)0);
        await Assert.That(state.PassiveBuffs).IsEqualTo((byte)0);
        await Assert.That(state.Rotation).IsEqualTo(1.25f).Within(0.0001f);
        await Assert.That(state.Flags).IsEqualTo((ushort)0);
        await Assert.That(state.Buffs).IsEqualTo(0);
        await Assert.That(state.BytesLeft).IsEqualTo(0);
    }

    private static House CreateHouse()
    {
        var template = new HousingTemplate { Id = 181, MainModelId = FinishedModel, HousingBindingDoodad = [] };
        template.BuildSteps.Add(0, new HousingBuildStep { Step = 0, ModelId = 1083, NumActions = 1 });
        template.BuildSteps.Add(1, new HousingBuildStep { Step = 1, ModelId = 1084, NumActions = 3 });
        template.BuildSteps.Add(2, new HousingBuildStep { Step = 2, ModelId = 1085, NumActions = 2 });
        var house = new House { TlId = 3, ObjId = 0x010203, TemplateId = 181, Template = template, Name = "Cottage", CurrentStep = 0 };
        house.Transform.Local.SetPosition(new Vector3(5f, 6f, 7f));
        return house;
    }

    private static HouseState Read(House house)
    {
        var stream = new SCUnitStatePacket(house).Write(new PacketStream());
        stream.Rollback();
        var state = new HouseState();

        stream.ReadBc();
        stream.ReadString();
        stream.ReadByte(); // kind of unit
        stream.ReadUInt16(); // tl
        stream.ReadUInt32(); // building
        state.BuildStep = stream.ReadInt16();
        stream.ReadString(); // owner
        stream.ReadBytes(9); // position
        stream.ReadSingle(); // scale
        stream.ReadBytes(7); // levels and ability slots
        state.ModelId = stream.ReadUInt32();
        stream.ReadUInt32(); // equipment
        stream.ReadByte(); // custom model
        stream.ReadBc();
        stream.ReadInt32(); // health
        stream.ReadInt32(); // mana
        stream.ReadBytes(2); // attach points

        stream.ReadByte(); // posture
        stream.ReadByte(); // looted
        state.DoorsAndWindows = stream.ReadByte();
        stream.ReadByte(); // weapon
        state.Skills = stream.ReadByte();
        state.PassiveBuffs = stream.ReadByte();
        stream.ReadInt32(); // high ability
        stream.ReadPiscW(state.Skills);
        stream.ReadPiscW(state.PassiveBuffs);
        state.Rotation = stream.ReadSingle();
        stream.ReadByte(); // race and gender
        for (var i = 0; i < 3; i++)
            stream.ReadPisc(4);
        state.Flags = stream.ReadUInt16();
        for (var i = 0; i < 3; i++)
            state.Buffs += stream.ReadByte();
        state.BytesLeft = stream.LeftBytes;
        return state;
    }

    private sealed class HouseState
    {
        public short BuildStep { get; set; }
        public uint ModelId { get; set; }
        public byte DoorsAndWindows { get; set; }
        public byte Skills { get; set; }
        public byte PassiveBuffs { get; set; }
        public float Rotation { get; set; }
        public ushort Flags { get; set; }
        public int Buffs { get; set; }
        public int BytesLeft { get; set; }

        public override string ToString() => $"step {BuildStep} model {ModelId} doors {DoorsAndWindows} skills {Skills}/{PassiveBuffs} rotation {Rotation} flags {Flags:X} buffs {Buffs} left {BytesLeft}";
    }
}
