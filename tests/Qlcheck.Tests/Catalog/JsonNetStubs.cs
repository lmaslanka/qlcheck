namespace Qlcheck.Tests;

// Minimal Json.NET types for pattern and taint tests, in the real namespaces and with the real parameter names
// (checked against Newtonsoft.Json 13.0.3).
internal static class JsonNetStubs
{
    internal const string Source = """
        namespace Newtonsoft.Json.Serialization
        {
            public interface ISerializationBinder { }
            public class DefaultSerializationBinder : ISerializationBinder { }
        }

        namespace Newtonsoft.Json
        {
            public enum TypeNameHandling { None = 0, Objects = 1, Arrays = 2, All = 3, Auto = 4 }
            public class JsonSerializerSettings
            {
                public TypeNameHandling TypeNameHandling { get; set; }
                public Serialization.ISerializationBinder? SerializationBinder { get; set; }
            }
            public abstract class JsonReader { }
            public class JsonSerializer
            {
                public TypeNameHandling TypeNameHandling { get; set; }
                public Serialization.ISerializationBinder? SerializationBinder { get; set; }
                public static JsonSerializer Create() => new();
                public static JsonSerializer Create(JsonSerializerSettings? settings) => new();
                public static JsonSerializer CreateDefault() => new();
                public static JsonSerializer CreateDefault(JsonSerializerSettings? settings) => new();
                public object? Deserialize(JsonReader reader) => null;
                public object? Deserialize(System.IO.TextReader reader, System.Type objectType) => null;
                public T? Deserialize<T>(JsonReader reader) => default;
                public void Populate(System.IO.TextReader reader, object target) { }
            }
            public static class JsonConvert
            {
                public static System.Func<JsonSerializerSettings>? DefaultSettings { get; set; }
                public static object? DeserializeObject(string value) => null;
                public static object? DeserializeObject(string value, System.Type type) => null;
                public static object? DeserializeObject(string value, System.Type? type, JsonSerializerSettings? settings) => null;
                public static T? DeserializeObject<T>(string value) => default;
                public static T? DeserializeObject<T>(string value, JsonSerializerSettings? settings) => default;
                public static T? DeserializeAnonymousType<T>(string value, T anonymousTypeObject) => default;
                public static void PopulateObject(string value, object target) { }
                public static void PopulateObject(string value, object target, JsonSerializerSettings? settings) { }
            }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Field | System.AttributeTargets.Parameter)]
            public sealed class JsonPropertyAttribute : System.Attribute
            {
                public TypeNameHandling TypeNameHandling { get; set; }
                public TypeNameHandling ItemTypeNameHandling { get; set; }
            }
            public abstract class JsonContainerAttribute : System.Attribute { public TypeNameHandling ItemTypeNameHandling { get; set; } }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct | System.AttributeTargets.Interface)]
            public sealed class JsonObjectAttribute : JsonContainerAttribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Interface)]
            public sealed class JsonArrayAttribute : JsonContainerAttribute { }
        }
        """;
}
