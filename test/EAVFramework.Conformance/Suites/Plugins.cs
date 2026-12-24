using EAVFramework.Endpoints;
using EAVFramework.Plugins;
using EAVFramework.Validation;
using Newtonsoft.Json.Linq;

namespace EAVFramework.Conformance.Suites;

/// <summary>A plugin that acts on new records whose name starts with a word of its own.</summary>
public abstract class NamedRecordPlugin(string word) : IPlugin<DynamicContext, DynamicEntity>
{
    public Task Execute(PluginContext<DynamicContext, DynamicEntity> context) =>
        context.Input is Hosting.IHaveName record && record.Name?.StartsWith(word, StringComparison.Ordinal) == true
            ? ExecuteAsync(context, record)
            : Task.CompletedTask;

    protected abstract Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record);
}

/// <summary>Changes the record that is about to be saved.</summary>
public sealed class RenamePlugin() : NamedRecordPlugin("rename")
{
    protected override Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record)
    {
        record.Name = record.Name.Replace("rename", "renamed");
        return Task.CompletedTask;
    }
}

/// <summary>Reads from the database, and takes a moment.</summary>
public sealed class ReadPlugin() : NamedRecordPlugin("read")
{
    protected override async Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record)
    {
        await context.DB.FindAsync("Categories", Guid.NewGuid());
        await Task.Delay(TimeSpan.FromMilliseconds(100));
    }
}

/// <summary>Refuses the record.</summary>
public class RefusePlugin(string word) : NamedRecordPlugin(word)
{
    public RefusePlugin() : this("refuse")
    {
    }

    protected override Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record)
    {
        context.AddValidationError(new ValidationError { Code = "err-refused", Error = "Refused by a plugin" });
        return Task.CompletedTask;
    }
}

/// <summary>Refuses the record after it was written.</summary>
public sealed class RefuseLatePlugin() : RefusePlugin("late");

/// <summary>Adds a record of its own next to the one that was saved.</summary>
public class FollowPlugin(string word) : NamedRecordPlugin(word)
{
    public FollowPlugin() : this("follow")
    {
    }

    protected override Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record)
    {
        context.DB.Add("Orders", new JObject { ["name"] = $"order for {record.Name}" });
        return Task.CompletedTask;
    }
}

/// <summary>Adds a record of its own and then fails.</summary>
public sealed class FailPlugin() : FollowPlugin("fail")
{
    protected override async Task ExecuteAsync(PluginContext<DynamicContext, DynamicEntity> context, Hosting.IHaveName record)
    {
        await base.ExecuteAsync(context, record);
        await context.DB.Context.SaveChangesAsync();
        throw new InvalidOperationException("The plugin failed.");
    }
}

/// <summary>Remembers in which order the stages ran.</summary>
public sealed class StageLog
{
    private readonly List<string> entries = [];

    public void Add(string entry)
    {
        lock (entries)
            entries.Add(entry);
    }

    public string[] For(string name)
    {
        lock (entries)
            return entries.Where(entry => entry.EndsWith($" {name}")).Select(entry => entry[..^(name.Length + 1)]).ToArray();
    }
}

public abstract class StagePlugin(string stage, StageLog log) : IPlugin<DynamicContext, DynamicEntity>
{
    public Task Execute(PluginContext<DynamicContext, DynamicEntity> context)
    {
        log.Add($"{context.Operation} {stage} {((Hosting.IHaveName)context.Input).Name}");
        return Task.CompletedTask;
    }
}

public sealed class ValidateStagePlugin(StageLog log) : StagePlugin("validate", log);

public sealed class BeforeStagePlugin(StageLog log) : StagePlugin("before", log);

public sealed class AfterStagePlugin(StageLog log) : StagePlugin("after", log);

public sealed class CommittedStagePlugin(StageLog log) : StagePlugin("committed", log);
