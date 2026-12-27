using System.Numerics;
using AAEmu.Game.Utils;

namespace AAEmu.Game.Models.Game.World;

/// <summary>
/// Форма области действия из таблицы <c>aoe_shapes</c> БД <c>compact.sqlite3</c>.
/// </summary>
public class AreaShape
{
    /// <summary>Идентификатор формы.</summary>
    public uint Id { get; set; }

    /// <summary>Тип формы (<c>kind_id</c>): сфера или кубоид.</summary>
    public AreaShapeType Type { get; set; }

    /// <summary>Первый размерный параметр формы.</summary>
    public float Value1 { get; set; }

    /// <summary>Второй размерный параметр формы.</summary>
    public float Value2 { get; set; }

    /// <summary>Третий размерный параметр формы (например, высота).</summary>
    public float Value3 { get; set; }

    /// <summary>Указывает, корректируется ли угол применения формы (<c>adjust_angle</c>).</summary>
    public bool AdjustAngle { get; set; }

    /// <summary>Целевой тип области действия (<c>area_target_kind_id</c>).</summary>
    public uint AreaTargetKindId { get; set; }

    /// <summary>Указывает, рассчитывается ли дистанция до цели (<c>calc_distance</c>).</summary>
    public bool CalcDistance { get; set; }

    /// <summary>How long a line between two places is, in meters</summary>
    public float LineLength(Vector3 from, Vector3 to)
    {
        return CalcDistance ? Vector2.Distance(new Vector2(from.X, from.Y), new Vector2(to.X, to.Y)) : Value2;
    }

    /// <summary>
    /// Everything on a line. <see cref="Value1"/> is its reach to both sides and <see cref="Value3"/> its reach up and down.
    /// </summary>
    public List<T> ComputeLine<T>(Vector3 from, Vector3 to, List<T> toCheck) where T : GameObject
    {
        var way = to - from;
        var distance = new Vector2(way.X, way.Y).Length();
        way = distance > 0f ? way * (LineLength(from, to) / distance) : Vector3.Zero;
        var lengthSquared = way.X * way.X + way.Y * way.Y;

        return toCheck.Where(o =>
        {
            var position = o.Transform.World.Position;
            var part = lengthSquared > 0f ? Math.Clamp(((position.X - from.X) * way.X + (position.Y - from.Y) * way.Y) / lengthSquared, 0f, 1f) : 0f;
            var off = position - from - way * part;
            var reach = Value1 + o.ModelSize;
            return off.X * off.X + off.Y * off.Y <= reach * reach && (Value3 <= 0f || MathF.Abs(off.Z) <= Value3);
        }).ToList();
    }

    public List<T> ComputeCuboid<T>(GameObject origin, List<T> toCheck) where T : GameObject
    {
        // Z check
        var zOffset = Value3;
        toCheck = toCheck.Where(o => o.Transform.World.Position.Z >= origin.Transform.World.Position.Z - zOffset && o.Transform.World.Position.Z <= origin.Transform.World.Position.Z + zOffset).ToList();
        if (toCheck.Count == 0)
            return toCheck;

        // Triangle check
        var vertices = MathUtil.GetCuboidVertices(Value1, Value2,
            origin.Transform.World.Position.X, origin.Transform.World.Position.Y,
            //origin.Transform.World.ToRollPitchYawSBytes().Item3);
            origin.Transform.World.Rotation.Z);

        toCheck = toCheck.Where(o =>
        {
            var tri1 = MathUtil.PointInTriangle((o.Transform.World.Position.X, o.Transform.World.Position.Y), vertices[0], vertices[1],
                vertices[2]);

            var tri2 = MathUtil.PointInTriangle((o.Transform.World.Position.X, o.Transform.World.Position.Y), vertices[1], vertices[2],
                vertices[3]);

            return tri1 || tri2;
        }).ToList();

        return toCheck;
    }
}
