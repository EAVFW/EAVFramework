using Microsoft.CodeAnalysis;

namespace EAVFramework.SourceGenerator.Tests;

[TestClass]
public class RegistrationAnalyzerTests
{
    private const string Attribute = "[PluginRegistration(EntityPluginExecution.PreOperation, EntityPluginOperation.Create)]";
    private const string Body = " : IPlugin<DynamicContext, DynamicEntity> { public Task Execute(PluginContext<DynamicContext, DynamicEntity> context) => Task.CompletedTask; }";
    private const string Configuration = "namespace Crm.BusinessLogic { public class PluginConfiguration { } }\n";
    private const string Discovery = ".WithPluginsDiscovery<Crm.BusinessLogic.PluginConfiguration>()";

    private static MetadataReference Logic(string code, string folder = "obj/Debug/net10.0/ref") =>
        Analyzed.Compile("Crm.BusinessLogic", code + "\n" + Configuration).Build(folder);

    private static string Startup(string calls, string more = "") => $$"""
        public class Startup { public void Configure(IEAVFrameworkBuilder builder) => builder{{calls}}; }
        {{more}}
        """;

    private static Task<Diagnostic[]> RunAsync(string startup, params MetadataReference[] projects) =>
        Analyzed.RunAsync(Analyzed.Compile("Crm.Portal", startup, projects));

    [TestMethod]
    public async Task A_plugin_without_the_attribute_never_runs()
    {
        var found = await RunAsync(Startup(Discovery), Logic($"public class SetNumber{Body}"));
        Assert.AreEqual("EAVFW001", found.Single().Id);
        Assert.AreEqual(
            "SetNumber: this plugin never runs, because it has no [PluginRegistration] (project 'Crm.BusinessLogic'). Add [PluginRegistration(...)] with execution, operation and mode.",
            found.Single().GetMessage());
    }

    [TestMethod]
    public async Task Says_so_when_the_call_is_in_a_generated_file()
    {
        // The template has it in Startup.g.cs.
        var app = Analyzed.CompileFile("Crm.Portal", "Startup.g.cs", Startup(Discovery), Logic($"public class SetNumber{Body}"));
        Assert.AreEqual("EAVFW001", (await Analyzed.RunAsync(app)).Single().Id);
    }

    [TestMethod]
    public async Task A_plugin_in_a_project_where_nobody_looks_never_runs()
    {
        var found = await RunAsync(Startup(Discovery, $"{Attribute} public class SetNumber{Body}"), Logic(""));
        Assert.AreEqual(
            "SetNumber: this plugin never runs, because it is in the project 'Crm.Portal', where nobody looks. Call WithPluginsDiscovery with a type from 'Crm.Portal', e.g. .WithPluginsDiscovery<SetNumber>().",
            found.Single().GetMessage());
        Assert.IsTrue(found.Single().Location.IsInSource);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(".AddPlugin<SetNumber, DynamicContext, DynamicEntity>(EntityPluginExecution.PreOperation, EntityPluginOperation.Create)")]
    public async Task A_plugin_that_is_registered_is_right(string call)
    {
        var attribute = call == "" ? Attribute : "";
        var found = await RunAsync(Startup(Discovery + call), Logic($"{attribute} public class SetNumber{Body}"));
        Assert.AreEqual(0, found.Length);
    }

    [TestMethod]
    public async Task Naming_a_plugin_needs_the_attribute()
    {
        const string call = ".AddPlugin(typeof(SetNumber))";
        Assert.AreEqual(0, (await RunAsync(Startup(Discovery + call, $"{Attribute} public class SetNumber{Body}"), Logic(""))).Length);
        Assert.AreEqual(1, (await RunAsync(Startup(Discovery + call, $"public class SetNumber{Body}"), Logic(""))).Length);
    }

    [TestMethod]
    public async Task Leaves_what_can_be_registered_where_it_cannot_be_seen()
    {
        var extension = "public static class CrmExtensions { public static void AddCrm(this IEAVFrameworkBuilder builder) { } }";
        Assert.AreEqual(0, (await RunAsync(Startup(Discovery), Logic($"public class SetNumber{Body} {extension}"))).Length);
        Assert.AreEqual(0, (await RunAsync(Startup(Discovery), Logic($"public class SetNumber{Body}", "lib/net10.0"))).Length, "a package");
        Assert.AreEqual(0, (await RunAsync($"public class SetNumber{Body}")).Length, "not the project of the app");
        Assert.AreEqual(0, (await RunAsync(Startup(Discovery), Logic($"public abstract class SetNumber{Body}"))).Length);
    }

    private const string Workflows = """
        public interface IWorkflow { }
        public class CloseDeal : IWorkflow { }
        public class SendOffer : IWorkflow { }
        public static class Extensions { public static IServiceCollection AddWorkflow<T>(this IServiceCollection services) => services; }
        """;

    private static Task<Diagnostic[]> RunWorkflowAsync(string workflow, string calls = ".Services.AddWorkflow<SendOffer>()")
    {
        var manifest = $$"""
            {
              "entities": {
                "Deal": { "forms": { "Main form": { "ribbon": { "close": {
                  "workflow": {{workflow}}
                } } } } }
              }
            }
            """;
        var code = Startup(".AddPlugin(typeof(object))" + calls, Workflows + "public class App { void A(IEAVFrameworkBuilder b) => b.WithPluginsDiscovery<App>(); }");
        return Analyzed.RunAsync(Analyzed.Compile("Crm.Portal", code), manifest);
    }

    [TestMethod]
    public async Task A_workflow_in_the_manifest_must_be_registered()
    {
        var found = await RunWorkflowAsync("\"CloseDeal\"");
        Assert.AreEqual("EAVFW005", found.Single().Id);
        Assert.AreEqual(
            "entities/Deal/forms/Main form/ribbon/close/workflow: no workflow with the name 'CloseDeal' is registered, so the server cannot start it. Add .AddWorkflow<CloseDeal>() in Startup.cs, or write one of: SendOffer.",
            found.Single().GetMessage());
        Assert.AreEqual(3, found.Single().Location.GetLineSpan().StartLinePosition.Line);
    }

    [TestMethod]
    public async Task A_workflow_that_does_not_exist_must_be_made()
    {
        var found = await RunWorkflowAsync("\"CloseDeel\"", "");
        StringAssert.EndsWith(found.Single().GetMessage(),
            "Make a class CloseDeel that implements IWorkflow, and add .AddWorkflow<CloseDeel>() in Startup.cs.");
    }

    [TestMethod]
    [DataRow("\"SendOffer\"")]
    [DataRow("\"sendoffer\"")]
    [DataRow("\"6e1e5a2e-3a53-4f0e-8b7b-3f1e3d7e4a11\"")]
    [DataRow("\"@variables('name')\"")]
    [DataRow("{ \"actions\": {} }")]
    public async Task Leaves_other_workflows(string workflow) =>
        Assert.AreEqual(0, (await RunWorkflowAsync(workflow)).Length);
}
