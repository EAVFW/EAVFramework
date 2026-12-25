using Aspire.Hosting.ApplicationModel;
using EAVFramework.DataSources;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// The database of an app and the data source that reaches it, for <c>WithEAVModel</c> to find.
    /// </summary>
    public record EAVDatabaseAnnotation(
        IResourceBuilder<IResourceWithConnectionString> Database, IEAVDataSource DataSource, string Schema) : IResourceAnnotation;
}
