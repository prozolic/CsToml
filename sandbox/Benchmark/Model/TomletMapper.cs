using Tomlet;

namespace Benchmark.Model;

internal static class TomletMapper
{
    // Tomlet rebuilds its reflection metadata for these classes on every call unless a mapper is registered.
    public static void Register()
    {
        RegisterDefault<TestTomlSerializedObject>();
        RegisterDefault<Table>();
        RegisterDefault<Table2>();
    }

    private static void RegisterDefault<T>()
    {
        var serializer = TomlSerializationMethods.GetDefaultSerializerForType(typeof(T));
        var deserializer = TomlSerializationMethods.GetDefaultDeserializerForType(typeof(T));
        TomletMain.RegisterMapper<T>(value => serializer(value), value => (T)deserializer(value));
    }
}
