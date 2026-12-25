using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace EAVFramework.Conformance.Sources;

/// <summary>
/// The only thing a suite knows about the database it runs on. A new data source is one subclass here
/// and one class per suite in <c>Suites/&lt;source&gt;Suites.cs</c>.
/// </summary>
public abstract class DataSource
{
    private readonly Lazy<Task<string>> started;

    protected DataSource() => started = new(StartAsync);

    /// <summary>The name used in test categories and environment variables.</summary>
    public abstract string Name { get; }

    /// <summary>The smallest difference between two moments that a column can hold: 100 nanoseconds in .NET.</summary>
    public virtual TimeSpan SmallestTimeStep => TimeSpan.FromTicks(1);

    /// <summary>Whether text is compared without regard to case in all alphabets, or in the letters a to z only.</summary>
    public virtual bool IgnoresCaseInAllAlphabets => true;

    /// <summary>Whether text is sorted by the numbers of its characters, which puts all accented letters after z.</summary>
    public virtual bool SortsAccentsAfterZ => false;

    /// <summary>Whether <c>'a'</c> and <c>'a '</c> are equal, in filters and in keys.</summary>
    public virtual bool IgnoresSpacesAtTheEnd => false;

    /// <summary>Whether a text with only spaces after the length of its column is cut, or refused.</summary>
    public virtual bool CutsSpacesThatDoNotFit => false;

    /// <summary>Whether <c>ß</c> equals <c>ss</c>, and <c>æ</c> equals <c>ae</c>, in filters and in keys.</summary>
    public virtual bool SpellsLettersOut => false;

    /// <summary>Whether the result of a function, like <c>tolower(name)</c>, is compared without regard to case.</summary>
    public virtual bool IgnoresCaseOfResults => true;

    /// <summary>Whether <c>length</c> counts a character outside the first 65,536, like an emoji, as two.</summary>
    public virtual bool CountsEmojiAsTwo => false;

    /// <summary>Whether a text can have the character with number 0.</summary>
    public virtual bool KeepsTheZeroCharacter => true;

    /// <summary>Whether <c>cast(stock,Edm.Decimal) eq 10</c> finds a whole number.</summary>
    public virtual bool FindsAWholeNumberAsADecimal => true;

    /// <summary>Whether a decimal keeps the digits after the fourth, when its <c>scale</c> in the manifest has room for them.</summary>
    public virtual bool KeepsMoreThanFourDecimals => true;

    /// <summary>Whether an answer has 1.5000 for a decimal with four decimals, or 1.5.</summary>
    public virtual bool WritesAllDecimals => true;

    /// <summary>Whether ids are sorted as they are written.</summary>
    public virtual bool SortsIdsAsText => true;

    /// <summary>Whether a number keeps the sign of -0.0.</summary>
    public virtual bool KeepsMinusZero => true;

    /// <summary>Whether a filter fails when it divides a number by zero, or when a whole number becomes too large for 32 bits.</summary>
    public virtual bool FailsWhenItCannotCount => true;

    /// <summary>Whether a filter can add a duration to a moment, and subtract a moment from another one.</summary>
    public virtual bool CountsWithMoments => false;

    /// <summary>Whether SQL that does not go through a save gives a record a new row version.</summary>
    public virtual bool RenewsRowVersionsItself => false;

    /// <summary>Whether two saves can write at the same time, or the second waits until the first is committed.</summary>
    public virtual bool HasManyWriters => true;

    /// <summary>Whether the seconds between two moments must fit in 32 bits, which is 68 years.</summary>
    public virtual bool CountsSecondsIn32Bits => false;

    /// <summary>Whether a filter must write <c>cast(datediffsecond(…),Edm.Decimal)</c> to compare it with a number.</summary>
    public virtual bool NeedsACastToCompareSeconds => false;

    /// <summary>Whether a query can sort by a decimal, and take the minimum and maximum of decimals.</summary>
    public virtual bool SortsDecimals => true;

    /// <summary>Whether a query can take the sum and average of decimals.</summary>
    public virtual bool SumsDecimals => true;

    /// <summary>Whether <c>$top</c> or <c>$skip</c> can be in an <c>$expand</c> inside another one that has them.</summary>
    public virtual bool TakesFirstRecordsOnTwoLevels => true;

    /// <summary>
    /// Whether an attribute can go from any type to any other, or only between those that the framework converts itself.
    /// </summary>
    public virtual bool ConvertsAnyType => true;

    /// <summary>Whether a number that becomes a decimal is rounded by its exact value, or by its first 15 digits.</summary>
    public virtual bool RoundsTheExactNumber => true;

    /// <summary>Whether a text that becomes an id can be one without hyphens.</summary>
    public virtual bool ConvertsIdsWithoutHyphens => false;

    /// <summary>Whether a text that becomes an id can be one in braces.</summary>
    public virtual bool ConvertsIdsInBraces => true;

    /// <summary>Whether what comes after the 36 characters of an id is left out when a text becomes an id.</summary>
    public virtual bool CutsAfterAnId => false;

    /// <summary>Whether spaces at the end are cut when a text gets a shorter length, or stop the upgrade.</summary>
    public virtual bool CutsSpacesWhenATextGetsShorter => true;

    /// <summary>Points Entity Framework at one database, the way an app does in its startup.</summary>
    public abstract void Configure(DbContextOptionsBuilder options, string connectionString, string schema);

    /// <summary>
    /// Finds an empty place for the tables of one app. The first call starts the data source for the whole run.
    /// </summary>
    /// <exception cref="DataSourceUnavailableException">The data source cannot run on this machine.</exception>
    public async Task<TestDatabase> CreateDatabaseAsync(string name) => new(this, ConnectionStringFor(await started.Value, name), name);

    /// <summary>Removes everything the run created.</summary>
    public async Task CleanUpAsync()
    {
        if (started.IsValueCreated && started.Value.IsCompletedSuccessfully)
            await CleanUpAsync(await started.Value);
    }

    /// <summary>Starts or finds the data source and returns the connection string for the run.</summary>
    protected abstract Task<string> StartAsync();

    protected abstract Task CleanUpAsync(string connectionString);

    /// <summary>The connection string of one app: that of the run when the apps are kept apart by their schema.</summary>
    protected virtual string ConnectionStringFor(string connectionString, string name) => connectionString;

    protected static async Task ExecuteAsync(DbConnection connection, string sql)
    {
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = (int)TimeSpan.FromMinutes(5).TotalSeconds;
        await command.ExecuteNonQueryAsync();
    }
}
