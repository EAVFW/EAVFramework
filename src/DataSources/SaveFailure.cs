#nullable enable

namespace EAVFramework.DataSources
{
    /// <summary>Why the database refused a save. The same reasons on all data sources.</summary>
    public enum SaveFailure
    {
        /// <summary>None of the reasons below, for example a value that does not fit its column.</summary>
        Other,

        /// <summary>Another record already has the value of a unique key.</summary>
        DuplicateKey,

        /// <summary>A lookup points at a record that is not there, or a record that is still pointed at was deleted.</summary>
        ForeignKey,

        /// <summary>Somebody else changed the same records. The save may succeed when it is read and tried again.</summary>
        Conflict
    }
}
