using AAEmu.Game.Models.Game.Units;

namespace AAEmu.Game.Models.Game.NPChar;

public class TotalCharacterCustom
{
    public uint Id { get; set; }
    public uint ModelId { get; set; }
    public string Name { get; set; }
    public bool NpcOnly { get; set; }
    public uint HairId { get; set; }
    public uint HairColorId { get; set; }
    public uint SkinColorId { get; set; }
    public uint FaceMovableDecalAssetId { get; set; }
    public float FaceMovableDecalScale { get; set; }
    public float FaceMovableDecalRotate { get; set; }
    public short FaceMovableDecalMoveX { get; set; }
    public short FaceMovableDecalMoveY { get; set; }
    public uint FaceFixedDecalAsset0Id { get; set; }
    public uint FaceFixedDecalAsset1Id { get; set; }
    public uint FaceFixedDecalAsset2Id { get; set; }
    public uint FaceFixedDecalAsset3Id { get; set; }
    public uint FaceDiffuseMapId { get; set; }
    public uint FaceNormalMapId { get; set; }
    public uint FaceEyelashMapId { get; set; }
    public uint LipColor { get; set; }
    public uint LeftPupilColor { get; set; }
    public uint RightPupilColor { get; set; }
    public uint EyebrowColor { get; set; }
    public byte[] Modifier { get; set; } = [];
    public uint OwnerTypeId { get; set; }
    public float FaceMovableDecalWeight { get; set; }
    public float FaceFixedDecalAsset0Weight { get; set; }
    public float FaceFixedDecalAsset1Weight { get; set; }
    public float FaceFixedDecalAsset2Weight { get; set; }
    public float FaceFixedDecalAsset3Weight { get; set; }
    public float FaceNormalMapWeight { get; set; }
    public uint DecoColor { get; set; }

    // New columns from the total_character_customs table
    public uint BodyNormalMapId { get; set; }
    public float BodyNormalMapWeight { get; set; }
    public uint DefaultHairColor { get; set; }
    public int DisplayOrder { get; set; }
    public uint FaceFixedDecalAsset4Id { get; set; }
    public float FaceFixedDecalAsset4Weight { get; set; }
    public uint FaceFixedDecalAsset5Id { get; set; }
    public float FaceFixedDecalAsset5Weight { get; set; }
    public uint HornColorId { get; set; }
    public uint HornId { get; set; }
    public string IconPath { get; set; }
    public uint TwoToneHairColor { get; set; }
    public float TwoToneFirstWidth { get; set; }
    public float TwoToneSecondWidth { get; set; }

    /// <summary>
    /// The settings a character needs to look like this
    /// </summary>
    public UnitCustomModelParams ToModelParams()
    {
        var look = new UnitCustomModelParams(UnitCustomModelType.Face)
            .SetModelId(ModelId)
            .SetHairColorId(HairColorId)
            .SetHornColorId(HornColorId)
            .SetDefaultHairColor(DefaultHairColor)
            .SetTwoToneHair(TwoToneHairColor)
            .SetTwoToneFirstWidth(TwoToneFirstWidth)
            .SetTwoToneSecondWidth(TwoToneSecondWidth)
            .SetSkinColorId(SkinColorId)
            .SetBodyNormalMapId(BodyNormalMapId)
            .SetBodyNormalMapWeight(BodyNormalMapWeight);

        var face = look.Face;
        face.MovableDecalAssetId = FaceMovableDecalAssetId;
        face.MovableDecalWeight = FaceMovableDecalWeight;
        face.MovableDecalScale = FaceMovableDecalScale;
        face.MovableDecalRotate = FaceMovableDecalRotate;
        face.MovableDecalMoveX = FaceMovableDecalMoveX;
        face.MovableDecalMoveY = FaceMovableDecalMoveY;
        face.SetFixedDecalAsset(0, FaceFixedDecalAsset0Id, FaceFixedDecalAsset0Weight);
        face.SetFixedDecalAsset(1, FaceFixedDecalAsset1Id, FaceFixedDecalAsset1Weight);
        face.SetFixedDecalAsset(2, FaceFixedDecalAsset2Id, FaceFixedDecalAsset2Weight);
        face.SetFixedDecalAsset(3, FaceFixedDecalAsset3Id, FaceFixedDecalAsset3Weight);
        face.SetFixedDecalAsset(4, FaceFixedDecalAsset4Id, FaceFixedDecalAsset4Weight);
        face.SetFixedDecalAsset(5, FaceFixedDecalAsset5Id, FaceFixedDecalAsset5Weight);
        face.DiffuseMapId = FaceDiffuseMapId;
        face.NormalMapId = FaceNormalMapId;
        face.NormalMapWeight = FaceNormalMapWeight;
        face.EyelashMapId = FaceEyelashMapId;
        face.LipColor = LipColor;
        face.LeftPupilColor = LeftPupilColor;
        face.RightPupilColor = RightPupilColor;
        face.EyebrowColor = EyebrowColor;
        face.DecoColor = DecoColor;
        face.Modifier = Modifier;
        return look;
    }
}
