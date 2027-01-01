using System.Numerics;

using AAEmu.Game.Models.Game.World.Transform;

namespace AAEmu.Game.Models.Game.Transfers;

public class TransferRoads
{
    public string Name { get; set; }
    public uint ZoneId { get; set; }
    public int Type { get; set; } // TemplateId -> owner_id != 0, указывает на участок начала пути и на TemplateId транспорта для этого пути
    public int CellX { get; set; }
    public int CellY { get; set; }
    public List<WorldSpawnPosition> Pos { get; set; } = [];

    /// <summary>Two halves of a road lie this close together at the border of their zones, in meters</summary>
    private const float BorderGap = 30f;

    /// <summary>
    /// Puts a road together that crosses the border of a zone. Each zone file holds the part inside its zone under the same name.
    /// A file can also hold a copy or a variant of the whole road, those are left out.
    /// </summary>
    /// <param name="pieces">Everything found under the name of the road</param>
    /// <returns>Null when nothing was found</returns>
    public static TransferRoads Join(IReadOnlyList<TransferRoads> pieces)
    {
        if (pieces.Count == 0)
            return null;

        var first = pieces[0];
        var points = new List<WorldSpawnPosition>(first.Pos);
        var rest = pieces.Skip(1).Where(piece => piece.Pos.Count > 0).ToList();
        while (points.Count > 0)
        {
            var (start, end) = (points[0].AsPositionVector(), points[^1].AsPositionVector());
            var next = rest.FirstOrDefault(piece =>
                !IsNear(piece.Pos[0].AsPositionVector(), start) && !IsNear(piece.Pos[^1].AsPositionVector(), end)
                && (IsNear(piece.Pos[0].AsPositionVector(), end) || IsNear(piece.Pos[^1].AsPositionVector(), start)));
            if (next == null)
                break;

            rest.Remove(next);
            if (IsNear(next.Pos[0].AsPositionVector(), end))
                points.AddRange(next.Pos);
            else
                points.InsertRange(0, next.Pos);
        }

        return new TransferRoads { Name = first.Name, ZoneId = first.ZoneId, Type = first.Type, CellX = first.CellX, CellY = first.CellY, Pos = points };
    }

    private static bool IsNear(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= BorderGap;
}
