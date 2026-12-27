namespace EAVFramework.Conformance.Sources;

/// <summary>The data source cannot run on this machine; its tests are skipped with this message.</summary>
public sealed class DataSourceUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
