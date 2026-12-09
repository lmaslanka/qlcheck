namespace Qlcheck.Tests;

// Minimal ASP.NET Core types for fixtures and pattern tests, in the real namespaces and with the real parameter names
// (checked against the 10.0 reference pack): the platform references do not include ASP.NET Core. The real shared framework
// ships Microsoft.Extensions.Options and DependencyInjection.Abstractions, so this source starts with OptionsStubs and a
// test that needs both uses this one alone.
internal static class AspNetCoreStubs
{
    internal const string Source = OptionsStubs.Source + "\n\n" + """
        namespace Microsoft.AspNetCore.Mvc.Routing
        {
            public interface IRouteTemplateProvider { string? Template { get; } }
            public interface IActionHttpMethodProvider { }
            public abstract class HttpMethodAttribute : System.Attribute, IRouteTemplateProvider, IActionHttpMethodProvider
            {
                protected HttpMethodAttribute() { }
                protected HttpMethodAttribute(string template) => Template = template;
                public string? Template { get; }
                public string? Name { get; set; }
            }
        }

        namespace Microsoft.AspNetCore.Mvc.ModelBinding
        {
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class BindRequiredAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class BindNeverAttribute : System.Attribute { }
        }

        namespace Microsoft.AspNetCore.Mvc
        {
            using Microsoft.AspNetCore.Mvc.Routing;

            public interface IActionResult { }
            public sealed class OkResult : IActionResult { }
            public abstract class ControllerBase
            {
                public Microsoft.AspNetCore.Http.HttpContext HttpContext { get; } = new();
                public Microsoft.AspNetCore.Http.HttpRequest Request => HttpContext.Request;
                [NonAction] public OkResult Ok() => new();
                [NonAction] public OkResult Ok(object? value) => new();
            }
            public abstract class Controller : ControllerBase { }
            [System.AttributeUsage(System.AttributeTargets.Assembly | System.AttributeTargets.Class, Inherited = true)]
            public sealed class ApiControllerAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Method)]
            public sealed class NonActionAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
            public class RouteAttribute : System.Attribute, IRouteTemplateProvider
            {
                public RouteAttribute(string template) => Template = template;
                public string Template { get; }
            }
            public sealed class HttpGetAttribute : HttpMethodAttribute { public HttpGetAttribute() { } public HttpGetAttribute(string template) : base(template) { } }
            public sealed class HttpPostAttribute : HttpMethodAttribute { public HttpPostAttribute() { } public HttpPostAttribute(string template) : base(template) { } }
            public sealed class HttpPutAttribute : HttpMethodAttribute { public HttpPutAttribute() { } public HttpPutAttribute(string template) : base(template) { } }
            public sealed class HttpDeleteAttribute : HttpMethodAttribute { public HttpDeleteAttribute() { } public HttpDeleteAttribute(string template) : base(template) { } }
            public sealed class AcceptVerbsAttribute : System.Attribute, IRouteTemplateProvider, IActionHttpMethodProvider
            {
                public AcceptVerbsAttribute(params string[] methods) { }
                public string? Route { get; set; }
                string? IRouteTemplateProvider.Template => Route;
            }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class FromBodyAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class FromQueryAttribute : System.Attribute { public string? Name { get; set; } }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class FromFormAttribute : System.Attribute { public string? Name { get; set; } }
            [System.AttributeUsage(System.AttributeTargets.Property | System.AttributeTargets.Parameter)]
            public sealed class FromRouteAttribute : System.Attribute { public string? Name { get; set; } }
            [System.AttributeUsage(System.AttributeTargets.Parameter)]
            public sealed class FromServicesAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class IgnoreAntiforgeryTokenAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class ValidateAntiForgeryTokenAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class DisableRequestSizeLimitAttribute : System.Attribute { }
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class RequestSizeLimitAttribute : System.Attribute { public RequestSizeLimitAttribute(long bytes) { } }
            public class MvcOptions { public Filters.FilterCollection Filters { get; } = new(); }
        }

        namespace Microsoft.AspNetCore.Mvc.Filters
        {
            public class FilterCollection : System.Collections.ObjectModel.Collection<object>
            {
                public object Add<TFilterType>() => new();
            }
        }

        namespace Microsoft.AspNetCore.Antiforgery
        {
            [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Method)]
            public sealed class RequireAntiforgeryTokenAttribute : System.Attribute { public RequireAntiforgeryTokenAttribute(bool required = true) { } }
        }

        namespace Microsoft.AspNetCore.Http
        {
            public delegate System.Threading.Tasks.Task RequestDelegate(HttpContext context);
            public interface IQueryCollection { string this[string key] { get; } bool TryGetValue(string key, out string value); }
            public interface IFormCollection { string this[string key] { get; } bool TryGetValue(string key, out string value); }
            public interface IHeaderDictionary
            {
                string this[string key] { get; set; }
                void Append(string key, string value);
                void Add(string key, string value);
                bool ContainsKey(string key);
                bool TryAdd(string key, string value);
                string ContentSecurityPolicy { get; set; }
                string AccessControlAllowOrigin { get; set; }
                string AccessControlAllowCredentials { get; set; }
                string Origin { get; set; }
            }
            public abstract class HttpRequest
            {
                public abstract IQueryCollection Query { get; }
                public abstract IFormCollection Form { get; }
                public abstract IHeaderDictionary Headers { get; }
                public abstract System.IO.Stream Body { get; }
                public abstract PathString Path { get; }
            }
            public readonly struct PathString : System.IEquatable<PathString>
            {
                public PathString(string? value) => Value = value;
                public string? Value { get; }
                public bool Equals(PathString other) => Value == other.Value;
                public override bool Equals(object? obj) => obj is PathString other && Equals(other);
                public override int GetHashCode() => Value?.GetHashCode() ?? 0;
                public static bool operator ==(PathString left, PathString right) => left.Equals(right);
                public static bool operator !=(PathString left, PathString right) => !left.Equals(right);
                public static implicit operator PathString(string? s) => new(s);
            }
            public class HttpContext { public HttpRequest Request { get; } = null!; public HttpResponse Response { get; } = null!; }
            public abstract class HttpResponse { public abstract IResponseCookies Cookies { get; } public abstract IHeaderDictionary Headers { get; } }
            public interface IResponseCookies
            {
                void Append(string key, string value);
                void Append(string key, string value, CookieOptions options);
                void Delete(string key);
                void Delete(string key, CookieOptions options);
            }
            public class CookieOptions
            {
                public CookieOptions() { }
                public CookieOptions(CookieOptions options) { }
                public bool HttpOnly { get; set; }
                public bool Secure { get; set; }
                public string? Path { get; set; }
                public System.DateTimeOffset? Expires { get; set; }
            }
            public class CookieBuilder { public bool HttpOnly { get; set; } public string? Name { get; set; } }
            public enum CookieSecurePolicy { SameAsRequest, Always, None }
            [System.AttributeUsage(System.AttributeTargets.Parameter)]
            public sealed class AsParametersAttribute : System.Attribute { }
        }

        namespace Microsoft.AspNetCore.CookiePolicy
        {
            public enum HttpOnlyPolicy { None, Always }
        }

        namespace Microsoft.Extensions.DependencyInjection
        {
            public static class CookiePolicyServiceCollectionExtensions
            {
                public static IServiceCollection AddCookiePolicy(this IServiceCollection services, System.Action<Microsoft.AspNetCore.Builder.CookiePolicyOptions> configureOptions) => services;
            }
        }

        namespace Microsoft.Net.Http.Headers
        {
            public static class HeaderNames
            {
                public static readonly string ContentSecurityPolicy = "Content-Security-Policy";
                public static readonly string ContentSecurityPolicyReportOnly = "Content-Security-Policy-Report-Only";
                public static readonly string AccessControlAllowOrigin = "Access-Control-Allow-Origin";
                public static readonly string AccessControlAllowCredentials = "Access-Control-Allow-Credentials";
                public static readonly string Origin = "Origin";
            }
        }

        namespace Microsoft.AspNetCore.Routing
        {
            public interface IEndpointRouteBuilder { }
            public sealed class RouteGroupBuilder : IEndpointRouteBuilder { }
        }

        namespace Microsoft.AspNetCore.Builder
        {
            using Microsoft.AspNetCore.Routing;

            public sealed class WebApplication : IEndpointRouteBuilder
            {
                public static WebApplication Create(string[]? args = null) => new();
                public void Run() { }
            }
            public interface IApplicationBuilder { }
            public class CookiePolicyOptions
            {
                public Microsoft.AspNetCore.CookiePolicy.HttpOnlyPolicy HttpOnly { get; set; }
                public Microsoft.AspNetCore.Http.CookieSecurePolicy Secure { get; set; }
            }
            public static class CookiePolicyAppBuilderExtensions
            {
                public static IApplicationBuilder UseCookiePolicy(this IApplicationBuilder app) => app;
                public static IApplicationBuilder UseCookiePolicy(this IApplicationBuilder app, CookiePolicyOptions options) => app;
            }
            public interface IEndpointConventionBuilder { }
            public sealed class RouteHandlerBuilder : IEndpointConventionBuilder { }
            public static class RoutingEndpointConventionBuilderExtensions
            {
                public static TBuilder DisableAntiforgery<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder => builder;
            }
            public static class EndpointRouteBuilderExtensions
            {
                public static RouteHandlerBuilder MapGet(this IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) => new();
                public static RouteHandlerBuilder MapPost(this IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) => new();
                public static RouteGroupBuilder MapGroup(this IEndpointRouteBuilder endpoints, string prefix) => new();
            }
        }
        """;
}
