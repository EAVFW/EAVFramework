namespace EAVFramework.SourceGenerator.Tests;

[TestClass]
public class PluginAnalyzerTests
{
    /// <summary>A plugin with one line of code in it.</summary>
    private static string Plugin(string registration, string line) => $$"""
        {{registration}}
        public class SetNumber(EAVDBContext<DynamicContext> db) : IPlugin<DynamicContext, DynamicEntity>
        {
            public async Task Execute(PluginContext<DynamicContext, DynamicEntity> context)
            {
                {{line}}
                await Task.CompletedTask;
            }
        }
        """;

    private const string Sync = "[PluginRegistration(EntityPluginExecution.PreOperation, EntityPluginOperation.Create)]";
    private const string Async = "[PluginRegistration(EntityPluginExecution.PostOperation, EntityPluginOperation.Create, 0, EntityPluginMode.Async)]";

    /// <summary>Code of an endpoint or a workflow.</summary>
    private static string Service(string line) => $$"""
        public class CloseDeal
        {
            public async Task<object> RunAsync(EAVDBContext<DynamicContext> db, ClaimsPrincipal user)
            {
                {{line}}
                return null;
            }
        }
        """;

    [TestMethod]
    public async Task An_attribute_needs_a_plugin()
    {
        var found = await Analyzed.RunAsync($"{Sync}\npublic class SetNumber {{ }}");
        Assert.AreEqual("EAVFW002", found.Single().Id);
        Assert.AreEqual(
            "SetNumber: the attribute [PluginRegistration] needs a class that implements IPlugin<DynamicContext, {Entity}>. The app does not start without it. Add the interface, or remove the attribute.",
            found.Single().GetMessage());
        Assert.AreEqual(9, found.Single().Location.GetLineSpan().StartLinePosition.Line);
    }

    [TestMethod]
    public async Task A_plugin_with_the_interface_from_a_base_class_is_right()
    {
        var code = Plugin("", "") + $"\n{Sync}\npublic class Child(EAVDBContext<DynamicContext> db) : SetNumber(db) {{ }}";
        Assert.AreEqual(0, (await Analyzed.RunAsync(code)).Length);
    }

    [TestMethod]
    [DataRow("await db.SaveChangesAsync(user);")]
    [DataRow("await db.SaveChangesAsync(user).ConfigureAwait(false);")]
    [DataRow("db.SaveChangesAsync(user);")]
    public async Task The_result_of_a_save_is_needed(string line)
    {
        var found = await Analyzed.RunAsync(Service(line));
        Assert.AreEqual("EAVFW003", found.Single().Id);
        Assert.AreEqual(
            "CloseDeal.RunAsync: a save that is refused does not throw, so the code goes on as if it was saved. Keep the result, and look at result.Errors.",
            found.Single().GetMessage());
    }

    [TestMethod]
    [DataRow("var result = await db.SaveChangesAsync(user); if (result.Errors.Count > 0) return result.Errors;")]
    [DataRow("return await db.SaveChangesAsync(user);")]
    [DataRow("_ = await db.SaveChangesAsync(user);")]
    [DataRow("await db.Context.SaveChangesAsync();")]
    public async Task A_result_that_is_used_is_right(string line) =>
        Assert.AreEqual(0, (await Analyzed.RunAsync(Service(line))).Length);

    [TestMethod]
    [DataRow("await db.SaveChangesAsync(context.User);")]
    [DataRow("await context.DB.Context.SaveChangesAsync();")]
    [DataRow("var result = await db.SaveChangesAsync(context.User);")]
    public async Task A_plugin_does_not_save(string line)
    {
        var found = await Analyzed.RunAsync(Plugin(Sync, line));
        Assert.AreEqual("EAVFW004", found.Single().Id);
        Assert.AreEqual(
            "SetNumber: do not save in a plugin. The save that is under way takes your records along. Remove the call.",
            found.Single().GetMessage());
    }

    [TestMethod]
    public async Task A_plugin_that_runs_after_the_save_has_to_save_and_look_at_the_result()
    {
        Assert.AreEqual("EAVFW003", (await Analyzed.RunAsync(Plugin(Async, "await db.SaveChangesAsync(context.User);"))).Single().Id);
        var right = "var result = await db.SaveChangesAsync(context.User); if (result.Errors.Count > 0) throw new Exception();";
        Assert.AreEqual(0, (await Analyzed.RunAsync(Plugin(Async, right))).Length);
    }

    [TestMethod]
    public async Task A_plugin_can_save_in_a_scope_of_its_own()
    {
        var line = """
            IServiceProvider services = null; using var scope = services.CreateScope();
            var result = await scope.ServiceProvider.GetRequiredService<EAVDBContext<DynamicContext>>().SaveChangesAsync(context.User);
            """;
        Assert.AreEqual(0, (await Analyzed.RunAsync(Plugin(Sync, line))).Length);
    }
}
