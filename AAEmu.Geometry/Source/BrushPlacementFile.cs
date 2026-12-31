using System.IO.Compression;
using System.Numerics;
using System.Text;

using AAEmu.Geometry.Source;

namespace AAEmu.Geometry;

/// <summary>
/// The brushes (static geometry placements, object type 1) of one cell's object file (plan slice 6). Three files share
/// the layout the Game's <c>ObjectsFile</c> reads: <c>u32 assetCount</c>, <c>assetCount × {u32, char[256] path}</c>, an
/// optional prefab list (<c>u32 count</c>, <c>count × 260</c>), then one or more octree nodes
/// (<c>i32, Vec3 min, Vec3 max, i32 blockSize, u8 childMask</c>, the block, then the children in mask order) whose
/// blocks are packed object records.
/// <list type="bullet">
/// <item><c>cells/XXX_YYY/world_server/object_indoor.x2d</c> — the server's indoor brushes (Burnt Castle: 1 077 in 11
/// trees), no prefab list. Only instance worlds ship one in this client.</item>
/// <item><c>cells/XXX_YYY/world_server/object.x2d</c> / <c>client/object.dat</c> — the outdoor objects, with the prefab
/// list (main_world ships only <c>client/</c>; the two are byte-equal where both exist).</item>
/// </list>
/// Records: type 1 brush (132 bytes: bbox at +4, <c>Matrix34</c> at +71 — rows of rotation·scale with the translation
/// last, column-vector convention — asset index at +127), 2 vegetation (68), 4 (100), 5 (124), 8 (196), 9 decal (115),
/// 14 (83), 27 (652), 6 cave rock (<see cref="Rock"/>), 11 water (<c>0x7B + 12 × (shape + contour points)</c>), 13 road (<c>67 + 12 × points</c>). A
/// record of another type ends its block (none in the zones read so far). Positions are cell-local metres.
/// </summary>
public static class BrushPlacementFile
{
    private const int AssetEntrySize = 260;
    private const int NodeHeaderSize = 33;
    private const int BrushSize = 132;

    /// <summary>One brush: the asset path as the file names it and its placement (object frame → cell-local), row-vector form.</summary>
    public readonly record struct Brush(string AssetPath, Matrix4x4 ToCell);

    /// <summary>
    /// A piece of cave rock (a CryEngine voxel object, object type 6): the walls, the roof and the floor of a tunnel in one mesh that is
    /// stored in the record itself
    /// </summary>
    /// <param name="Offset">Where the record starts in the file</param>
    /// <param name="ToCell">Its placement (object frame → cell-local), row-vector form</param>
    public readonly record struct Rock(int Offset, Matrix4x4 ToCell);

    /// <summary>The fixed part of a rock record: a 43-byte object header, 32 bytes of resolution, 198 656 bytes of voxels and materials, the placement</summary>
    private const int RockPlacement = 198_731;

    /// <summary>The number of meshes of a rock record, each with its size in front. The finest one comes first.</summary>
    private const int RockMeshCount = RockPlacement + 48;

    /// <summary>
    /// The finest mesh of a rock in its object frame, null when it has none
    /// </summary>
    public static CollisionMesh? ReadRockMesh(byte[] data, Rock rock)
    {
        var p = rock.Offset + RockMeshCount;
        if (p + 12 > data.Length || BitConverter.ToInt32(data, p) <= 0)
            return null;
        // The packed size counts the four bytes of the unpacked size
        var packed = BitConverter.ToInt32(data, p + 4) - 4;
        var unpacked = BitConverter.ToInt32(data, p + 8);
        if (packed <= 0 || unpacked <= 0 || p + 12L + packed > data.Length)
            return null;

        using var stream = new ZLibStream(new MemoryStream(data, p + 12, packed), CompressionMode.Decompress);
        var mesh = new MemoryStream(unpacked);
        stream.CopyTo(mesh);
        return CgfRenderReader.Read(mesh.GetBuffer().AsSpan(0, (int)mesh.Length), out _);
    }

    /// <param name="rocks">Takes the pieces of cave rock, null to pass over them</param>
    public static IReadOnlyList<Brush> Read(byte[] data, List<Rock>? rocks = null)
    {
        if (data.Length < 8)
            return [];
        var assetCount = BitConverter.ToInt32(data, 0);
        var afterAssets = 4L + (long)assetCount * AssetEntrySize;
        if (assetCount < 0 || afterAssets > data.Length)
            throw new InvalidDataException("asset list runs past the file");

        var assets = new string[assetCount];
        for (var i = 0; i < assetCount; i++)
        {
            var name = data.AsSpan(8 + i * AssetEntrySize, AssetEntrySize - 4);
            var end = name.IndexOf((byte)0);
            assets[i] = Encoding.ASCII.GetString(end < 0 ? name : name[..end]);
        }

        // With or without the prefab list: take the layout whose node trees end exactly at the end of the file.
        var start = (int)afterAssets;
        if (TryWalk(data, start, assets, out var brushes, rocks))
            return brushes;
        rocks?.Clear();
        if (start + 4 <= data.Length)
        {
            var prefabs = BitConverter.ToInt32(data, start);
            var afterPrefabs = start + 4L + (long)prefabs * AssetEntrySize;
            if (prefabs >= 0 && afterPrefabs <= data.Length && TryWalk(data, (int)afterPrefabs, assets, out brushes, rocks))
                return brushes;
        }

        throw new InvalidDataException("object trees do not parse to the end of the file");
    }

    /// <summary>Size of a vis area / portal / occluder record before its shape points (version i32 at +0, object block size at +84, point count at +276).</summary>
    private const int VisAreaFixedSize = 280;

    /// <summary>
    /// The brushes of a cell's <c>client/visareas.dat</c>: the indoor objects (caves, halls, house interiors) that
    /// <c>object.dat</c> leaves out. Layout: the asset list (as in <see cref="Read"/>), a second 260-byte list (materials),
    /// a 20-byte header (<c>u8 version 4, 3 pad, i32 chunk size from the header to the end of the file, i32 vis areas,
    /// i32 portals, i32 occluders</c>), then per area a 280-byte record (<c>i32 version, 2 boxes, char[32] name, i32 object
    /// block size, …, i32 point count</c>), its shape points (12 bytes each) and its object block: octree nodes as in
    /// <c>object.dat</c>, whose asset indices name the first list. Where an instance world ships both, the concatenated
    /// object blocks are <c>world_server/object_indoor.x2d</c>'s trees byte for byte (backup_w_mirror_kingdom 000_000).
    /// main_world ships only this file, so its underground halls (zone 186's halls 40–75 m under the terrain) had no floor.
    /// </summary>
    /// <param name="rocks">Takes the pieces of cave rock, null to pass over them</param>
    public static IReadOnlyList<Brush> ReadVisAreas(byte[] data, List<Rock>? rocks = null)
    {
        if (data.Length < 8)
            return [];
        var assetCount = BitConverter.ToInt32(data, 0);
        var p = 4L + (long)assetCount * AssetEntrySize;
        if (assetCount < 0 || p + 4 > data.Length)
            throw new InvalidDataException("asset list runs past the file");
        var assets = new string[assetCount];
        for (var i = 0; i < assetCount; i++)
        {
            var name = data.AsSpan(8 + i * AssetEntrySize, AssetEntrySize - 4);
            var nul = name.IndexOf((byte)0);
            assets[i] = Encoding.ASCII.GetString(nul < 0 ? name : name[..nul]);
        }

        var materials = BitConverter.ToInt32(data, (int)p);
        p += 4L + (long)materials * AssetEntrySize;
        if (materials < 0 || p + 20 > data.Length)
            throw new InvalidDataException("material list runs past the file");
        var header = (int)p;
        var end = header + (long)BitConverter.ToInt32(data, header + 4);
        var areas = (long)BitConverter.ToInt32(data, header + 8) + BitConverter.ToInt32(data, header + 12) + BitConverter.ToInt32(data, header + 16);
        if (end != data.Length || areas < 0)
            throw new InvalidDataException("vis area chunk does not end at the end of the file");
        p = header + 20;
        var brushes = new List<Brush>();
        for (var i = 0; i < areas; i++)
        {
            if (p + VisAreaFixedSize > end)
                throw new InvalidDataException("vis area record runs past the file");
            var version = BitConverter.ToInt32(data, (int)p);
            var block = BitConverter.ToInt32(data, (int)p + 84);
            var points = BitConverter.ToInt32(data, (int)p + 276);
            p += VisAreaFixedSize + 12L * points;
            if (block < 0 || points < 0 || p + block > end)
                throw new InvalidDataException($"vis area {i} (version {version}) objects run past the file");
            if (block > 0 && !TryWalk(data, (int)p, (int)(p + block), assets, brushes, null, rocks))
                throw new InvalidDataException($"vis area {i} (version {version}) object trees do not parse to the end of their block");
            p += block;
            if (version >= 4)
                p += 4;
        }

        if (p != end)
            throw new InvalidDataException("vis areas do not end at the end of the file");
        return brushes;
    }

    /// <summary>
    /// The water volumes (object type 11) of an object file laid out as <see cref="Read"/> reads it: rivers, lakes and
    /// ponds over the terrain, with their contour, surface (the higher end of the volume) and depth. Positions as the
    /// file holds them (cell-local metres for main_world's cells).
    /// </summary>
    public static IReadOnlyList<WaterVolumeRecord> ReadWater(byte[] data)
    {
        if (data.Length < 8)
            return [];
        var assetCount = BitConverter.ToInt32(data, 0);
        var afterAssets = 4L + (long)assetCount * AssetEntrySize;
        if (assetCount < 0 || afterAssets > data.Length)
            throw new InvalidDataException("asset list runs past the file");
        var assets = new string[assetCount];
        Array.Fill(assets, string.Empty);
        var start = (int)afterAssets;
        var water = new List<WaterVolumeRecord>();
        if (TryWalk(data, start, data.Length, assets, [], water))
            return water;
        water.Clear();
        if (start + 4 <= data.Length)
        {
            var prefabs = BitConverter.ToInt32(data, start);
            var afterPrefabs = start + 4L + (long)prefabs * AssetEntrySize;
            if (prefabs >= 0 && afterPrefabs <= data.Length && TryWalk(data, (int)afterPrefabs, data.Length, assets, [], water))
                return water;
        }

        throw new InvalidDataException("object trees do not parse to the end of the file");
    }

    private static bool TryWalk(byte[] data, int offset, string[] assets, out List<Brush> brushes, List<Rock>? rocks)
    {
        brushes = [];
        return TryWalk(data, offset, data.Length, assets, brushes, null, rocks);
    }

    private static bool TryWalk(byte[] data, int offset, int end, string[] assets, List<Brush> brushes, List<WaterVolumeRecord>? water = null, List<Rock>? rocks = null)
    {
        try
        {
            while (offset + NodeHeaderSize <= end)
            {
                var next = Node(data, offset, assets, brushes, 0, water, rocks);
                if (next <= offset)
                    return false;
                offset = next;
            }

            return offset == end;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static int Node(byte[] data, int offset, string[] assets, List<Brush> brushes, int depth, List<WaterVolumeRecord>? water, List<Rock>? rocks)
    {
        if (depth > 64 || offset + NodeHeaderSize > data.Length)
            throw new InvalidDataException("bad node");
        var size = BitConverter.ToInt32(data, offset + 28);
        var mask = data[offset + 32];
        var p = offset + NodeHeaderSize;
        var end = p + (long)size;
        if (size < 0 || end > data.Length)
            throw new InvalidDataException("node block runs past the file");
        while (p + 4 <= end)
        {
            var type = BitConverter.ToInt32(data, p);
            var length = RecordSize(data, p, type, (int)end);
            if (length <= 0)
                break;
            if (type == 11 && water != null)
            {
                // Its own copy: the reader walks the array with LINQ from the start, so a whole-file array costs O(offset).
                var volume = new WaterVolumeRecord();
                if (volume.ReadData(data.AsSpan(p, length).ToArray(), 0) > 0)
                    water.Add(volume);
            }

            if (type == 1)
            {
                var index = BitConverter.ToInt32(data, p + 127);
                if (index >= 0 && index < assets.Length)
                    brushes.Add(new Brush(assets[index], Placement(data, p + 71)));
            }

            if (type == RockType)
                rocks?.Add(new Rock(p, Placement(data, p + RockPlacement)));

            p += length;
        }

        p = (int)end;
        for (var i = 0; i < 8; i++)
        {
            if ((mask & (1 << i)) != 0)
                p = Node(data, p, assets, brushes, depth + 1, water, rocks);
        }

        return p;
    }

    private static int RecordSize(byte[] data, int p, int type, int end)
    {
        if (type == RockType)
            return RockSize(data, p, end);
        var size = type switch
        {
            1 => BrushSize,
            2 => 68,
            4 => 100,
            5 => 124,
            8 => 196,
            9 => 115,
            14 => 83,
            27 => 652,
            11 when p + 0x7B <= end => 0x7B + 12 * (Math.Max(0, BitConverter.ToInt32(data, p + 0x6B)) + Math.Max(0, BitConverter.ToInt32(data, p + 0x77))),
            13 when p + 67 <= end => 67 + 12 * data[p + 43],
            _ => 0
        };
        return p + size <= end ? size : 0;
    }

    private const int RockType = 6;

    /// <summary>The length of a rock record, zero when it does not fit in its block</summary>
    private static int RockSize(byte[] data, int p, int end)
    {
        var next = p + (long)RockMeshCount + 4;
        if (next > end)
            return 0;
        for (var meshes = BitConverter.ToInt32(data, p + RockMeshCount); meshes > 0; meshes--)
        {
            if (next + 4 > end)
                return 0;
            var size = BitConverter.ToInt32(data, (int)next);
            if (size < 0)
                return 0;
            next += 4L + size;
        }

        return next <= end ? (int)(next - p) : 0;
    }

    /// <summary>The record's 3×4 (column-vector rows <c>R|T</c>) as a row-vector <see cref="Matrix4x4"/>.</summary>
    private static Matrix4x4 Placement(byte[] data, int o)
    {
        float F(int i) => BitConverter.ToSingle(data, o + 4 * i);
        return new Matrix4x4(
            F(0), F(4), F(8), 0f,
            F(1), F(5), F(9), 0f,
            F(2), F(6), F(10), 0f,
            F(3), F(7), F(11), 1f);
    }
}
