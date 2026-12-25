using EAVFramework.Shared;

namespace EAVFramework.Conformance.Hosting;

/// <summary>Implemented by the generated type of every entity with a name, so that a plugin can be typed.</summary>
[EntityInterface(EntityKey = "*")]
public interface IHaveName
{
    Guid Id { get; set; }

    string Name { get; set; }
}
