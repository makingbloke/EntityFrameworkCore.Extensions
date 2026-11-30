// Copyright ©2021-2026 Mike King.
// This file is licensed to you under the MIT license.
// See the License.txt file in the solution root for more information.

using DotDoc.EntityFrameworkCore.Extensions.DatabaseType;
using DotDoc.EntityFrameworkCore.Extensions.FreeTextSearchFunction;
using DotDoc.EntityFrameworkCore.Extensions.Tests.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DotDoc.EntityFrameworkCore.Extensions.Tests.Data;

/// <inheritdoc/>
public class Context : DbContext
{
    #region private fields

    /// <summary>
    /// Database Connection String.
    /// </summary>
    private readonly string _connectionString;

    /// <summary>
    /// Custom Configuration Actions.
    /// </summary>
    private readonly Action<DbContextOptionsBuilder>? _customConfigurationActions;

    /// <summary>
    /// Custom Model Creation Actions.
    /// </summary>
    private readonly Action<ModelBuilder>? _customModelCreationActions;

    /// <summary>
    /// Custom Convention Actions.
    /// </summary>
    private readonly Action<ModelConfigurationBuilder>? _customConventionActions;

    /// <summary>
    /// Whether the context calls UseFreeTextSearchExtensions.
    /// </summary>
    private readonly bool _useFreeTextSearch;

    #endregion private fields

    #region public constructors

    /// <summary>
    /// Initializes a new instance of the <see cref="Context"/> class.
    /// </summary>
    /// <param name="databaseType">Database Type.</param>
    /// <param name="connectionString">Database Connection String.</param>
    /// <param name="customConfigurationActions">Custom Configuration Actions (optional).</param>
    /// <param name="customModelCreationActions">Custom Model Creation Actions (optional).</param>
    /// <param name="customConventionActions">Custom Convention Actions, for model-wide configuration such as DefaultTypeMapping (optional).</param>
    /// <param name="useFreeTextSearch">
    /// Whether the context calls UseFreeTextSearchExtensions (default false). It's off unless a test needs it, as on SQLite it installs the
    /// custom query generator, which would hide a feature that stopped installing what it needs itself.
    /// </param>
    public Context(
        string databaseType,
        string connectionString,
        Action<DbContextOptionsBuilder>? customConfigurationActions = null,
        Action<ModelBuilder>? customModelCreationActions = null,
        Action<ModelConfigurationBuilder>? customConventionActions = null,
        bool useFreeTextSearch = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(databaseType);
        ArgumentException.ThrowIfNullOrEmpty(connectionString);

        this._connectionString = connectionString;
        this._customConfigurationActions = customConfigurationActions;
        this._customModelCreationActions = customModelCreationActions;
        this._customConventionActions = customConventionActions;
        this._useFreeTextSearch = useFreeTextSearch;

        this.DatabaseType = databaseType;
    }

    #endregion public constructors

    #region public properties

    /// <summary>
    /// Gets the SQL Server Language Term for English (from sys.syslanguages).
    /// </summary>
    public static int EnglishLanguageTerm => 1033;

    /// <summary>
    /// Gets the FreeText table name.
    /// </summary>
    public static string TestFreeTextTableName => "TestFreeText";

    /// <summary>
    /// Gets the FreeText Stemming table name.
    /// </summary>
    public static string TestFreeTextStemmingTableName => "TestFreeText_Stemming";

    /// <summary>
    /// Gets the SQL Server FreeText full text catalog name.
    /// </summary>
    public static string TestFreeTextFullTextCatalogName => $"{TestFreeTextTableName}FullTextCatalog";

    /// <summary>
    /// Gets the database Type.
    /// </summary>
    public string DatabaseType { get; }

    /// <summary>
    /// Gets or sets the Test Table 1 <see cref="Model.TestTable1"/>.
    /// </summary>
    public DbSet<TestTable1> TestTable1 { get; set; }

    /// <summary>
    /// Gets or sets the Test Table 2 <see cref="Model.TestTable2"/>.
    /// </summary>
    public DbSet<TestTable2> TestTable2 { get; set; }

    /// <summary>
    /// Gets or sets the GUID Table <see cref="Model.GuidTable"/>.
    /// </summary>
    public DbSet<GuidTable> GuidTable { get; set; }

    /// <summary>
    /// Gets the Test Free Text Table <see cref="FreeText"/>.
    /// </summary>
    public DbSet<FreeText> TestFreeText => this.Set<FreeText>(TestFreeTextTableName);

    /// <summary>
    /// Gets the Test Free Text Stemming Table <see cref="FreeText"/>.
    /// </summary>
    public DbSet<FreeText> TestFreeTextStemming => this.Set<FreeText>(TestFreeTextStemmingTableName);

    #endregion public properties

    #region protected methods

    /// <inheritdoc/>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // By default EF Core caches the internal service provider, and with it the model and the compiled queries, for every context with
        // the same options. The tests change the model (customModelCreationActions) and the options, so each context must build its own.
        // This also means an exception thrown in OnModelCreating (e.g. by SetStemmingTable_NullOrEmptyTableName_ThrowsArgumentException in
        // FreeTextSearchFunctionTests) is thrown every time, not only the first time.
        optionsBuilder.EnableServiceProviderCaching(false);

        switch (this.DatabaseType)
        {
            case DatabaseTypes.Sqlite:
                optionsBuilder.UseSqlite(this._connectionString);
                break;

            case DatabaseTypes.SqlServer:
                optionsBuilder.UseSqlServer(this._connectionString);
                break;

            default:
                throw new UnsupportedDatabaseTypeException();
        }

        if (this._useFreeTextSearch)
        {
            optionsBuilder.UseFreeTextSearchExtensions();
        }

        this._customConfigurationActions?.Invoke(optionsBuilder);
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Set up the model for the FreeText and FreeText_Stemming tables.
        modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextTableName);

        // In SQLite associate the stemming table with the non-stemming table
        // and the Id column with the value of the ROWID column.
        if (this.DatabaseType == DatabaseTypes.Sqlite)
        {
            modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextTableName)
                .SetStemmingTable(TestFreeTextStemmingTableName)
                .Property<long>(nameof(FreeText.Id))
                .HasColumnName("ROWID");

            modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextStemmingTableName)
                .Property<long>(nameof(FreeText.Id))
                .HasColumnName("ROWID");
        }

        // In SQL Server create a full text catalog and a full text index on the FreeText table (EnsureCreated creates them).
        // The column type is set because a full text index would otherwise limit the column to nvarchar(450), like a normal index.
        if (this.DatabaseType == DatabaseTypes.SqlServer)
        {
            string primaryKeyName = $"PK_{TestFreeTextTableName}";

            modelBuilder.HasFullTextCatalog(TestFreeTextFullTextCatalogName)
                .IsAccentSensitive(false);

            EntityTypeBuilder<FreeText> freeTextBuilder = modelBuilder.SharedTypeEntity<FreeText>(TestFreeTextTableName);

            freeTextBuilder.HasKey(e => e.Id)
                .HasName(primaryKeyName);

            freeTextBuilder.Property(e => e.FreeTextField)
                .HasColumnType("nvarchar(max)");

            freeTextBuilder.HasFullTextIndex(e => e.FreeTextField)
                .UseKeyIndex(primaryKeyName)
                .UseCatalog(TestFreeTextFullTextCatalogName);
        }

        this._customModelCreationActions?.Invoke(modelBuilder);
    }

    /// <inheritdoc/>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        this._customConventionActions?.Invoke(configurationBuilder);
    }

    #endregion protected methods
}
