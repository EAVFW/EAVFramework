using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace EAVFramework.DataSources.Sqlite
{
    /// <summary>
    /// Lets one app at a time migrate a database. The lock is an open file next to the database, which the operating
    /// system closes when the app stops for any reason. The file itself stays: if it were deleted, two apps could each
    /// have a lock on a file of their own.
    /// </summary>
    internal static class SqliteMigrationLock
    {
        private const string FileEnding = "-migration";

        // The error of an open file with another owner, in Linux, macOS and Windows.
        private const int LinuxWouldBlock = 11;
        private const int MacWouldBlock = 35;
        private const int WindowsSharingViolation = unchecked((int)0x80070020);

        private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

        /// <summary>Waits until no other app has the lock. A database in memory has none, because it has no other apps.</summary>
        public static async Task<IDisposable?> AcquireAsync(SqliteConnection connection, ILogger logger, CancellationToken cancellationToken)
        {
            if (!File.Exists(connection.DataSource))
                return null;

            for (var isWaiting = false; ; isWaiting = true)
            {
                if (TryOpen(connection.DataSource + FileEnding) is { } file)
                    return file;

                if (!isWaiting)
                    logger.LogInformation("Waiting for another app that is migrating {Database}.", connection.DataSource);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }

        private static FileStream? TryOpen(string path)
        {
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException exception) when (exception.HResult is LinuxWouldBlock or MacWouldBlock or WindowsSharingViolation)
            {
                return null;
            }
            catch (UnauthorizedAccessException exception)
            {
                throw new InvalidOperationException(
                    $"The app cannot open the file '{path}', which lets one app at a time migrate the database. " +
                    "Give the app the right to read and write this file, and to create it when it is not there.", exception);
            }
        }
    }
}
