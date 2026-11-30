namespace Qlcheck.Tests;

// Minimal Microsoft.Extensions.Options and DependencyInjection types, in their real namespaces: the platform
// references do not include them.
internal static class OptionsStubs
{
    internal const string Source = """
        namespace Microsoft.Extensions.DependencyInjection
        {
            using System;
            using Microsoft.Extensions.Options;

            public interface IServiceCollection
            {
            }

            public static class OptionsServiceCollectionExtensions
            {
                public static OptionsBuilder<TOptions> AddOptions<TOptions>(this IServiceCollection services)
                    where TOptions : class => new(services);

                public static OptionsBuilder<TOptions> AddOptionsWithValidateOnStart<TOptions>(this IServiceCollection services)
                    where TOptions : class => new(services);
            }

            public static class OptionsBuilderExtensions
            {
                public static OptionsBuilder<TOptions> ValidateOnStart<TOptions>(this OptionsBuilder<TOptions> builder)
                    where TOptions : class => builder;
            }

            public static class OptionsBuilderDataAnnotationsExtensions
            {
                public static OptionsBuilder<TOptions> ValidateDataAnnotations<TOptions>(this OptionsBuilder<TOptions> builder)
                    where TOptions : class => builder;
            }
        }

        namespace Microsoft.Extensions.Options
        {
            using System;
            using Microsoft.Extensions.DependencyInjection;

            public class OptionsBuilder<TOptions>
                where TOptions : class
            {
                public OptionsBuilder(IServiceCollection services) => Services = services;

                public IServiceCollection Services { get; }

                public virtual OptionsBuilder<TOptions> Configure(Action<TOptions> configureOptions) => this;

                public virtual OptionsBuilder<TOptions> Validate(Func<TOptions, bool> validation) => this;

                public virtual OptionsBuilder<TOptions> Validate(Func<TOptions, bool> validation, string failureMessage) => this;
            }
        }
        """;
}
