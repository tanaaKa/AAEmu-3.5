using System.Reflection;

using AAEmu.Commons.Utils;

namespace AAEmu.UnitTests.Utils;

/// <summary>
/// Puts managers in place for one test and brings back what was there before
/// </summary>
internal sealed class SingletonScope : IDisposable
{
    private readonly List<(FieldInfo Field, object Previous)> _installed = [];

    public T Install<T>(T instance) where T : Singleton<T>
    {
        var field = typeof(Singleton<T>).GetField("s_instance", BindingFlags.Static | BindingFlags.NonPublic)!;
        _installed.Add((field, field.GetValue(null)));
        field.SetValue(null, instance);
        return instance;
    }

    public static void SetField<T>(T instance, string name, object value) =>
        (typeof(T).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(typeof(T).FullName, name))
            .SetValue(instance, value);

    public void Dispose()
    {
        for (var i = _installed.Count - 1; i >= 0; i--)
            _installed[i].Field.SetValue(null, _installed[i].Previous);
        _installed.Clear();
    }
}
