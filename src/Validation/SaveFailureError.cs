#nullable enable

using EAVFramework.DataSources;
using System;

namespace EAVFramework.Validation
{
    /// <summary>Tells the caller why the database refused a save, in the same words on every data source.</summary>
    public class SaveFailureError : CoreError
    {
        public SaveFailureError(SaveFailure reason)
        {
            (Code, Error) = reason switch
            {
                SaveFailure.DuplicateKey => ("err-duplicate-key", "Another record already has this value"),
                SaveFailure.ForeignKey => ("err-foreign-key", "A related record is missing, or is still in use"),
                SaveFailure.Conflict => ("err-conflict", "The record was changed by somebody else"),
                _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null)
            };
        }
    }
}
