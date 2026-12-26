using Aspire.Hosting.ApplicationModel;

namespace EAVFramework.Extensions.Aspire.Hosting
{
    /// <summary>
    /// The model is published to this SQL Server database on each start, and not only when the database is empty.
    /// </summary>
    internal sealed class UpgradeOnStartAnnotation : IResourceAnnotation;
}
