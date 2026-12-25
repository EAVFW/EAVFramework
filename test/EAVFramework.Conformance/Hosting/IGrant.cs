using EAVFramework.Shared;

namespace EAVFramework.Conformance.Hosting;

/// <summary>A right a user has, stored as a record: the name is that of a role in <see cref="TestUser"/>.</summary>
[EntityInterface(EntityKey = "Grant")]
public interface IGrant
{
    string Name { get; set; }

    Guid? User { get; set; }
}
