using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public sealed class JsonTypeNameHandlingPatternTests
{
    private const string Stubs = """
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
            public class JsonSerializer
            {
                public TypeNameHandling TypeNameHandling { get; set; }
                public Serialization.ISerializationBinder? SerializationBinder { get; set; }
            }
            public static class JsonConvert { public static System.Func<JsonSerializerSettings>? DefaultSettings { get; set; } }
            [System.AttributeUsage(System.AttributeTargets.Property)]
            public sealed class JsonPropertyAttribute : System.Attribute { public TypeNameHandling TypeNameHandling { get; set; } }
        }

        namespace Microsoft.AspNetCore.Mvc
        {
            public class MvcNewtonsoftJsonOptions { public Newtonsoft.Json.JsonSerializerSettings SerializerSettings { get; } = new(); }
        }
        """;

    [Theory]
    [InlineData("var s = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto };", "TypeNameHandling = TypeNameHandling.Auto")]
    [InlineData("var s = new JsonSerializerSettings(); s.TypeNameHandling = TypeNameHandling.All;", "s.TypeNameHandling = TypeNameHandling.All")]
    [InlineData("AddNewtonsoftJson(o => o.SerializerSettings.TypeNameHandling = TypeNameHandling.Objects);", "o.SerializerSettings.TypeNameHandling")]
    [InlineData("JsonConvert.DefaultSettings = () => new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto, SerializationBinder = new DefaultSerializationBinder() };", "TypeNameHandling = TypeNameHandling.Auto")]
    public void Apply_reports_type_names_without_an_allow_list_binder(string statement, string reported)
    {
        var (source, findings) = Run(statement);

        Assert.Equal(MatchFixtures.ColumnOfLast(source, reported), Assert.Single(findings).Column);
    }

    [Theory]
    [InlineData("var s = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.None };")]
    [InlineData("var s = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto, SerializationBinder = new KnownTypes() };")]
    [InlineData("var s = new JsonSerializerSettings { TypeNameHandling = TypeNameHandling.Auto }; s.SerializationBinder = new KnownTypes();")]
    [InlineData("AddNewtonsoftJson(o => { o.SerializerSettings.TypeNameHandling = TypeNameHandling.Auto; o.SerializerSettings.SerializationBinder = new KnownTypes(); });")]
    [InlineData("var s = new JsonSerializerSettings { TypeNameHandling = handling };")]
    public void Apply_skips_none_allow_list_binders_and_unknown_values(string statement)
    {
        Assert.Empty(Run(statement).Findings);
    }

    [Fact]
    public void Apply_skips_attribute_level_settings()
    {
        Assert.Empty(Run(string.Empty, "[JsonProperty(TypeNameHandling = TypeNameHandling.All)] public object? Payload { get; set; }").Findings);
    }

    private static (string Source, IReadOnlyList<Finding> Findings) Run(string statement, string member = "")
    {
        var source = $$"""
            using System;
            using Microsoft.AspNetCore.Mvc;
            using Newtonsoft.Json;
            using Newtonsoft.Json.Serialization;

            class KnownTypes : ISerializationBinder { }

            class Startup
            {
                {{member}}

                void Configure(TypeNameHandling handling)
                {
                    {{statement}}
                }

                static void AddNewtonsoftJson(Action<MvcNewtonsoftJsonOptions> configure) { }
            }

            {{Stubs}}
            """;
        var ctx = MatchFixtures.Context(source);
        JsonTypeNameHandlingPattern.Apply(ctx, MatchFixtures.Id);
        return (source, ctx.Findings);
    }
}
