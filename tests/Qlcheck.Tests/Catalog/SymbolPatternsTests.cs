using Qlcheck.Languages.CSharp.Catalog;

namespace Qlcheck.Tests;

public class SymbolPatternsTests
{
    [Fact]
    public void SetMinMax_reports_min_on_a_hash_set()
    {
        var ctx = MatchFixtures.Context(
            "using System.Collections.Generic; class C { int M() { var s = new HashSet<int>(); return s.Min(); } }");
        SymbolPatterns.SetMinMax(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SetMinMax_reports_max_on_a_sorted_set()
    {
        var ctx = MatchFixtures.Context(
            "using System.Collections.Generic; class C { int M() { var s = new SortedSet<int>(); return s.Max(); } }");
        SymbolPatterns.SetMinMax(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SetMinMax_ignores_math_min()
    {
        var ctx = MatchFixtures.Context("class C { int M(int a, int b) => System.Math.Min(a, b); }");
        SymbolPatterns.SetMinMax(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SetMinMax_ignores_int_min()
    {
        var ctx = MatchFixtures.Context("class C { int M(int a, int b) => int.Min(a, b); }");
        SymbolPatterns.SetMinMax(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SetMinMax_ignores_min_on_a_list()
    {
        var ctx = MatchFixtures.Context(
            "using System.Collections.Generic; using System.Linq; "
            + "class C { int M() { var list = new List<int>(); return list.Min(); } }");
        SymbolPatterns.SetMinMax(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void JwtSigning_reports_signing_credentials_construction()
    {
        var ctx = MatchFixtures.Context(
            """
            class SigningCredentials { public SigningCredentials(object key, string algorithm) { } }
            class C { void M(object key) { var creds = new SigningCredentials(key, "HS256"); } }
            """);
        SymbolPatterns.JwtSigning(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void JwtSigning_reports_a_call_on_a_jwt_security_token_handler()
    {
        var ctx = MatchFixtures.Context(
            """
            class JwtSecurityTokenHandler { public string CreateToken(object descriptor) => string.Empty; }
            class C { void M(JwtSecurityTokenHandler handler, object descriptor) { handler.CreateToken(descriptor); } }
            """);
        SymbolPatterns.JwtSigning(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void JwtSigning_ignores_sign_on_an_unrelated_hmac_signer()
    {
        var ctx = MatchFixtures.Context(
            """
            class HmacSigner { public byte[] Sign(byte[] payload) => payload; }
            class C { void M(HmacSigner signer, byte[] payload) { signer.Sign(payload); } }
            """);
        SymbolPatterns.JwtSigning(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoExit_reports_environment_exit()
    {
        var ctx = MatchFixtures.Context("class C { void M() { System.Environment.Exit(1); } }");
        SymbolPatterns.NoExit(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoExit_ignores_an_unrelated_exit_method()
    {
        var ctx = MatchFixtures.Context("class C { void Exit() { } void M() { Exit(); } }");
        SymbolPatterns.NoExit(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoPathResolution_reports_process_start()
    {
        var ctx = MatchFixtures.Context("class C { void M() { System.Diagnostics.Process.Start(\"notepad\"); } }");
        SymbolPatterns.NoPathResolution(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoPathResolution_ignores_an_unrelated_start_method()
    {
        var ctx = MatchFixtures.Context(
            "class Timer { public void Start() { } } class C { void M() { new Timer().Start(); } }");
        SymbolPatterns.NoPathResolution(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoThreadSuspend_reports_thread_suspend()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M() { System.Threading.Thread.CurrentThread.Suspend(); } }");
        SymbolPatterns.NoThreadSuspend(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoThreadSuspend_ignores_an_unrelated_suspend_method()
    {
        var ctx = MatchFixtures.Context(
            "class Worker { public void Suspend() { } } class C { void M() { new Worker().Suspend(); } }");
        SymbolPatterns.NoThreadSuspend(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void PreferAssemblyLoad_reports_assembly_load_from()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M() { System.Reflection.Assembly.LoadFrom(\"path\"); } }");
        SymbolPatterns.PreferAssemblyLoad(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void PreferAssemblyLoad_ignores_an_unrelated_load_from_method()
    {
        var ctx = MatchFixtures.Context(
            "class Loader { public void LoadFrom(string path) { } } class C { void M() { new Loader().LoadFrom(\"path\"); } }");
        SymbolPatterns.PreferAssemblyLoad(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoDebugInProduction_reports_debugger_launch()
    {
        var ctx = MatchFixtures.Context("class C { void M() { System.Diagnostics.Debugger.Launch(); } }");
        SymbolPatterns.NoDebugInProduction(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoDebugInProduction_ignores_an_unrelated_launch_method()
    {
        var ctx = MatchFixtures.Context(
            "class Rocket { public void Launch() { } } class C { void M() { new Rocket().Launch(); } }");
        SymbolPatterns.NoDebugInProduction(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void UnpredictableRandom_reports_random_next()
    {
        var ctx = MatchFixtures.Context("class C { void M() { var r = new System.Random(); r.Next(); } }");
        SymbolPatterns.UnpredictableRandom(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void UnpredictableRandom_ignores_an_unrelated_next_method()
    {
        var ctx = MatchFixtures.Context(
            "class LinkedListNode { public LinkedListNode Next() => this; } class C { void M() { new LinkedListNode().Next(); } }");
        SymbolPatterns.UnpredictableRandom(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void HttpClientFactoryCreate_reports_a_call_on_the_factory_interface()
    {
        var ctx = MatchFixtures.Context(
            """
            interface IHttpClientFactory { object CreateClient(); }
            class C { void M(IHttpClientFactory factory) { factory.CreateClient(); } }
            """);
        SymbolPatterns.HttpClientFactoryCreate(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void HttpClientFactoryCreate_ignores_an_unrelated_create_client_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Builder { public Builder CreateClient() => this; }
            class C { void M(Builder b) { b.CreateClient(); } }
            """);
        SymbolPatterns.HttpClientFactoryCreate(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ProducesResponseType_reports_ok_on_a_controller_base()
    {
        var ctx = MatchFixtures.Context(
            """
            class ControllerBase { protected object Ok(object value) => value; }
            class MyController : ControllerBase { object M() => Ok(1); }
            """);
        SymbolPatterns.ProducesResponseType(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ProducesResponseType_ignores_an_unrelated_ok_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Result { public static Result Ok(object value) => new Result(); }
            class C { void M() { Result.Ok(1); } }
            """);
        SymbolPatterns.ProducesResponseType(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoInterfaceCast_reports_get_type_on_an_interface_receiver()
    {
        var ctx = MatchFixtures.Context(
            "interface IFoo { } class Foo : IFoo { } class C { void M(IFoo f) { var t = f.GetType(); } }");
        SymbolPatterns.NoInterfaceCast(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoInterfaceCast_ignores_get_type_on_a_concrete_receiver()
    {
        var ctx = MatchFixtures.Context("class Foo { } class C { void M(Foo f) { var t = f.GetType(); } }");
        SymbolPatterns.NoInterfaceCast(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SimplifyTypeCheck_reports_get_type_compared_to_typeof()
    {
        var ctx = MatchFixtures.Context("class Foo { } class C { bool M(object o) => o.GetType() == typeof(Foo); }");
        SymbolPatterns.SimplifyTypeCheck(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SimplifyTypeCheck_ignores_an_is_pattern()
    {
        var ctx = MatchFixtures.Context("class Foo { } class C { bool M(object o) => o is Foo; }");
        SymbolPatterns.SimplifyTypeCheck(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoReferenceEqualsValue_reports_value_type_arguments()
    {
        var ctx = MatchFixtures.Context("class C { bool M(int a, int b) => object.ReferenceEquals(a, b); }");
        SymbolPatterns.NoReferenceEqualsValue(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoReferenceEqualsValue_ignores_reference_type_arguments()
    {
        var ctx = MatchFixtures.Context("class C { bool M(object a, object b) => object.ReferenceEquals(a, b); }");
        SymbolPatterns.NoReferenceEqualsValue(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void RedundantNullableCompare_reports_has_value_compared_to_true()
    {
        var ctx = MatchFixtures.Context("class C { bool M(int? x) => x.HasValue == true; }");
        SymbolPatterns.RedundantNullableCompare(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void RedundantNullableCompare_ignores_a_plain_has_value_check()
    {
        var ctx = MatchFixtures.Context("class C { bool M(int? x) => x.HasValue; }");
        SymbolPatterns.RedundantNullableCompare(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoTypeOnType_reports_get_type_on_a_system_type_receiver()
    {
        var ctx = MatchFixtures.Context("class C { System.Type M(System.Type t) => t.GetType(); }");
        SymbolPatterns.NoTypeOnType(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoTypeOnType_ignores_get_type_on_an_unrelated_receiver()
    {
        var ctx = MatchFixtures.Context("class Foo { } class C { System.Type M(Foo f) => f.GetType(); }");
        SymbolPatterns.NoTypeOnType(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NormalizeUppercase_reports_to_lower_on_a_string()
    {
        var ctx = MatchFixtures.Context("class C { string M(string s) => s.ToLower(); }");
        SymbolPatterns.NormalizeUppercase(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NormalizeUppercase_ignores_to_lower_on_an_unrelated_type()
    {
        var ctx = MatchFixtures.Context("class Widget { public Widget ToLower() => this; } class C { void M(Widget w) { w.ToLower(); } }");
        SymbolPatterns.NormalizeUppercase(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void StringCulture_reports_to_lower_on_a_string()
    {
        var ctx = MatchFixtures.Context("class C { string M(string s) => s.ToLower(); }");
        SymbolPatterns.StringCulture(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void StringCulture_ignores_to_lower_on_an_unrelated_type()
    {
        var ctx = MatchFixtures.Context("class Widget { public Widget ToLower() => this; } class C { void M(Widget w) { w.ToLower(); } }");
        SymbolPatterns.StringCulture(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoExplicitForeachCast_reports_enumerable_cast_as_a_foreach_source()
    {
        var ctx = MatchFixtures.Context(
            """
            using System.Collections;
            using System.Linq;
            class C { void M(IEnumerable items) { foreach (var item in items.Cast<int>()) { } } }
            """);
        SymbolPatterns.NoExplicitForeachCast(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoExplicitForeachCast_ignores_an_unrelated_cast_method()
    {
        var ctx = MatchFixtures.Context(
            """
            class Caster { public Caster Cast<T>() => this; }
            class C { void M(Caster c) { foreach (var item in c.Cast<int>()) { } } }
            """);
        SymbolPatterns.NoExplicitForeachCast(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void SumOverflowCheck_reports_enumerable_sum_inside_unchecked()
    {
        var ctx = MatchFixtures.Context(
            """
            using System.Collections.Generic;
            using System.Linq;
            class C { int M(List<int> items) { unchecked { return items.Sum(); } } }
            """);
        SymbolPatterns.SumOverflowCheck(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void SumOverflowCheck_ignores_enumerable_sum_outside_unchecked()
    {
        var ctx = MatchFixtures.Context(
            """
            using System.Collections.Generic;
            using System.Linq;
            class C { int M(List<int> items) => items.Sum(); }
            """);
        SymbolPatterns.SumOverflowCheck(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ConsumeValueTask_reports_as_task_on_a_value_task()
    {
        var ctx = MatchFixtures.Context(
            "class C { System.Threading.Tasks.Task M(System.Threading.Tasks.ValueTask vt) => vt.AsTask(); }");
        SymbolPatterns.ConsumeValueTask(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ConsumeValueTask_ignores_an_unrelated_as_task_method()
    {
        var ctx = MatchFixtures.Context("class Wrapper { public Wrapper AsTask() => this; } class C { void M(Wrapper w) { w.AsTask(); } }");
        SymbolPatterns.ConsumeValueTask(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoBlockingAsync_reports_get_result_on_a_task_awaiter()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(System.Runtime.CompilerServices.TaskAwaiter<int> awaiter) => awaiter.GetResult(); }");
        SymbolPatterns.NoBlockingAsync(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoBlockingAsync_ignores_an_unrelated_get_result_method()
    {
        var ctx = MatchFixtures.Context("class Widget { public int GetResult() => 0; } class C { int M(Widget w) => w.GetResult(); }");
        SymbolPatterns.NoBlockingAsync(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Theory]
    [InlineData("Function(\"Run\")", "void Run() => _task.Wait();")]
    [InlineData("FunctionName(\"Run\")", "void Run() => _task.Wait();")]
    [InlineData("Function(\"Run\")", "void Run() => _task.Wait(1000);")]
    [InlineData("Function(\"Run\")", "int Run() => _value.Result;")]
    [InlineData("Function(\"Run\")", "void Run() => Task.WaitAll(_task, _value);")]
    [InlineData("Function(\"Run\")", "void Run() => Task.WaitAny(_task, _value);")]
    [InlineData("Function(\"Run\")", "void Run() => Helper(); void Helper() => _task.Wait();")]
    public void NoBlockingAsyncFunction_reports_a_blocking_wait_in_an_azure_function_class(string attribute, string members)
    {
        var finding = Assert.Single(RunFunctionClass(SymbolPatterns.NoBlockingAsyncFunction, attribute, members));

        Assert.StartsWith("message", finding.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("void Run() => _task.Wait();")]
    [InlineData("int Run() => _value.Result;")]
    public void NoBlockingAsyncFunction_ignores_blocking_outside_an_azure_function_class(string members)
    {
        Assert.Empty(RunFunctionClass(SymbolPatterns.NoBlockingAsyncFunction, null, members));
    }

    [Theory]
    [InlineData("void Run() => _task.GetAwaiter().GetResult();")]
    [InlineData("void Run() => new Timer().Wait();")]
    [InlineData("int Run() => new Lazyish().Result;")]
    [InlineData("void Run() => new System.Threading.SemaphoreSlim(1).Wait();")]
    public void NoBlockingAsyncFunction_ignores_other_waits_in_an_azure_function_class(string members)
    {
        Assert.Empty(RunFunctionClass(SymbolPatterns.NoBlockingAsyncFunction, "Function(\"Run\")", members));
    }

    [Fact]
    public void ReuseClient_reports_send_async_on_an_http_client_in_an_azure_function()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                [FunctionName("Run")]
                System.Threading.Tasks.Task M(System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request) =>
                    client.SendAsync(request);
            }
            """);
        SymbolPatterns.ReuseClient(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void ReuseClient_ignores_an_unrelated_send_async_method()
    {
        var ctx = MatchFixtures.Context(
            "class Bus { public void SendAsync(object message) { } } class C { [FunctionName(\"Run\")] void M(Bus bus, object message) => bus.SendAsync(message); }");
        SymbolPatterns.ReuseClient(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void ReuseClient_ignores_an_http_client_outside_an_azure_function()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                System.Threading.Tasks.Task M(System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request) =>
                    client.SendAsync(request);
            }
            """);
        SymbolPatterns.ReuseClient(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoReflectionAccessibility_reports_get_field_with_non_public_binding_flags()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                System.Reflection.FieldInfo M(System.Type t) =>
                    t.GetField("secret", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            }
            """);
        SymbolPatterns.NoReflectionAccessibility(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoReflectionAccessibility_ignores_get_field_with_public_binding_flags()
    {
        var ctx = MatchFixtures.Context(
            """
            class C
            {
                System.Reflection.FieldInfo M(System.Type t) =>
                    t.GetField("visible", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            }
            """);
        SymbolPatterns.NoReflectionAccessibility(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void CheckStreamRead_reports_a_discarded_read_result()
    {
        var ctx = MatchFixtures.Context(
            "class C { void M(System.IO.Stream stream, byte[] buffer) { stream.Read(buffer, 0, buffer.Length); } }");
        SymbolPatterns.CheckStreamRead(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void CheckStreamRead_ignores_a_used_read_result()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(System.IO.Stream stream, byte[] buffer) => stream.Read(buffer, 0, buffer.Length); }");
        SymbolPatterns.CheckStreamRead(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_reports_value_on_a_nullable()
    {
        var ctx = MatchFixtures.Context("class C { int M(int? x) => x.Value; }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_get_value_or_default()
    {
        var ctx = MatchFixtures.Context("class C { int M(int? x) => x.GetValueOrDefault(); }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_a_ternary_guarded_by_is_not_null()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) => x is not null ? x.Value : 0; }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_an_if_guarded_by_has_value()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) { if (x.HasValue) { return x.Value; } return 0; } }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_an_and_chain_guarded_by_not_null()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(bool flag, int? x) => flag && x != null ? x.Value : 0; }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_a_ternary_whenfalse_guarded_by_equals_null()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) => x == null ? 0 : x.Value; }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_an_else_branch_guarded_by_equals_null()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) { if (x == null) { return 0; } else { return x.Value; } } }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_an_or_chain_guarded_by_equals_null()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) => x == null || x.Value > 0; }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_ignores_an_early_return_guard_clause()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) { if (!x.HasValue) return 0; return x.Value; } }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void NoEmptyNullableAccess_reports_access_after_an_unrelated_preceding_statement()
    {
        var ctx = MatchFixtures.Context(
            "class C { int M(int? x) { System.Console.WriteLine(); return x.Value; } }");
        SymbolPatterns.NoEmptyNullableAccess(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Theory]
    [InlineData("using System.Diagnostics; class C { void M() => Trace.WriteLine(\"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M() => Trace.Write(\"x\"); }")]
    [InlineData("class C { void M() => System.Diagnostics.Trace.WriteLine(\"x\"); }")]
    [InlineData("using static System.Diagnostics.Trace; class C { void M() => WriteLine(\"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M(bool flag) => Trace.WriteIf(flag, \"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M(TraceSwitch sw) => Trace.WriteLineIf(sw.TraceInfo, \"x\"); }")]
    [InlineData("using static System.Diagnostics.Trace; class C { void M() => WriteLineIf(true, \"x\"); }")]
    public void TraceWrite_reports_trace_write_write_line_and_their_if_forms(string source)
    {
        var ctx = MatchFixtures.Context(source);
        SymbolPatterns.TraceWrite(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Theory]
    [InlineData("using System.Diagnostics; class C { void M() => Debug.WriteLine(\"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M() => Debug.WriteIf(true, \"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M() => Debug.WriteLineIf(true, \"x\"); }")]
    [InlineData("using System.Diagnostics; class C { void M() => Trace.Flush(); }")]
    [InlineData("using System.Diagnostics; class C { void M() => Trace.TraceInformation(\"x\"); }")]
    [InlineData("class Trace { public static void WriteLine(string s) { } } class C { void M() => Trace.WriteLine(\"x\"); }")]
    public void TraceWrite_ignores_debug_other_trace_methods_and_a_user_trace_type(string source)
    {
        var ctx = MatchFixtures.Context(source);
        SymbolPatterns.TraceWrite(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    [Fact]
    public void LdapAuthenticated_reports_bind_on_a_directory_entry()
    {
        var ctx = MatchFixtures.Context(
            "class DirectoryEntry { public void Bind() { } } class C { void M(DirectoryEntry entry) => entry.Bind(); }");
        SymbolPatterns.LdapAuthenticated(ctx, MatchFixtures.Id);
        Assert.Single(ctx.Findings);
    }

    [Fact]
    public void LdapAuthenticated_ignores_an_unrelated_bind_method()
    {
        var ctx = MatchFixtures.Context("class Rope { public void Bind() { } } class C { void M(Rope r) => r.Bind(); }");
        SymbolPatterns.LdapAuthenticated(ctx, MatchFixtures.Id);
        Assert.Empty(ctx.Findings);
    }

    private static IReadOnlyList<Finding> RunFunctionClass(Action<WalkContext, string> apply, string? attribute, string members)
    {
        var marked = attribute is null ? members : $"[{attribute}] {members}";
        var ctx = MatchFixtures.Context($$"""
            using System.Threading.Tasks;

            class FunctionAttribute : System.Attribute { public FunctionAttribute(string name) { } }

            class FunctionNameAttribute : System.Attribute { public FunctionNameAttribute(string name) { } }

            class Timer { public void Wait() { } }

            class Lazyish { public int Result => 0; }

            class C
            {
                private readonly Task _task = Task.CompletedTask;

                private readonly Task<int> _value = Task.FromResult(1);

                {{marked}}
            }
            """);
        apply(ctx, MatchFixtures.Id);
        return ctx.Findings;
    }
}
