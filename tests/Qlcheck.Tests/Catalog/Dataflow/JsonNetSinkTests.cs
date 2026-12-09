using Qlcheck.Languages.CSharp.Catalog;
using Qlcheck.Languages.CSharp.Catalog.Dataflow;

namespace Qlcheck.Tests;

// deserialization-injection's Json.NET sinks (plan 37, D1 to D3): a call is a sink only when the deserialized type
// turns type names on by attribute and no allow-list binder is visible at the call.
public class JsonNetSinkTests
{
    private const string Id = "deserialization-injection";

    [Theory]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject(json, typeof(Envelope));", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.PopulateObject(json, envelope);", "`JsonConvert.PopulateObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<Outer>(json);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<Items>(json);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<List<Envelope>>(json);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<Derived[]>(json);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, new JsonSerializerSettings());", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, settings: null);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonConvert.DeserializeObject(json, typeof(Envelope), Open);", "`JsonConvert.DeserializeObject(value)`")]
    [InlineData("JsonSerializer.Create().Deserialize(reader, typeof(Envelope));", "`JsonSerializer.Deserialize(reader)`")]
    [InlineData("var serializer = JsonSerializer.Create(new JsonSerializerSettings()); serializer.Populate(reader, envelope);", "`JsonSerializer.Populate(reader)`")]
    public void A_type_with_type_names_on_by_attribute_and_no_binder_is_a_sink(string body, string sink)
    {
        var finding = Assert.Single(Run(body));

        Assert.Contains(sink, finding.Message, StringComparison.Ordinal);
        Assert.Contains("For Json.NET, remove `TypeNameHandling` and `ItemTypeNameHandling`", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("JsonConvert.DeserializeObject<Plain>(json);")]
    [InlineData("JsonConvert.DeserializeObject<NoneSet>(json);")]
    [InlineData("JsonConvert.DeserializeObject(json);")]
    [InlineData("JsonConvert.DeserializeObject(json, type);")]
    [InlineData("JsonConvert.DeserializeAnonymousType(json, new { Body = (object?)null });")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, new JsonSerializerSettings { SerializationBinder = new KnownTypes() });")]
    [InlineData("var settings = new JsonSerializerSettings(); settings.SerializationBinder = new KnownTypes(); JsonConvert.DeserializeObject<Envelope>(json, settings);")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, Known);")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, given);")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(json, mutable);")]
    [InlineData("JsonConvert.DeserializeObject<Envelope>(\"{}\");")]
    [InlineData("JsonSerializer.Create(Known).Deserialize(reader, typeof(Envelope));")]
    [InlineData("var serializer = new JsonSerializer(); serializer.SerializationBinder = new KnownTypes(); serializer.Populate(reader, envelope);")]
    [InlineData("given2.Populate(reader, envelope);")]
    public void Other_types_binders_untraced_settings_and_clean_json_are_not(string body)
    {
        Assert.Empty(Run(body));
    }

    [Fact]
    public void A_type_parameter_gives_no_type()
    {
        Assert.Empty(Run(string.Empty, "public T? Read<T>(string json) => JsonConvert.DeserializeObject<T>(json);"));
    }

    // Plan 43, D3 and D4: a binder in `JsonConvert.DefaultSettings`, assigned unconditionally anywhere in the compilation,
    // reaches every `JsonConvert` call and a serializer from `CreateDefault` that set no binder of their own.
    private const string AllowListDefaults = "JsonConvert.DefaultSettings = () => new JsonSerializerSettings { SerializationBinder = new KnownTypes() };";

    [Theory]
    [InlineData(AllowListDefaults, "JsonConvert.DeserializeObject<Envelope>(json);")]
    [InlineData("JsonConvert.DefaultSettings = () => { var settings = new JsonSerializerSettings(); settings.SerializationBinder = new KnownTypes(); return settings; };", "JsonConvert.DeserializeObject<Envelope>(json);")]
    [InlineData(AllowListDefaults, "JsonConvert.DeserializeObject<Envelope>(json, new JsonSerializerSettings());")]
    [InlineData(AllowListDefaults, "JsonConvert.DeserializeObject<Envelope>(json, new JsonSerializerSettings { SerializationBinder = null });")]
    [InlineData(AllowListDefaults, "JsonSerializer.CreateDefault().Deserialize(reader, typeof(Envelope));")]
    [InlineData(AllowListDefaults, "JsonSerializer.CreateDefault(new JsonSerializerSettings()).Deserialize(reader, typeof(Envelope));")]
    [InlineData("JsonConvert.DefaultSettings = Build;", "JsonConvert.DeserializeObject<Envelope>(json);")]
    [InlineData("JsonConvert.DefaultSettings = () => Shared;", "JsonConvert.DeserializeObject<Envelope>(json);")]
    public void A_binder_in_the_default_settings_or_defaults_that_cannot_be_traced_are_not_sinks(string defaults, string body)
    {
        Assert.Empty(Run(body, defaults: defaults));
    }

    [Theory]
    [InlineData("JsonConvert.DefaultSettings = () => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None };", "JsonConvert.DeserializeObject<Envelope>(json);")]
    [InlineData("if (development) { " + AllowListDefaults + " }", "JsonConvert.DeserializeObject<Envelope>(json);")]
    [InlineData(AllowListDefaults, "JsonSerializer.Create().Deserialize(reader, typeof(Envelope));")]
    [InlineData(AllowListDefaults, "JsonSerializer.Create(new JsonSerializerSettings()).Deserialize(reader, typeof(Envelope));")]
    [InlineData(AllowListDefaults, "new JsonSerializer().Deserialize(reader, typeof(Envelope));")]
    [InlineData(AllowListDefaults, "JsonConvert.DeserializeObject<Envelope>(json, new JsonSerializerSettings { SerializationBinder = new DefaultSerializationBinder() });")]
    [InlineData(AllowListDefaults, "JsonSerializer.CreateDefault(new JsonSerializerSettings { SerializationBinder = new DefaultSerializationBinder() }).Deserialize(reader, typeof(Envelope));")]
    public void Defaults_without_a_binder_conditional_defaults_and_calls_that_ignore_or_override_them_are_sinks(string defaults, string body)
    {
        Assert.Single(Run(body, defaults: defaults));
    }

    private static IReadOnlyList<Finding> Run(string body, string member = "", string? defaults = null)
    {
        var source = $$"""
            using System;
            using System.Collections.Generic;
            using System.IO;
            using Newtonsoft.Json;
            using Newtonsoft.Json.Serialization;

            public class Envelope { [JsonProperty(TypeNameHandling = TypeNameHandling.Auto)] public object? Body { get; set; } }
            public class Derived : Base { }
            public class Base { [JsonProperty(ItemTypeNameHandling = TypeNameHandling.Objects)] public List<object> Parts = new(); }
            public class Plain { public object? Body { get; set; } public DateTime When { get; set; } }
            public class NoneSet { [JsonProperty(TypeNameHandling = TypeNameHandling.None)] public object? Body { get; set; } }
            public class Outer { public Envelope? Inner { get; set; } }
            [JsonObject(ItemTypeNameHandling = TypeNameHandling.All)] public class Items : List<object> { }
            public class KnownTypes : ISerializationBinder { }

            public class Api
            {
                private static readonly JsonSerializerSettings Known = new() { SerializationBinder = new KnownTypes() };

                private static readonly JsonSerializerSettings Open = new();

                private JsonSerializerSettings mutable = new();

                public void M(string json, TextReader reader, Envelope envelope, Type type, JsonSerializerSettings given, JsonSerializer given2)
                {
                    {{body}}
                }

                {{member}}
            }

            {{JsonNetStubs.Source}}
            """;
        var startup = $$"""
            using Newtonsoft.Json;
            using Newtonsoft.Json.Serialization;

            public static class Startup
            {
                public static JsonSerializerSettings Shared = new();

                public static void Configure(bool development)
                {
                    {{defaults}}
                }

                private static JsonSerializerSettings Build() => new() { SerializationBinder = new KnownTypes() };
            }
            """;
        var ctx = MatchFixtures.Context(source, Id, otherFiles: defaults is null ? null : [startup]);
        TaintFlowMatch.Report(ctx, Id, TaintEngine.Rows.Single(row => row.Id == Id).Taint!);
        return ctx.Findings;
    }
}
